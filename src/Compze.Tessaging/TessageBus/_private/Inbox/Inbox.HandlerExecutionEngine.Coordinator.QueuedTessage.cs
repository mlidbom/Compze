using Compze.Tessaging.Administration;
using Compze.Tessaging.TessageBus._private.AtLeastOnce;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Logging;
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
         ///<summary>The handling of one received tessage: tried, and tried again while it fails, for as long as the endpoint's<br/>
         /// <see cref="RetryPolicy"/> allow, and then marked failed. A tessage whose body the endpoint can't deserialize is marked failed<br/>
         /// at its first try, unless the policy never gives up (<see cref="RetryPolicy.GivesUpOnAFailureNoTryCanMend"/>). Until it is<br/>
         /// handled or marked failed, a tessage that keeps its place in the order (<see cref="Place"/>) holds up the tessages it must<br/>
         /// stay in order with. An at-least-once tommand is tried as its non-transactional registration decides.</summary>
         ///<remarks>A failed try counts once recorded. A failure to record it or mark the tessage failed stops dispatch
         /// before this execution leaves its place. The next start reads the committed rows in admission order.</remarks>
         // ReSharper disable once MemberCanBePrivate.Local Resharper is just confused....
         internal class HandlerExecutionTask
         {
            internal readonly TransportTessage.InComing TransportTessage;
            readonly Coordinator _coordinator;
            readonly Func<object, IUnitOfWorkResolver, CancellationToken, Task> _tessageTask;
            readonly ITaskRunner _taskRunner;
            readonly ITessageStorage _tessageStorage;
            readonly IScopeFactory _scopeFactory;
            readonly TessageHandlerExecutor _executor;
            readonly RetryPolicy _retryPolicy;
            readonly AdministrationTeventDispatcher _administrationTevents;
            readonly CancellationToken _stopping;

            ///<summary>How long the transaction of a try of the tessage's handling may run before it times out, as its handlers'<br/>
            /// registrations chose.</summary>
            readonly TimeSpan _transactionTimeout;
            readonly HandlingRetrySchedule _handlerFailures = new();

            ///<summary>How the tessage's handling has failed, up to its last recorded failed try, this endpoint's earlier<br/>
            /// processes included.</summary>
            HandlingFailuresSoFar _failuresSoFar;

            ///<summary>When the time that counts toward the failing time of <see cref="_failuresSoFar"/> began: when this<br/>
            /// execution began or when its last failed try was recorded. A timestamp of the <see cref="InboxClock"/>.</summary>
            long _failingClockStartedAt;

            ///<summary>The failing time since the last recorded failed try that this execution's failing clock doesn't measure: a<br/>
            /// scheduled publication's wait for its time out of the line, or what the tessage failed for before it was kept, as its<br/>
            /// ordering partition went offline. The time it was kept doesn't count.</summary>
            TimeSpan _failingTimeOffThisExecutionsClock;

            ///<summary>Completed as the tessage's ordering partition goes offline while it waits for its time to be tried again: a new<br/>
            /// one for each wait.</summary>
            TaskCompletionSource _itsPartitionWentOffline = new(TaskCreationOptions.RunContinuationsAsynchronously);

            ///<summary>True once the next try is the one made as the tessage's retries run out: after it fails, the tessage is<br/>
            /// marked failed, however close to the limit the clock then reads. A wait can end a little early or late by the<br/>
            /// clock, and the last try is decided, not measured.</summary>
            bool _theNextTryIsTheLast;

            ///<summary>What the handling of the tessage is doing, for the tessages-in-flight tracker to show when the testing host's wait<br/>
            /// for no tessages in flight times out.</summary>
            internal TessageHolderStep Step { get; } = new("waiting for its turn in the inbox's line");

            internal DateTime? EarliestHandlingTimeUtc { get; private set; }
            internal NonTransactionalTommandRegistration? NonTransactionalHandler { get; }
            internal TessageId TessageId { get; }

            ///<summary>The endpoint that sent the tessage: the endpoint itself, for a tessage it sent itself.</summary>
            internal EndpointId Sender { get; }

            ///<summary>The tessage's place in the order the inbox handles tessages in: none when its handlers' registrations gave it up<br/>
            /// (<see cref="HandlingOrder"/>), or else in the ordering partition the endpoint's partitioner names for it, or in the<br/>
            /// endpoint's order. An at-least-once tommand keeps its place only in an ordering partition.</summary>
            internal PlaceInTheHandlingOrder Place { get; }

            public void Execute() => _taskRunner.Run($"Handling inbox tessage {TessageId}", ExecuteCoreAsync,
                                                     afterReportingFailure: () => _coordinator.StopDispatchingAfterAFatalFailure(this));

            ///<summary>The tessage's ordering partition went offline while it waits to be tried again: its wait ends, so that it is<br/>
            /// kept. Called under the coordinator's lock, so it doesn't run what awaits the wait.</summary>
            internal void ItsPartitionWentOffline() => _itsPartitionWentOffline.TrySetResult();

            ///<summary>The tessage, which wasn't handled, was kept as its ordering partition went offline: its execution has ended, and<br/>
            /// its failing clock stops until it is dispatched again. Called under the coordinator's lock, which its next dispatch takes.</summary>
            internal void WasKept()
            {
               _failingTimeOffThisExecutionsClock += _coordinator._clock.ElapsedSince(_failingClockStartedAt);
               Step.Began("held out of the inbox's line, as its ordering partition is offline");
            }

            async Task ExecuteCoreAsync()
            {
               if(NonTransactionalHandler is {} registration)
               {
                  await RunNonTransactionalTriesAsync(registration).caf();
                  return;
               }
               _failingClockStartedAt = _coordinator._clock.Timestamp();
               try
               {
                  await HandleTryingAgainWhileItFailsAsync().caf();
               }
               catch(OperationCanceledException) when(_stopping.IsCancellationRequested)
               {
                  this.Log().Info($"Leaving tessage {TessageId} unhandled: the endpoint stopped handling while the tessage was being handled, or waited to be retried. The recovery scan at the endpoint's next start enqueues it again, ahead of the tessages behind it.");
                  _coordinator.LeftUnhandledAtStop(this);
               }
            }

            ///<summary>Runs the tries of an at-least-once tommand, as its non-transactional <paramref name="registration"/> decides them.<br/>
            /// One that keeps its place in an ordering partition waits in it to be tried again. One that keeps no place leaves the line<br/>
            /// to wait, and takes a place at its end once it is due. Its tries are cancelled as the endpoint's stop begins, and a wait<br/>
            /// ends as handling stops.</summary>
            async Task RunNonTransactionalTriesAsync(NonTransactionalTommandRegistration registration)
            {
               var stopTries = _coordinator._stopTries.Token;
               try
               {
                  while(true)
                  {
                     Step.Began("running its non-transactional handler");
                     var outcome = await _coordinator._tommandRunner!.ExecuteAsync(TransportTessage, Sender, registration, stopTries).caf();
                     if(outcome.RetryAt is not {} retryAt)
                     {
                        if(outcome.TerminalFailure is {} failure) _coordinator.Failed(this, failure);
                        else _coordinator.Succeeded(this);
                        return;
                     }

                     if(!Place.KeepsAPlace)
                     {
                        EarliestHandlingTimeUtc = retryAt;
                        Step.Began("waiting in the inbox's line to be retried");
                        _coordinator.TryAgainWhenDue(this);
                        return;
                     }

                     if(!await WaitBeforeTryingAgainAsync(retryAt - _coordinator.UtcNow).caf()) return;
                  }
               }
               catch(OperationCanceledException) when(stopTries.IsCancellationRequested || _stopping.IsCancellationRequested)
               {
                  _coordinator.LeftUnhandledAtStop(this);
               }
            }

            async Task HandleTryingAgainWhileItFailsAsync()
            {
               if(TheFailureToDeserializeIt() is {} unreadable && _retryPolicy.GivesUpOnAFailureNoTryCanMend)
               {
                  await MarkFailedAtItsFirstTryAsync(unreadable).caf();
                  return;
               }

               while(true)
               {
                  _stopping.ThrowIfCancellationRequested();

                  if(await TryHandleAsync().caf() is not {} failure)
                  {
                     _coordinator.Succeeded(this);
                     return;
                  }

                  //A try that fails once handling has stopped is the endpoint stopping, not the tessage failing: its handlers were
                  //handed the stopping token, cancelled, and gave up. So the try doesn't count, and the tessage is left unhandled
                  //for the next start.
                  _stopping.ThrowIfCancellationRequested();

                  if(!await TryRecordFailedTryAsync(failure).caf())
                  {
                     _coordinator.Succeeded(this);
                     return;
                  }

                  if(_theNextTryIsTheLast || _retryPolicy.GivesUpAfterFailingFor(_failuresSoFar.FailingTime))
                  {
                     await MarkFailedAsync(failure, $"{_failuresSoFar.FailedTries} handling attempts of it failed, for {_failuresSoFar.FailingTime}, and the endpoint's retry policy is {_retryPolicy}").caf();
                     return;
                  }

                  var delay = DelayBeforeTryingAgain(failure);
                  if(EarliestHandlingTimeUtc is {} earliest)
                  {
                     _failingTimeOffThisExecutionsClock = delay;
                     //A clock rewind during a failed try can put even an immediate retry before the original deadline.
                     var retryAt = _coordinator.UtcNow + delay;
                     EarliestHandlingTimeUtc = retryAt > earliest ? retryAt : earliest;
                     Step.Began("waiting in the inbox's line to be retried");
                     _coordinator.TryAgainWhenDue(this);
                     return;
                  }
                  if(!await WaitBeforeTryingAgainAsync(delay).caf()) return;
               }
            }

            ///<summary>Deserializes the tessage for its handlers, before its first try: what that fails with, or null if it didn't. The<br/>
            /// body and the endpoint's types are the same at every try, so a failure here is one no try can mend.</summary>
            Exception? TheFailureToDeserializeIt()
            {
               Step.Began("deserializing it");
               return TransportTessage.TheFailureToDeserializeAndKeepIt();
            }

            ///<summary>Records <paramref name="failureNoTryCanMend"/> as the tessage's first failed try, and marks it failed: trying<br/>
            /// again would only hold up the tessages behind it for as long as the retry policy allows. A tessage whose handling<br/>
            /// turns out to have committed already, as in an earlier process, succeeded.</summary>
            async Task MarkFailedAtItsFirstTryAsync(Exception failureNoTryCanMend)
            {
               if(!await TryRecordFailedTryAsync(failureNoTryCanMend).caf())
               {
                  _coordinator.Succeeded(this);
                  return;
               }

               await MarkFailedAsync(failureNoTryCanMend, "the endpoint can't deserialize it, which no attempt can fix").caf();
            }

            ///<summary>One try: a unit of work that claims the tessage, runs its handlers and marks it succeeded, all of which<br/>
            /// commit or roll back as one.</summary>
            ///<returns>Null when the tessage was handled, or was not this execution's to handle; otherwise what the try failed with.</returns>
            async Task<Exception?> TryHandleAsync()
            {
               var claimed = true;
               try
               {
                  Step.Began("beginning the unit of work that handles it");
                  //A unit of work, so that what the handler's work finds from the transaction alone, such as the taggregate
                  //stores' unit of work, finds this one.
                  await _scopeFactory.ExecuteUnitOfWorkAsync(async unitOfWork =>
                  {
                     //The claim rides this handling transaction, so it and the handler's work commit or roll back as one:
                     //a second execution of the same tessage - whatever produced it - skips before running any handler.
                     Step.Began("claiming it for handling");
                     if(!await _tessageStorage.TryClaimForHandlingAsync(TransportTessage, _stopping).caf())
                     {
                        claimed = false;
                        return;
                     }
                     //The success write is provisional until the handler's transaction commits. Do the cancellable SQL
                     //before entering the handler: a handler that completes despite forced stop can still commit its work.
                     Step.Began("marking it as succeeded, in the unit of work that handles it");
                     await _tessageStorage.MarkAsSucceededAsync(TransportTessage, _stopping).caf();
                     _stopping.ThrowIfCancellationRequested();
                     Step.Began("running its handlers");
                     await _tessageTask(TransportTessage.DeserializeTessageAndCacheForNextCall(), unitOfWork, _stopping).caf();
                     Step.Began("committing the unit of work that handled it");
                  }, _transactionTimeout).caf();
               }
#pragma warning disable CA1031 //Whatever a try fails with, the tessage is tried again or marked failed: see HandleTryingAgainWhileItFailsAsync.
               catch(Exception exception)
#pragma warning restore CA1031
               {
                  return exception;
               }

               if(claimed) this.Log().Debug($"Transactional tessage {TessageId} completed successfully");
               else this.Log().Info($"Skipping tessage {TessageId}: its handling already finished.");
               return null;
            }

            ///<summary>Records the failed try. False when the handling transaction actually committed and only its
            /// acknowledgement failed. A storage exception stops the endpoint with this tessage still at the head.</summary>
            async Task<bool> TryRecordFailedTryAsync(Exception failure)
            {
               var failuresSoFar = _failuresSoFar.AndAFailedTryAfterFailingFor(_failuresSoFar.FailingTime + _failingTimeOffThisExecutionsClock + _coordinator._clock.ElapsedSince(_failingClockStartedAt));
               var details = HandlingFailure.Of(failure);
               _stopping.ThrowIfCancellationRequested();
               Step.Began("recording a failed handling attempt");
               if(!await _tessageStorage.TryRecordFailedTryAsync(TransportTessage, details, failuresSoFar.FailingTime, _stopping).caf()) return false;

               _failuresSoFar = failuresSoFar;
               _failingTimeOffThisExecutionsClock = TimeSpan.Zero;
               _failingClockStartedAt = _coordinator._clock.Timestamp();
               _coordinator.RecordedFailedTry(this, failure);
               _administrationTevents.PublishTessageTryFailed(AsFailingTessage(), failure);
               return true;
            }

            TimeSpan DelayBeforeTryingAgain(Exception failure)
            {
               var delay = _handlerFailures.DelayAfterAnotherFailure();
               if(_retryPolicy.TimeLeftAfterFailingFor(_failuresSoFar.FailingTime) is {} timeLeft && timeLeft <= delay)
               {
                  delay = timeLeft;
                  _theNextTryIsTheLast = true;
               }

               this.Log().Warning(failure, $"Handling tessage {TessageId}, sent by endpoint {Sender}, failed. It is retried in {delay}: {_failuresSoFar.FailedTries} handling attempts of it have failed, for {_failuresSoFar.FailingTime}, and the endpoint's retry policy is {_retryPolicy}.");
               return delay;
            }

            ///<summary>Waits <paramref name="delay"/> before the next try. Meanwhile the tessage is none of the tries the inbox runs at<br/>
            /// once, so that a failing tessage, which mostly waits, keeps no other from being handled. It keeps its place in the handling<br/>
            /// order all the while. Once it has waited, it takes its place among the running tries of its kind again, ahead of the<br/>
            /// tessages in the line, waiting for room if as many of them run as the inbox runs at once. Should the wait end otherwise, as<br/>
            /// handling stops, the end of this execution gives back what it held (<see cref="LeftUnhandledAtStop"/>).</summary>
            ///<returns>False when the tessage was kept instead, as its ordering partition is offline: its execution has ended. Its<br/>
            /// wait ends as its partition goes offline. Should the partition be back online by then, it is tried again with no<br/>
            /// further wait.</returns>
            async Task<bool> WaitBeforeTryingAgainAsync(TimeSpan delay)
            {
               //Tried again at once: it stays one of the tries the inbox runs at once.
               if(delay <= TimeSpan.Zero) return !_coordinator.KeptAsItsPartitionIsOffline(this);

               _itsPartitionWentOffline = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
               //Set before its room is given up, by the clock as it was then: nothing that runs in the room meanwhile can delay its time.
               var waitingForItsTime = _coordinator._clock.DelayAsync(delay, _stopping);
               if(!_coordinator.StartedWaitingToBeTriedAgain(this)) return false;

               Step.Began("waiting to be retried");
               await Task.WhenAny(waitingForItsTime, _itsPartitionWentOffline.Task).caf();
               _stopping.ThrowIfCancellationRequested();
               if(!_coordinator.BecameDueToBeTriedAgain(this)) return false;

               Step.Began("waiting for room among the handling attempts the inbox runs at once, to be retried");
               return await _coordinator.BeginItsNextTryOnceThereIsRoomAsync(this).caf();
            }

            ///<summary>Marks the tessage failed, <paramref name="why"/> as the log tells it, and releases its place in one turn, so an<br/>
            /// administrative retry sees the committed mark and can take the row only after it has left the line.</summary>
            Task MarkFailedAsync(Exception lastFailure, string why)
            {
               Step.Began("waiting for its turn to be marked failed");
               return _coordinator.MarkFailedInTurnAsync(async () =>
               {
                  Step.Began("marking it failed");
                  var markedFailedUtc = await _tessageStorage.MarkAsFailedAsync(TransportTessage, _stopping).caf();
                  this.Log().Error(lastFailure, $"Marked tessage {TessageId}, sent by endpoint {Sender}, failed: {why}. It isn't handled again until it is retried, and the endpoint goes on with the tessages behind it.");
                  _coordinator.Failed(this, lastFailure);
                  _administrationTevents.PublishTessageMarkedFailed(AsFailingTessage(), markedFailedUtc, lastFailure);
               });
            }

            ///<summary>The tessage as an administration tevent tells of it now: a snapshot, which the tevent is made from later, off<br/>
            /// the handling's path.</summary>
            FailingTessage AsFailingTessage() =>
               new(TessageId, Sender, TransportTessage.TessageTypeId.Type, TransportTessage.DeserializedApplicationTessage, _failuresSoFar.FailedTries, _failuresSoFar.FailingTime);

            internal HandlerExecutionTask(TransportTessage.InComing transportTessage, EndpointId sender, HandlingFailuresSoFar failuresSoFar, InboxHandlingChoices inboxHandling, PlaceInTheHandlingOrder place, Coordinator coordinator, ITaskRunner taskRunner, ITessageStorage tessageStorage, IScopeFactory scopeFactory, TessageHandlerExecutor executor, RetryPolicy retryPolicy, AdministrationTeventDispatcher administrationTevents, NonTransactionalTommandRegistration? nonTransactionalHandler, CancellationToken stopping)
            {
               TessageId = transportTessage.TessageId;
               TransportTessage = transportTessage;
               Sender = sender;
               NonTransactionalHandler = nonTransactionalHandler;
               Place = place;
               _transactionTimeout = inboxHandling.TransactionTimeout;
               _failuresSoFar = failuresSoFar;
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
                  EarliestHandlingTimeUtc = ((ScheduledTeventPublication)transportTessage.DeserializeTessageAndCacheForNextCall()).EarliestHandlingTimeUtc;
                  _tessageTask = (publication, unitOfWork, cancellationToken) => ((ScheduledTeventPublication)publication).PublishWithinAsync(unitOfWork, cancellationToken);
               }
               else _tessageTask = CreateTessageTask();
            }

            //Refactor: Switching should not be necessary. See also inbox.
            Func<object, IUnitOfWorkResolver, CancellationToken, Task> CreateTessageTask() =>
               TransportTessage.TessageTypeEnum switch
               {
                  //The whole wrapped tevent travels the wire, so a received tevent arrives already wrapped; Wrapped normalizes and passes it through unchanged.
                  TransportTessageType.ExactlyOnceTevent  => (tessage, unitOfWork, cancellationToken) => _executor.ExecuteTeventHandlersAsync(PublisherTevent.Wrapped((ITevent)tessage), unitOfWork, cancellationToken),
                  TransportTessageType.ExactlyOnceTommand => (tessage, unitOfWork, cancellationToken) => _executor.ExecuteTommandHandlerAsync((IExactlyOnceTommand)tessage, unitOfWork, cancellationToken),
                  TransportTessageType.BestEffortTevent => throw new ArgumentOutOfRangeException(),
                  _                                     => throw new ArgumentOutOfRangeException()
               };
         }
      }
   }
}
