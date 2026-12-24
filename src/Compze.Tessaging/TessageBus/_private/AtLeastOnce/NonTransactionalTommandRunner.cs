using System.Diagnostics.CodeAnalysis;
using System.Runtime.ExceptionServices;
using Compze.Internals.Contracts;
using Compze.DependencyInjection.Abstractions;
using Compze.Threading.Tasks;
using Compze.Tessaging.Administration._private.Tevents;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.TessageBus._internal;
using Compze.Tessaging.TessageBus._private.Inbox;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging._internal.SqlLayer;
using Compze.Tessaging._private.Transport;
using Compze.Tessaging.TessageBus._internal.AtLeastOnce;

namespace Compze.Tessaging.TessageBus._private.AtLeastOnce;

///<summary>Owns the endpoint's nontransactional tommand executions and the generation that fences their journal writes.</summary>
sealed class NonTransactionalTommandRunner
{
   readonly TommandRunnerOwnership _ownership;
   internal TommandExecutionJournal Journal { get; }
   internal IScopeFactory Scopes { get; }
   internal InboxClock Clock { get; }
   internal AdministrationTeventDispatcher Administration { get; }
   readonly TessagingSerializer _serializer;

   internal NonTransactionalTommandRunner(ITessagingSqlLayer.IInboxSqlLayer sql, IScopeFactory scopes, InboxClock clock,
                                         EndpointId endpointId, AdministrationTeventDispatcher administration, TessagingSerializer serializer, TommandRunnerLockDomain lockDomain)
   {
      _ownership = new TommandRunnerOwnership(sql, endpointId, lockDomain);
      Journal = new TommandExecutionJournal(sql, _ownership, scopes, serializer);
      Scopes = scopes;
      Clock = clock;
      Administration = administration;
      _serializer = serializer;
   }

   internal Task OpenAsync(CancellationToken stopping) => _ownership.OpenAsync(stopping);
   internal Task CloseAfterJoiningAsync() => _ownership.CloseAfterJoiningAsync();

   internal sealed class Outcome(DateTime? retryAt = null, Exception? terminalFailure = null)
   {
      internal DateTime? RetryAt { get; } = retryAt;
      internal Exception? TerminalFailure { get; } = terminalFailure;
   }

   internal async Task<Outcome> ExecuteAsync(TransportTessage.Incoming input, EndpointId sender, NonTransactionalTommandRegistration registration, CancellationToken stopping)
   {
      stopping.ThrowIfCancellationRequested();
      var claim = await Journal.ClaimAsync(input.TessageId, Clock.UtcNow, stopping).caf();
      if(claim == null) return new Outcome();
      if(claim.State.Phase == Phase.Retry) return new Outcome(claim.State.RetryDueUtc);

      if(!TryReadTommand(input, out var tommand, out var deserializationException))
         return await new NonTransactionalTommandDeserializationFailure(this, input, sender, registration, deserializationException).SettleAsync(claim.State, stopping).caf();

      var execution = new NonTransactionalTommandExecution(this, input, sender, registration, tommand);
      return claim.State.Phase == Phase.AwaitingPolicy
         ? await execution.DecideAfterFailureAsync(claim.State, originalException: null, stopping).caf()
         : await execution.RunClaimedHandlingAttemptAsync(claim, stopping).caf();
   }

   internal IAtLeastOnceTommand ReadTommand(TransportTessage.Incoming input)
   {
      if(!TryReadTommand(input, out var tommand, out var deserializationException)) ExceptionDispatchInfo.Throw(deserializationException);
      return tommand;
   }

   ///<summary>Reads the tommand from <paramref name="input"/> or returns the deserialization exception. Retrying with<br/>
   /// the same body and endpoint types cannot resolve a deserialization failure.</summary>
   bool TryReadTommand(TransportTessage.Incoming input, [NotNullWhen(true)] out IAtLeastOnceTommand? tommand, [NotNullWhen(false)] out Exception? deserializationException)
   {
      try
      {
         tommand = (IAtLeastOnceTommand)_serializer.DeserializeTessage(input.TessageTypeId.Type, input.Body);
      }
#pragma warning disable CA1031 //Whatever deserializing the body fails with, the tommand is settled with it: see AtLeastOnce.NonTransactionalTommandDeserializationFailure.
      catch(Exception exception)
#pragma warning restore CA1031
      {
         tommand = null;
         deserializationException = exception;
         return false;
      }

      State.Assert(tommand.Id == input.TessageId && tommand is not IMustBeHandledTransactionally);
      deserializationException = null;
      return true;
   }
}
