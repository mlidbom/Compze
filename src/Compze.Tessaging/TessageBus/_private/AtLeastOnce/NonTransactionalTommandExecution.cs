using Compze.Contracts;
using Compze.DependencyInjection;
using Compze.Internals.Logging;
using Compze.Internals.SystemBX.ReflectionBX;
using Compze.Threading.Tasks;
using Compze.Tessaging.Administration;
using Compze.Tessaging.Administration._private.Tevents;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.TessageBus.AtLeastOnce;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging._private.Transport;
using Outcome = Compze.Tessaging.TessageBus._private.AtLeastOnce.NonTransactionalTommandRunner.Outcome;
using Compze.Tessaging.TessageBus._internal.AtLeastOnce;

namespace Compze.Tessaging.TessageBus._private.AtLeastOnce;

///<summary>Runs a claimed tommand in its own scope, joins the invocation, and settles its durable outcome.
/// A timeout is recorded even if the cancelled delegate still blocks its registration and the endpoint's stop.</summary>
sealed class NonTransactionalTommandExecution(NonTransactionalTommandRunner runner, TransportTessage.Incoming input,
                                              EndpointId sender, NonTransactionalTommandRegistration registration, IAtLeastOnceTommand tommand)
{
   readonly NonTransactionalTommandRunner _runner = runner;
   readonly TransportTessage.Incoming _input = input;
   readonly EndpointId _sender = sender;
   readonly IAtLeastOnceTommand _tommand = tommand;
   readonly NonTransactionalTommandRegistration _registration = registration;

   internal async Task<Outcome> RunClaimedHandlingAttemptAsync(TommandExecutionJournal.Claim claim, CancellationToken stopping)
   {
      stopping.ThrowIfCancellationRequested();
      var tommand = _tommand;
      var scope = _runner.Scopes.BeginScope();
      await using var _ = scope.caf();
      var lifetime = new TommandHandlingAttemptLifetime(_runner.Clock, _registration.HandlingAttemptTimeout, stopping);
      try
      {
         var id = new TommandHandlingAttemptId(tommand.Id, claim.State.Number);
         var previous = claim.PreviousAttemptWithoutOutcome is {} number ? new TommandHandlingAttemptId(tommand.Id, number) : null;
         scope.Resolver.Resolve<TommandAttemptScope>().Start(new TommandHandlingAttempt(id, previous,
            scope.Resolver.Resolve<TommandAttemptRecorder>(), lifetime.Token));
         var invocation = _registration.InvokeAsync(tommand, scope.Resolver, lifetime);
         var end = await lifetime.Ended.caf();
         if(end == TommandHandlingAttemptLifetime.End.TimedOut)
            return await SettleTimeoutAsync(claim.State, invocation, lifetime, stopping).caf();

         await ((Task)invocation).caf(ConfigureAwaitOptions.SuppressThrowing);
         if(end == TommandHandlingAttemptLifetime.End.Stopped) throw new OperationCanceledException(stopping);
         if(end == TommandHandlingAttemptLifetime.End.Returned && !invocation.IsCompletedSuccessfully)
         {
            var exception = invocation.Exception?.InnerException ?? (Exception)new TaskCanceledException(invocation);
            var failure = await RecordFailureAsync(claim.State, exception, lifetime, timedOut: false).caf();
            return await DecideAfterFailureAsync(failure, exception, stopping).caf();
         }

         //A binding failure here faults the endpoint and leaves the claim recoverable. Only a consumer method's failure uses the policy.
         var result = (await invocation.caf())._assert().NotNull();
         await _runner.Journal.CompleteAsync(_input, claim.State, result, markedFailedUtc: null).caf();
         return new Outcome();
      }
      finally { await lifetime.DisposeAsync().caf(); }
   }

   async Task<Outcome> SettleTimeoutAsync(AttemptState begun, Task invocation, TommandHandlingAttemptLifetime lifetime, CancellationToken stopping)
   {
      var timeout = new TimeoutException($"Attempt {begun.Number} of tommand {_input.TessageId} exceeded {_registration.HandlingAttemptTimeout}. The endpoint is joining the cancelled handler before any new attempt.");
      this.Log().Warning(timeout, timeout.Message);
      AttemptState failure;
      try { failure = await RecordFailureAsync(begun, timeout, lifetime, timedOut: true).caf(); }
      finally { await invocation.caf(ConfigureAwaitOptions.SuppressThrowing); }
      return await DecideAfterFailureAsync(failure, timeout, stopping).caf();
   }

   async Task<AttemptState> RecordFailureAsync(AttemptState begun, Exception exception, TommandHandlingAttemptLifetime lifetime, bool timedOut)
   {
      var failure = begun.WithFailure(HandlingFailure.FromException(exception), lifetime.Elapsed, lifetime.EndedUtc, timedOut);
      await _runner.Journal.RecordFailureAsync(_input.TessageId, begun, failure).caf();
      _runner.Administration.PublishTessageHandlingAttemptFailed(CreateFailureDescription(failure), exception);
      return failure;
   }

   internal async Task<Outcome> DecideAfterFailureAsync(AttemptState failure, Exception? originalException, CancellationToken stopping)
   {
      stopping.ThrowIfCancellationRequested();
      //The policy sees the original input even if the failed handler changed its copy; the same input is available after a restart.
      var tommand = _runner.ReadTommand(_input);
      var decision = _registration.Decide(tommand, failure.CreateFailedAttempt(tommand.Id));
      if(decision.Delay is {} delay)
      {
         var retry = failure.RetryAfter(delay);
         await _runner.Journal.RetryAsync(tommand.Id, failure, retry).caf();
         LogRetry($"Handling tommand {tommand.Id}, sent by endpoint {_sender}, failed. It is retried in {delay}: {failure.FailedHandlingAttempts} handling attempts of it have failed, for {failure.FailingDuration}.");
         return new Outcome(retry.RetryDueUtc);
      }

      var lastFailure = failure.LastFailure;
      var result = _registration.OnGivingUp(tommand, new GivingUpContext(lastFailure, _runner.Clock.TimeProvider))._assert().NotNull();
      var utc = _runner.Clock.UtcNowToStore;
      await _runner.Journal.CompleteAsync(_input, failure, result, utc).caf();
      LogMarkedFailed($"Marked tommand {tommand.Id}, sent by endpoint {_sender}, failed: its retry policy gave up on it after {failure.FailedHandlingAttempts} failed handling attempts, for {failure.FailingDuration}.");
      _runner.Administration.PublishTessageMarkedFailed(CreateFailureDescription(failure), utc, lastFailure);
      return new Outcome(terminalFailure: originalException ?? new InvalidOperationException(lastFailure.ToString()));

      //After a restart the decision is made on the failure the store recorded, with no exception at hand.
      void LogRetry(string message)
      {
         if(originalException != null) this.Log().Warning(originalException, message);
         else this.Log().Warning($"{message} The last attempt failed with {failure.LastFailure}");
      }

      void LogMarkedFailed(string message)
      {
         if(originalException != null) this.Log().Error(originalException, message);
         else this.Log().Error($"{message} The last attempt failed with {failure.LastFailure}");
      }
   }

   FailingTessage CreateFailureDescription(AttemptState failed) => new(_input.TessageId, _sender, _input.TessageTypeId.Type.GetFullNameCompilable, _tommand, failed.FailedHandlingAttempts, failed.FailingDuration);
}
