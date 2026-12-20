using Compze.Internals.Logging;
using Compze.Threading.Tasks;
using Compze.Tessaging.Administration;
using Compze.Tessaging.Administration._private.Tevents;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.TessageBus.AtLeastOnce;
using Compze.Tessaging.TessageBus._private.TessageHandling;
using Compze.Tessaging._private.Transport;
using Outcome = Compze.Tessaging.TessageBus._private.AtLeastOnce.NonTransactionalTommandRunner.Outcome;
using Compze.Tessaging.TessageBus._internal.AtLeastOnce;

namespace Compze.Tessaging.TessageBus._private.AtLeastOnce;

///<summary>Settles a claimed at-least-once tommand whose body the endpoint can't deserialize. No try can mend that: its try is<br/>
/// recorded failed, and it is marked failed with an empty result, unless its registration retries forever<br/>
/// (<see cref="NonTransactionalTommandRegistration.GivesUpOnAFailureNoTryCanMend"/>), when it is tried again after the inbox's<br/>
/// growing delays, for a deployment that can read it. Neither the registration's retry policy nor its<br/>
/// <see cref="TommandExecutionPolicy{TTommand}.OnGivingUp"/> is asked: both take the tommand.</summary>
sealed class NonTransactionalTommandItCannotDeserialize
{
   readonly NonTransactionalTommandRunner _runner;
   readonly TransportTessage.InComing _input;
   readonly EndpointId _sender;
   readonly NonTransactionalTommandRegistration _registration;
   readonly Exception _failureToDeserialize;

   internal NonTransactionalTommandItCannotDeserialize(NonTransactionalTommandRunner runner, TransportTessage.InComing input, EndpointId sender,
                                                       NonTransactionalTommandRegistration registration, Exception failureToDeserialize)
   {
      _runner = runner;
      _input = input;
      _sender = sender;
      _registration = registration;
      _failureToDeserialize = failureToDeserialize;
   }

   ///<summary>Settles the tommand from <paramref name="claimed"/>: a try just begun, or, after a restart, a failed try whose<br/>
   /// decision was never committed.</summary>
   internal async Task<Outcome> SettleAsync(AttemptState claimed, CancellationToken stopping)
   {
      var failed = claimed.Phase == Phase.AwaitingPolicy ? claimed : await RecordTheFailedTryAsync(claimed).caf();
      stopping.ThrowIfCancellationRequested();
      return _registration.GivesUpOnAFailureNoTryCanMend
                ? await MarkFailedAsync(failed).caf()
                : await TryAgainLaterAsync(failed).caf();
   }

   async Task<AttemptState> RecordTheFailedTryAsync(AttemptState begun)
   {
      var failed = begun.Failed(HandlingFailure.Of(_failureToDeserialize), TimeSpan.Zero, _runner.Clock.UtcNow, timedOut: false);
      await _runner.Journal.RecordFailureAsync(_input.TessageId, begun, failed).caf();
      _runner.Administration.PublishTessageTryFailed(Description(failed), _failureToDeserialize);
      return failed;
   }

   async Task<Outcome> MarkFailedAsync(AttemptState failed)
   {
      var markedFailedUtc = _runner.Clock.UtcNowToStore;
      await _runner.Journal.CompleteAsync(_input, failed, new TommandHandlerResult(), markedFailedUtc).caf();
      this.Log().Error(_failureToDeserialize, $"Marked tommand {_input.TessageId}, sent by endpoint {_sender}, failed: the endpoint can't deserialize it, which no attempt can fix.");
      _runner.Administration.PublishTessageMarkedFailed(Description(failed), markedFailedUtc, failed.LastFailure);
      return new Outcome(terminalFailure: _failureToDeserialize);
   }

   async Task<Outcome> TryAgainLaterAsync(AttemptState failed)
   {
      var retry = failed.RetryAfter(HandlingRetrySchedule.DelayAfter(failed.FailedHandlingAttempts));
      await _runner.Journal.RetryAsync(_input.TessageId, failed, retry).caf();
      this.Log().Warning(_failureToDeserialize, $"Tommand {_input.TessageId}, sent by endpoint {_sender}, can't be deserialized. It is retried at {retry.RetryDueUtc:O}: {failed.FailedHandlingAttempts} handling attempts of it have failed.");
      return new Outcome(retry.RetryDueUtc);
   }

   FailingTessage Description(AttemptState failed) => new(_input.TessageId, _sender, _input.TessageTypeId.Type, applicationTessage: null, failed.FailedHandlingAttempts, failed.FailingTime);
}
