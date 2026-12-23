using Compze.Internals.Logging;
using Compze.Internals.SystemBX.ReflectionBX;
using Compze.Threading.Tasks;
using Compze.Tessaging.Administration;
using Compze.Tessaging.Administration._private.Tevents;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.TessageBus.AtLeastOnce;
using Compze.Tessaging.TessageBus._internal.AtLeastOnce;
using Compze.Tessaging.TessageBus._private.TessageHandling;
using Compze.Tessaging._private.Transport;
using Outcome = Compze.Tessaging.TessageBus._private.AtLeastOnce.NonTransactionalTommandRunner.Outcome;

namespace Compze.Tessaging.TessageBus._private.AtLeastOnce;

///<summary>Records a failed handling attempt for a tommand the endpoint cannot deserialize. Marks it failed with an<br/>
/// empty result unless the registration retries indefinitely (<see cref="NonTransactionalTommandRegistration.GivesUpOnPermanentFailure"/>).<br/>
/// In that case the inbox retries with increasing delays so a later deployment can read it. Both the retry policy and<br/>
/// <see cref="TommandExecutionPolicy{TTommand}.OnGivingUp"/> require a deserialized tommand and cannot be invoked.</summary>
sealed class NonTransactionalTommandDeserializationFailure
{
   readonly NonTransactionalTommandRunner _runner;
   readonly TransportTessage.Incoming _input;
   readonly EndpointId _sender;
   readonly NonTransactionalTommandRegistration _registration;
   readonly Exception _deserializationException;

   internal NonTransactionalTommandDeserializationFailure(NonTransactionalTommandRunner runner, TransportTessage.Incoming input, EndpointId sender,
                                                       NonTransactionalTommandRegistration registration, Exception deserializationException)
   {
      _runner = runner;
      _input = input;
      _sender = sender;
      _registration = registration;
      _deserializationException = deserializationException;
   }

   ///<summary>Resolves <paramref name="claimed"/>, either a new handling attempt or a failed one whose retry decision<br/>
   /// was still pending at restart.</summary>
   internal async Task<Outcome> SettleAsync(AttemptState claimed, CancellationToken stopping)
   {
      var failed = claimed.Phase == Phase.AwaitingPolicy ? claimed : await RecordFailedHandlingAttemptAsync(claimed).caf();
      stopping.ThrowIfCancellationRequested();
      return _registration.GivesUpOnPermanentFailure
                ? await MarkFailedAsync(failed).caf()
                : await ScheduleRetryAsync(failed).caf();
   }

   async Task<AttemptState> RecordFailedHandlingAttemptAsync(AttemptState begun)
   {
      var failed = begun.WithFailure(HandlingFailure.FromException(_deserializationException), TimeSpan.Zero, _runner.Clock.UtcNow, timedOut: false);
      await _runner.Journal.RecordFailureAsync(_input.TessageId, begun, failed).caf();
      _runner.Administration.PublishTessageHandlingAttemptFailed(CreateFailureDescription(failed), _deserializationException);
      return failed;
   }

   async Task<Outcome> MarkFailedAsync(AttemptState failed)
   {
      var markedFailedUtc = _runner.Clock.UtcNowToStore;
      await _runner.Journal.CompleteAsync(_input, failed, new TommandHandlerResult(), markedFailedUtc).caf();
      this.Log().Error(_deserializationException, $"Marked tommand {_input.TessageId}, sent by endpoint {_sender}, failed: the endpoint can't deserialize it, which no attempt can fix.");
      _runner.Administration.PublishTessageMarkedFailed(CreateFailureDescription(failed), markedFailedUtc, failed.LastFailure);
      return new Outcome(terminalFailure: _deserializationException);
   }

   async Task<Outcome> ScheduleRetryAsync(AttemptState failed)
   {
      var retry = failed.RetryAfter(HandlingRetrySchedule.GetRetryDelay(failed.FailedHandlingAttempts));
      await _runner.Journal.RetryAsync(_input.TessageId, failed, retry).caf();
      this.Log().Warning(_deserializationException, $"Tommand {_input.TessageId}, sent by endpoint {_sender}, can't be deserialized. It is retried at {retry.RetryDueUtc:O}: {failed.FailedHandlingAttempts} handling attempts of it have failed.");
      return new Outcome(retry.RetryDueUtc);
   }

   FailingTessage CreateFailureDescription(AttemptState failed) => new(_input.TessageId, _sender, _input.TessageTypeId.Type.GetFullNameCompilable, applicationTessage: null, failed.FailedHandlingAttempts, failed.FailingDuration);
}
