using Compze.Tessaging.Administration;
using Compze.Tessaging.TessageBus._private.AtLeastOnce;
using Compze.DependencyInjection;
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
         /// handled or marked failed, a tessage that keeps its place in the order (<see cref="HandlingOrder.AsAdmitted"/>) holds up<br/>
         /// every other tessage that keeps its place.</summary>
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
            TimeSpan _retryDelayBeforeThisTry;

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

            ///<summary>Whether the tessage keeps its place in the order the inbox handles tessages in, as its handlers' registrations<br/>
            /// chose (<see cref="HandlingOrder"/>).</summary>
            internal bool KeepsItsPlaceInTheOrder { get; }

            ///<summary>True for a tessage the endpoint sent itself, which took its place in the line as it was admitted, in its<br/>
            /// sender's transaction. False for one the recovery scan enqueued, whatever sent it: such tessages are in the line<br/>
            /// before any the endpoint sends itself in this process.</summary>
            internal bool IsSentByTheEndpointToItself { get; }

            ///<summary>True while the transaction of the sender of a tessage the endpoint sent itself hasn't committed: the tessage<br/>
            /// has its place in the line, and neither it nor any tessage the endpoint sent itself behind it may be handled yet.</summary>
            internal bool AwaitsItsSendersCommit { get; private set; }

            ///<summary>The sender of this tessage, which the endpoint sent itself, committed: the tessage may be handled.</summary>
            internal void ItsSenderCommitted() => AwaitsItsSendersCommit = false;

            public void Execute() => _taskRunner.Run($"Handling inbox tessage {TessageId}", ExecuteCoreAsync,
                                                     afterReportingFailure: () => _coordinator.StopDispatchingAfterAFatalFailure(this));

            async Task ExecuteCoreAsync()
            {
               if(NonTransactionalHandler is {} registration)
               {
                  await RunNonTransactionalTryAsync(registration).caf();
                  return;
               }
               _failingClockStartedAt = _coordinator._clock.Timestamp();
               try
               {
                  await HandleTryingAgainWhileItFailsAsync().caf();
               }
               catch(OperationCanceledException) when(_stopping.IsCancellationRequested)
               {
                  this.Log().Info($"Leaving tessage {TessageId} unhandled: the endpoint stopped handling while the tessage was being tried, or waited to be tried again. The recovery scan at the endpoint's next start enqueues it again, ahead of the tessages behind it.");
                  _coordinator.LeftUnhandledAtStop(this);
               }
            }

            async Task RunNonTransactionalTryAsync(NonTransactionalTommandRegistration registration)
            {
               var stopping = _coordinator._stopTries.Token;
               Step.Began("running its non-transactional handler");
               try
               {
                  var outcome = await _coordinator._tommandRunner!.ExecuteAsync(TransportTessage, Sender, registration, stopping).caf();
                  if(outcome.RetryAt is {} retryAt)
                  {
                     EarliestHandlingTimeUtc = retryAt;
                     Step.Began("waiting in the inbox's line to be tried again");
                     _coordinator.TryAgainWhenDue(this);
                  }
                  else if(outcome.TerminalFailure is {} failure) _coordinator.Failed(this, failure);
                  else _coordinator.Succeeded(this);
               }
               catch(OperationCanceledException) when(stopping.IsCancellationRequested)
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
                     await MarkFailedAsync(failure, $"{_failuresSoFar.FailedTries} tries of it failed, for {_failuresSoFar.FailingTime}, and the endpoint's retry policy is {_retryPolicy}").caf();
                     return;
                  }

                  var delay = DelayBeforeTryingAgain(failure);
                  if(EarliestHandlingTimeUtc is {} earliest)
                  {
                     _retryDelayBeforeThisTry = delay;
                     //A clock rewind during a failed try can put even an immediate retry before the original deadline.
                     var retryAt = _coordinator.UtcNow + delay;
                     EarliestHandlingTimeUtc = retryAt > earliest ? retryAt : earliest;
                     Step.Began("waiting in the inbox's line to be tried again");
                     _coordinator.TryAgainWhenDue(this);
                     return;
                  }
                  await WaitBeforeTryingAgainAsync(delay).caf();
               }
            }

            ///<summary>Deserializes the tessage for its handlers, before its first try: what that fails with, or null if it didn't. The<br/>
            /// body and the endpoint's types are the same at every try, so a failure here is one no try can mend.</summary>
            Exception? TheFailureToDeserializeIt()
            {
               Step.Began("deserializing it");
               try
               {
                  TransportTessage.DeserializeTessageAndCacheForNextCall();
                  return null;
               }
#pragma warning disable CA1031 //Whatever deserializing the body fails with, the tessage is marked failed with it: see MarkFailedAtItsFirstTryAsync.
               catch(Exception exception)
#pragma warning restore CA1031
               {
                  return exception;
               }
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

               await MarkFailedAsync(failureNoTryCanMend, "the endpoint can't deserialize it, which no try can mend").caf();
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
                  var wipTry = Compze.Tessaging._private.Diagnostics.WipStepTimings.Start();
                  var wip = wipTry;
                  //A unit of work, so that what the handler's work finds from the transaction alone, such as the taggregate
                  //stores' unit of work, finds this one.
                  await _scopeFactory.ExecuteUnitOfWorkAsync(async unitOfWork =>
                  {
                     //The claim rides this handling transaction, so it and the handler's work commit or roll back as one:
                     //a second execution of the same tessage - whatever produced it - skips before running any handler.
                     Compze.Tessaging._private.Diagnostics.WipStepTimings.Stop("try 1: begin the unit of work", wip); wip = Compze.Tessaging._private.Diagnostics.WipStepTimings.Start();
                     Step.Began("claiming it for handling");
                     var claimedIt = await _tessageStorage.TryClaimForHandlingAsync(TransportTessage, _stopping).caf();
                     Compze.Tessaging._private.Diagnostics.WipStepTimings.Stop("try 2: claim", wip); wip = Compze.Tessaging._private.Diagnostics.WipStepTimings.Start();
                     if(!claimedIt)
                     {
                        claimed = false;
                        return;
                     }
                     //The success write is provisional until the handler's transaction commits. Do the cancellable SQL
                     //before entering the handler: a handler that completes despite forced stop can still commit its work.
                     Step.Began("marking it as succeeded, in the unit of work that handles it");
                     await _tessageStorage.MarkAsSucceededAsync(TransportTessage, _stopping).caf();
                     Compze.Tessaging._private.Diagnostics.WipStepTimings.Stop("try 3: mark succeeded", wip); wip = Compze.Tessaging._private.Diagnostics.WipStepTimings.Start();
                     _stopping.ThrowIfCancellationRequested();
                     Step.Began("running its handlers");
                     await _tessageTask(TransportTessage.DeserializeTessageAndCacheForNextCall(), unitOfWork, _stopping).caf();
                     Compze.Tessaging._private.Diagnostics.WipStepTimings.Stop("try 4: handler", wip); wip = Compze.Tessaging._private.Diagnostics.WipStepTimings.Start();
                     Step.Began("committing the unit of work that handled it");
                  }, _transactionTimeout).caf();
                  Compze.Tessaging._private.Diagnostics.WipStepTimings.Stop("try 5: commit", wip);
                  Compze.Tessaging._private.Diagnostics.WipStepTimings.Stop("try, in all", wipTry);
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
               var failuresSoFar = _failuresSoFar.AndAFailedTryAfterFailingFor(_failuresSoFar.FailingTime + _retryDelayBeforeThisTry + _coordinator._clock.ElapsedSince(_failingClockStartedAt));
               var details = HandlingFailure.Of(failure);
               _stopping.ThrowIfCancellationRequested();
               Step.Began("recording a failed try of its handling");
               if(!await _tessageStorage.TryRecordFailedTryAsync(TransportTessage, details, failuresSoFar.FailingTime, _stopping).caf()) return false;

               _failuresSoFar = failuresSoFar;
               _retryDelayBeforeThisTry = TimeSpan.Zero;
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

               this.Log().Warning(failure, $"Handling tessage {TessageId}, sent by endpoint {Sender}, failed. It is tried again in {delay}: {_failuresSoFar.FailedTries} tries of it have failed, for {_failuresSoFar.FailingTime}, and the endpoint's retry policy is {_retryPolicy}.");
               return delay;
            }

            ///<summary>Waits <paramref name="delay"/> before the next try. Meanwhile the tessage is none of the tries the inbox runs at<br/>
            /// once, so that a failing tessage, which mostly waits, keeps no other from being handled. It keeps its place in the handling<br/>
            /// order all the while. Once it has waited, it takes its place among the running tries again, ahead of the tessages in the<br/>
            /// line, waiting for room if as many tries run as the inbox runs at once.</summary>
            async Task WaitBeforeTryingAgainAsync(TimeSpan delay)
            {
               //Tried again at once: it stays one of the tries the inbox runs at once.
               if(delay == TimeSpan.Zero) return;

               _coordinator.StartedWaitingToBeTriedAgain();
               var isDue = false;
               try
               {
                  Step.Began("waiting to be tried again");
                  await _coordinator._clock.DelayAsync(delay, _stopping).caf();
                  _coordinator.BecameDueToBeTriedAgain();
                  isDue = true;
                  Step.Began("waiting for room among the tries the inbox runs at once, to be tried again");
                  await _coordinator.BeginItsNextTryOnceThereIsRoomAsync().caf();
               }
               catch
               {
                  _coordinator.GaveUpWaitingToBeTriedAgain(isDue);
                  throw;
               }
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

            internal HandlerExecutionTask(TransportTessage.InComing transportTessage, EndpointId sender, HandlingFailuresSoFar failuresSoFar, InboxHandlingChoices inboxHandling, bool sentByTheEndpointToItself, Coordinator coordinator, ITaskRunner taskRunner, ITessageStorage tessageStorage, IScopeFactory scopeFactory, TessageHandlerExecutor executor, RetryPolicy retryPolicy, AdministrationTeventDispatcher administrationTevents, NonTransactionalTommandRegistration? nonTransactionalHandler, CancellationToken stopping)
            {
               TessageId = transportTessage.TessageId;
               TransportTessage = transportTessage;
               Sender = sender;
               NonTransactionalHandler = nonTransactionalHandler;
               KeepsItsPlaceInTheOrder = nonTransactionalHandler == null && inboxHandling.Order == HandlingOrder.AsAdmitted;
               _transactionTimeout = inboxHandling.TransactionTimeout;
               IsSentByTheEndpointToItself = sentByTheEndpointToItself;
               AwaitsItsSendersCommit = sentByTheEndpointToItself;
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
