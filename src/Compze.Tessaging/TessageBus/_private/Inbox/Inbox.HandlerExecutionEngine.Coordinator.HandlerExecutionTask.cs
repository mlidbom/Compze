using Compze.Tessaging.Administration;
using Compze.Tessaging.TessageBus._private.AtLeastOnce;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Logging;
using Compze.Internals.SystemBX.ReflectionBX;
using Compze.Threading.Tasks;
using Compze.Tessaging.Administration._private.Tevents;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Engine.HandlerRegistration._private;
using Compze.Tessaging.Engine._private;
using Compze.Tessaging._private.SystemBX.ThreadingBX;
using Compze.Tessaging.TessageBus._private.TessageHandling;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging._private.Transport;
using Compze.Tessaging._private.TessagesInFlight;
using Compze.UnitOfWork;

namespace Compze.Tessaging.TessageBus._private.Inbox;

partial class Inbox
{
   partial class HandlerExecutionEngine
   {
      partial class Coordinator
      {
         ///<summary>Runs handling attempts until the tessage succeeds or its retry policy gives up. Pending ordered tessages<br/>
         /// block conflicting tessages across retries. A permanent deserialization failure is terminal unless the<br/>
         /// policy retries indefinitely. Nontransactional tommands use their registration's policy.<br/>
         /// A failed attempt counts when recorded. A failure to record it or mark the tessage failed stops dispatch<br/>
         /// before the execution releases its ordering dependencies. Recovery reads committed rows in admission order.</summary>
         // ReSharper disable once MemberCanBePrivate.Local Resharper is just confused....
         internal class HandlerExecutionTask
         {
            internal readonly TransportTessage.Incoming TransportTessage;
            readonly Coordinator _coordinator;
            readonly Func<object, IUnitOfWorkResolver, CancellationToken, Task> _tessageTask;
            readonly ITaskRunner _taskRunner;
            readonly ITessageStorage _tessageStorage;
            readonly IScopeFactory _scopeFactory;
            readonly TessageHandlerExecutor _executor;
            readonly RetryPolicy _retryPolicy;
            readonly AdministrationTeventDispatcher _administrationTevents;
            readonly CancellationToken _stopping;

            ///<summary>Transaction timeout for one handling attempt, configured by the handler registrations.</summary>
            readonly TimeSpan _transactionTimeout;
            readonly HandlingRetrySchedule _retrySchedule = new();

            ///<summary>Recorded failures, including handling attempts in previous processes.</summary>
            HandlingFailureHistory _failureHistory;

            ///<summary>Timestamp from <see cref="InboxClock"/> when execution started or the last failed handling attempt was recorded.</summary>
            long _failingClockStartedAt;

            ///<summary>When the last failed handling attempt was recorded. The retry delay of a scheduled publication counts from it.</summary>
            DateTime _failureRecordedUtc;

            ///<summary>Failing duration outside the current timing interval. Includes delayed publication retries and elapsed<br/>
            /// handling time before a partition went offline. Excludes time held offline.</summary>
            TimeSpan _accumulatedFailingDuration;

            ///<summary>Signals that a partition went offline during the current retry delay.</summary>
            TaskCompletionSource _partitionOffline = new(TaskCreationOptions.RunContinuationsAsynchronously);

            ///<summary>The next handling attempt is the last one allowed by the retry policy. This decision stands even if<br/>
            /// the timer expires slightly early or late.</summary>
            bool _isFinalHandlingAttempt;

            ///<summary>What the handling of the tessage is doing, for the tessages-in-flight tracker to show when the testing host's wait<br/>
            /// for no tessages in flight times out.</summary>
            internal TessageHolderStep Step { get; } = new("waiting in the inbox ready queue");

            internal DateTime? EarliestHandlingTimeUtc { get; private set; }
            internal NonTransactionalTommandRegistration? NonTransactionalHandler { get; }
            internal TessageId TessageId { get; }

            ///<summary>The endpoint that sent the tessage: the endpoint itself, for a tessage it sent itself.</summary>
            internal EndpointId Sender { get; }

            ///<summary>The ordering dependencies of this tessage. Nontransactional tommands are ordered only within a partition.</summary>
            internal HandlingOrderScope OrderScope { get; }

            public void Execute() => _taskRunner.Run($"Handling inbox tessage {TessageId}", ExecuteCoreAsync,
                                                     afterReportingFailure: () => _coordinator.StopDispatchingAfterFatalFailure(this));

            ///<summary>Signals the end of a retry delay under the coordinator lock without running continuations inline.</summary>
            internal void OnPartitionOffline() => _partitionOffline.TrySetResult();

            ///<summary>Suspends timing while the tessage is held in an offline partition. The next dispatch resumes timing.</summary>
            internal void OnHeldOffline()
            {
               _accumulatedFailingDuration += _coordinator._clock.ElapsedSince(_failingClockStartedAt);
               Step.StartStep("held outside the ready queue because its ordering partition is offline");
            }

            async Task ExecuteCoreAsync()
            {
               if(NonTransactionalHandler is {} registration)
               {
                  await RunNonTransactionalHandlingAttemptsAsync(registration).caf();
                  return;
               }
               _failingClockStartedAt = _coordinator._clock.Timestamp();
               try
               {
                  await HandleTransactionallyWithRetriesAsync().caf();
               }
               catch(OperationCanceledException) when(_stopping.IsCancellationRequested)
               {
                  this.Log().Info($"Leaving tessage {TessageId} unhandled: the endpoint stopped handling while the tessage was being handled, or waited to be retried. The recovery scan at the endpoint's next start enqueues it again, ahead of the tessages behind it.");
                  _coordinator.LeftUnhandledAtStop(this);
               }
            }

            ///<summary>Runs nontransactional handling attempts according to <paramref name="registration"/>.<br/>
            /// Ordered retries block their partition while waiting. Unordered retries reenter the ready queue when due.<br/>
            /// Shutdown cancels active attempts and ends retry waits when handling stops.</summary>
            async Task RunNonTransactionalHandlingAttemptsAsync(NonTransactionalTommandRegistration registration)
            {
               var stopHandlingAttempts = _coordinator._stopNonTransactionalAttempts.Token;
               try
               {
                  while(true)
                  {
                     Step.StartStep("running its non-transactional handler");
                     var outcome = await _coordinator._tommandRunner!.ExecuteAsync(TransportTessage, Sender, registration, stopHandlingAttempts).caf();
                     if(outcome.RetryAt is not {} retryAt)
                     {
                        if(outcome.TerminalFailure is {} failure) _coordinator.Failed(this, failure);
                        else _coordinator.Succeeded(this);
                        return;
                     }

                     if(!OrderScope.IsOrdered)
                     {
                        EarliestHandlingTimeUtc = retryAt;
                        Step.StartStep("waiting for a scheduled retry");
                        _coordinator.ScheduleRetry(this);
                        return;
                     }

                     if(!await WaitForRetryAsync(() => retryAt - _coordinator.UtcNow).caf()) return;
                  }
               }
               catch(OperationCanceledException) when(stopHandlingAttempts.IsCancellationRequested || _stopping.IsCancellationRequested)
               {
                  _coordinator.LeftUnhandledAtStop(this);
               }
            }

            async Task HandleTransactionallyWithRetriesAsync()
            {
               if(FindDeserializationFailure() is {} unreadable && _retryPolicy.GivesUpOnPermanentFailure)
               {
                  await MarkFailedOnFirstHandlingAttemptAsync(unreadable).caf();
                  return;
               }

               while(true)
               {
                  _stopping.ThrowIfCancellationRequested();

                  if(await RunTransactionalHandlingAttemptAsync().caf() is not {} failure)
                  {
                     _coordinator.Succeeded(this);
                     return;
                  }

                  //A stop cancels handlers through their stopping token. Leave the tessage unhandled for recovery without recording a failed attempt.
                  _stopping.ThrowIfCancellationRequested();

                  if(!await TryRecordFailedHandlingAttemptAsync(failure).caf())
                  {
                     _coordinator.Succeeded(this);
                     return;
                  }

                  if(_isFinalHandlingAttempt || _retryPolicy.HasReachedRetryLimit(_failureHistory.FailingDuration))
                  {
                     await MarkFailedAsync(failure, $"{_failureHistory.FailedHandlingAttempts} handling attempts of it failed, for {_failureHistory.FailingDuration}, and the endpoint's retry policy is {_retryPolicy}").caf();
                     return;
                  }

                  var delay = GetRetryDelay(failure);
                  if(EarliestHandlingTimeUtc is {} earliest)
                  {
                     _accumulatedFailingDuration = delay;
                     //A clock rewind during a failed handling attempt can put even an immediate retry before the original deadline.
                     var retryAt = _failureRecordedUtc + delay;
                     EarliestHandlingTimeUtc = retryAt > earliest ? retryAt : earliest;
                     Step.StartStep("waiting for a scheduled retry");
                     _coordinator.ScheduleRetry(this);
                     return;
                  }
                  var failureRecordedAt = _failingClockStartedAt;
                  if(!await WaitForRetryAsync(() => delay - _coordinator._clock.ElapsedSince(failureRecordedAt)).caf()) return;
               }
            }

            ///<summary>Returns the deserialization failure or null on success. Retrying the same body with the same types cannot resolve it.</summary>
            Exception? FindDeserializationFailure()
            {
               Step.StartStep("deserializing it");
               return TransportTessage.DeserializeAndCacheOrReturnFailure();
            }

            ///<summary>Records <paramref name="permanentFailure"/> and marks the tessage failed on its first handling attempt<br/>
            /// unless the handling transaction has already committed.</summary>
            async Task MarkFailedOnFirstHandlingAttemptAsync(Exception permanentFailure)
            {
               if(!await TryRecordFailedHandlingAttemptAsync(permanentFailure).caf())
               {
                  _coordinator.Succeeded(this);
                  return;
               }

               await MarkFailedAsync(permanentFailure, "the endpoint can't deserialize it, which no attempt can fix").caf();
            }

            ///<summary>Claims the tessage, runs the handlers and deletes its row in one transaction.<br/>
            /// Returns the exception on failure or null if handling succeeded or another execution already handled it.</summary>
            async Task<Exception?> RunTransactionalHandlingAttemptAsync()
            {
               var claimed = true;
               try
               {
                  Step.StartStep("starting the unit of work that handles it");
                  //A unit of work, so that what the handler's work finds from the transaction alone, such as the taggregate
                  //stores' unit of work, finds this one.
                  await _scopeFactory.ExecuteUnitOfWorkAsync(async unitOfWork =>
                  {
                     //The claim rides this handling transaction, so it and the handler's work commit or roll back as one:
                     //a second execution of the same tessage - whatever produced it - skips before running any handler.
                     Step.StartStep("claiming it for handling");
                     if(!await _tessageStorage.TryClaimForHandlingAsync(TransportTessage, _stopping).caf())
                     {
                        claimed = false;
                        return;
                     }
                     //The delete is provisional until the handler's transaction commits. Do the cancellable SQL
                     //before entering the handler: a handler that completes despite forced stop can still commit its work.
                     Step.StartStep("deleting the handled tessage in the handling transaction");
                     await _tessageStorage.DeleteHandledAsync(TransportTessage, _stopping).caf();
                     _stopping.ThrowIfCancellationRequested();
                     Step.StartStep("running its handlers");
                     await _tessageTask(TransportTessage.GetOrDeserializeTessage(), unitOfWork, _stopping).caf();
                     Step.StartStep("committing the unit of work that handled it");
                  }, _transactionTimeout).caf();
               }
#pragma warning disable CA1031 //HandlerExecutionTask.HandleTransactionallyWithRetriesAsync retries or marks the tessage failed for any exception.
               catch(Exception exception)
#pragma warning restore CA1031
               {
                  return exception;
               }

               if(claimed) this.Log().Debug($"Transactional tessage {TessageId} completed successfully");
               else this.Log().Info($"Skipping tessage {TessageId}: its handling already finished.");
               return null;
            }

            ///<summary>Records the failed handling attempt. False when the handling transaction actually committed and only its
            /// acknowledgement failed. A storage exception stops the endpoint with this tessage still at the head.</summary>
            async Task<bool> TryRecordFailedHandlingAttemptAsync(Exception failure)
            {
               var updatedHistory = _failureHistory.WithFailedHandlingAttempt(_failureHistory.FailingDuration + _accumulatedFailingDuration + _coordinator._clock.ElapsedSince(_failingClockStartedAt));
               var details = HandlingFailure.FromException(failure);
               _stopping.ThrowIfCancellationRequested();
               Step.StartStep("recording a failed handling attempt");
               if(!await _tessageStorage.TryRecordFailedHandlingAttemptAsync(TransportTessage, details, updatedHistory.FailingDuration, _stopping).caf()) return false;

               _failureHistory = updatedHistory;
               _accumulatedFailingDuration = TimeSpan.Zero;
               _failingClockStartedAt = _coordinator._clock.Timestamp();
               _failureRecordedUtc = _coordinator.UtcNow;
               _coordinator.OnHandlingAttemptFailed(this, failure);
               _administrationTevents.PublishTessageHandlingAttemptFailed(AsFailingTessage(), failure);
               return true;
            }

            TimeSpan GetRetryDelay(Exception failure)
            {
               var delay = _retrySchedule.RecordFailureAndGetRetryDelay();
               if(_retryPolicy.GetRemainingRetryDuration(_failureHistory.FailingDuration) is {} timeLeft && timeLeft <= delay)
               {
                  delay = timeLeft;
                  _isFinalHandlingAttempt = true;
               }

               this.Log().Warning(failure, $"Handling tessage {TessageId}, sent by endpoint {Sender}, failed. It is retried in {delay}: {_failureHistory.FailedHandlingAttempts} handling attempts of it have failed, for {_failureHistory.FailingDuration}, and the endpoint's retry policy is {_retryPolicy}.");
               return delay;
            }

            ///<summary>Waits until <paramref name="getTimeLeft"/> returns zero or less. During the delay, ordering dependencies remain in effect<br/>
            /// and the handling slot is available to other tessages. Once due, a retry has priority over the ready queue.<br/>
            /// Taking the partition offline interrupts the delay. Returns false if the tessage is held offline. If the<br/>
            /// partition is already online again, the retry proceeds without another delay.</summary>
            async Task<bool> WaitForRetryAsync(Func<TimeSpan> getTimeLeft)
            {
               //An immediate retry retains the current handling slot.
               if(getTimeLeft() <= TimeSpan.Zero) return !_coordinator.TryHoldOffline(this);

               _partitionOffline = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
               //Start the delay before releasing capacity so another handling attempt cannot postpone the retry.
               var retryDelay = _coordinator._clock.DelayAsync(getTimeLeft, _stopping);
               if(!_coordinator.TryStartRetryDelay(this)) return false;

               Step.StartStep("waiting to be retried");
               await Task.WhenAny(retryDelay, _partitionOffline.Task).caf();
               _stopping.ThrowIfCancellationRequested();
               if(!_coordinator.TryMarkRetryDue(this)) return false;

               Step.StartStep("waiting for a handling slot to retry");
               return await _coordinator.WaitForCapacityAndStartRetryAsync(this).caf();
            }

            ///<summary>Marks the tessage failed, logs <paramref name="reason"/> and releases the execution before an administrative<br/>
            /// retry can enqueue the same tessage.</summary>
            Task MarkFailedAsync(Exception lastFailure, string reason)
            {
               Step.StartStep("waiting for its turn to be marked failed");
               return _coordinator.MarkFailedExclusivelyAsync(async () =>
               {
                  Step.StartStep("marking it failed");
                  var markedFailedUtc = await _tessageStorage.MarkAsFailedAsync(TransportTessage, _stopping).caf();
                  this.Log().Error(lastFailure, $"Marked tessage {TessageId}, sent by endpoint {Sender}, failed: {reason}. It isn't handled again until it is retried, and the endpoint goes on with the tessages behind it.");
                  _coordinator.Failed(this, lastFailure);
                  _administrationTevents.PublishTessageMarkedFailed(AsFailingTessage(), markedFailedUtc, lastFailure);
               });
            }

            ///<summary>Captures the failure details used to create the administration tevent asynchronously.</summary>
            FailingTessage AsFailingTessage() =>
               new(TessageId, Sender, TransportTessage.TessageTypeId.Type.GetFullNameCompilable, TransportTessage.DeserializedApplicationTessage, _failureHistory.FailedHandlingAttempts, _failureHistory.FailingDuration);

            internal HandlerExecutionTask(TransportTessage.Incoming transportTessage, EndpointId sender, HandlingFailureHistory failureHistory, InboxHandlingChoices inboxHandling, HandlingOrderScope orderScope, Coordinator coordinator, ITaskRunner taskRunner, ITessageStorage tessageStorage, IScopeFactory scopeFactory, TessageHandlerExecutor executor, RetryPolicy retryPolicy, AdministrationTeventDispatcher administrationTevents, NonTransactionalTommandRegistration? nonTransactionalHandler, CancellationToken stopping)
            {
               TessageId = transportTessage.TessageId;
               TransportTessage = transportTessage;
               Sender = sender;
               NonTransactionalHandler = nonTransactionalHandler;
               OrderScope = orderScope;
               _transactionTimeout = inboxHandling.TransactionTimeout;
               _failureHistory = failureHistory;
               _coordinator = coordinator;
               _taskRunner = taskRunner;
               _tessageStorage = tessageStorage;
               _scopeFactory = scopeFactory;
               _executor = executor;
               _retryPolicy = retryPolicy;
               _administrationTevents = administrationTevents;
               _stopping = stopping;
               if(transportTessage.TessageTypeId.Type == typeof(ScheduledTeventPublication))
               {
                  EarliestHandlingTimeUtc = ((ScheduledTeventPublication)transportTessage.GetOrDeserializeTessage()).EarliestHandlingTimeUtc;
                  _tessageTask = (publication, unitOfWork, cancellationToken) => ((ScheduledTeventPublication)publication).PublishAsync(unitOfWork, cancellationToken);
               }
               else _tessageTask = CreateTessageTask();
            }

            //Refactor: Switching should not be necessary. See also inbox.
            Func<object, IUnitOfWorkResolver, CancellationToken, Task> CreateTessageTask() =>
               TransportTessage.TessageTypeEnum switch
               {
                  //The whole wrapped tevent travels the wire, so a received tevent arrives already wrapped; Wrapped normalizes and passes it through unchanged.
                  TransportTessageType.ExactlyOnceTevent  => (tessage, unitOfWork, cancellationToken) => _executor.ExecuteTeventHandlersAsync(PublisherTevent.WrapIfNeeded((ITevent)tessage), unitOfWork, cancellationToken),
                  TransportTessageType.ExactlyOnceTommand => (tessage, unitOfWork, cancellationToken) => _executor.ExecuteTommandHandlerAsync((IExactlyOnceTommand)tessage, unitOfWork, cancellationToken),
                  TransportTessageType.BestEffortTevent => throw new ArgumentOutOfRangeException(),
                  _                                     => throw new ArgumentOutOfRangeException()
               };
         }
      }
   }
}
