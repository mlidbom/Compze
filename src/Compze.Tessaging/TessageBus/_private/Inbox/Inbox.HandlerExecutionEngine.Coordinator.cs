using System.Transactions;
using Compze.Threading;
using Compze.Threading.Tasks;
using Compze.Contracts;
using Compze.DependencyInjection;
using Compze.Tessaging.TessageBus._private.AtLeastOnce;
using Compze.Tessaging.TessageTypes;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Logging;
using Compze.Tessaging.Administration._private.Tevents;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Engine.HandlerRegistration;
using Compze.Tessaging.Engine.HandlerRegistration._private;
using Compze.Tessaging.Engine._private;
using Compze.Tessaging._internal.TessagesInFlight;
using Compze.Tessaging._private.SystemBX.ThreadingBX;
using Compze.Threading.ResourceAccess;
using Compze.Tessaging._private.Transport;

namespace Compze.Tessaging.TessageBus._private.Inbox;

partial class Inbox
{
   partial class HandlerExecutionEngine
   {
      //refactor: Consider moving all tessage type specific responsibilities into the tessage class or other class. Probably create more subtypes so that no type checking is required. See also inbox.
      // ReSharper disable once ArrangeTypeMemberModifiers ReSharper is confused: a nested class is private without it, and the engine hands out an AdmissionOfATessageSentToItself.
      internal partial class Coordinator(ITessagesInFlightTracker globalStateTracker, ITaskRunner taskRunner, ITessageStorage tessageStorage, IScopeFactory scopeFactory, TessageHandlerExecutor executor, TessageHandlerRoster roster, OrderingPartitioner orderingPartitioner, RetryPolicy retryPolicy, AdministrationTeventDispatcher administrationTevents, EndpointId endpointId, InboxClock clock) : IDisposable
      {
         readonly ITaskRunner _taskRunner = taskRunner;
         readonly TessageHandlerRoster _roster = roster;
         readonly OrderingPartitioner _orderingPartitioner = orderingPartitioner;
         readonly ITessageStorage _tessageStorage = tessageStorage;
         readonly IScopeFactory _scopeFactory = scopeFactory;
         readonly TessageHandlerExecutor _executor = executor;
         readonly RetryPolicy _retryPolicy = retryPolicy;
         readonly AdministrationTeventDispatcher _administrationTevents = administrationTevents;
         readonly EndpointId _endpointId = endpointId;
         readonly IAwaitableThreadShared<NonThreadsafeImplementation> _implementation = IAwaitableThreadShared.New(new NonThreadsafeImplementation(globalStateTracker, endpointId, clock, roster.NonTransactionalRegistrations));

         ///<summary>Cancelled when handling stops: it ends the wait for the next dispatchable tessage, and every wait of a<br/>
         /// tessage to be tried again.</summary>
         readonly CancellationTokenSource _stopping = new();

         readonly InboxClock _clock = clock;

         internal DateTime UtcNow => _clock.UtcNow;

         NonTransactionalTommandRunner? _tommandRunner;
         readonly CancellationTokenSource _stopTries = new();
         Task _notifyingTries = Task.CompletedTask;
         internal async Task OpenTommandRunnerAsync(CancellationToken stopping)
         {
            if(!_roster.HasNonTransactionalHandlers) return;
            var scope = _scopeFactory.BeginScope();
            await using var _ = scope.caf();
            _tommandRunner = scope.Resolver.Resolve<NonTransactionalTommandRunner>();
            await _tommandRunner.OpenAsync(stopping).caf();
         }

         internal Task CloseTommandRunnerAfterJoiningAsync() => _tommandRunner?.CloseAfterJoiningAsync() ?? Task.CompletedTask;

         internal bool IsStopping => _stopping.IsCancellationRequested;

         ///<summary>Waits for the next tessage that may be dispatched, and dispatches it; throws an<br/>
         /// <see cref="OperationCanceledException"/> once handling has stopped (<see cref="StopAsync"/>).</summary>
         internal HandlerExecutionTask AwaitExecutableHandlerExecutionTask()
         {
            while(true)
            {
               HandlerExecutionTask? ready = null;
               //Work waiting for its time is woken into the ready line by its alarm: see WorkAwaitingItsTime.
               _implementation.UpdateWhen(
                  it => (ready = it.FirstDispatchableTessage()) != null,
                  it =>
                  {
                     it.EnqueueDueWork();
                     if(!it.DispatchIfItsTimeHasCome(ready!)) ready = null;
                  },
                  _stopping.Token, WaitTimeout.Infinite);
               if(ready != null) return ready;
            }
         }

         ///<summary>Drains dispatchable work and joins every try. Cancellation ends the wait for new work.<br/>
         /// The endpoint awaits this join before releasing its process lock.</summary>
         internal async Task DrainAndStopAsync(CancellationToken cancellationToken)
         {
            _implementation.Update(implementation => implementation.StopTakingTessagesSentToItselfIntoTheLine());
            try { await _implementation.AwaitAsync(implementation => implementation.IsDrained, cancellationToken).caf(); }
            catch(OperationCanceledException) when(cancellationToken.IsCancellationRequested) {}
            await StopAsync().caf();
            await _notifyingTries.caf();
         }

         Task? _notifyingHandlers;
         Task StopDispatchingAsync() => _implementation.Update(implementation =>
         {
            implementation.StopDispatching();
            return _notifyingHandlers ??= _stopping.CancelAsync();
         });

         ///<summary>Stops dispatch before this execution gives up its place. The task runner has already reported
         /// its failure, so even a concurrent stop sees the cause before finishing its join.</summary>
         void StopDispatchingAfterAFatalFailure(HandlerExecutionTask execution)
         {
            _ = StopDispatchingAsync(); //StopAsync joins the cancellation callbacks.
            _implementation.Update(it => it.EndExecutionAfterAFatalFailure(execution));
         }

         ///<summary>Stops dispatch, cancels handlers and joins the running tries and any change of a failed mark.</summary>
         internal async Task StopAsync()
         {
            try { await StopDispatchingAsync().caf(); }
            finally { await _implementation.AwaitAsync(implementation => implementation.ExecutingCount == 0 && !implementation.AFailedMarkIsChanging).caf(); }
         }

         ///<summary>Stops dispatch when the endpoint forces its stop. StopAsync subsequently joins the work.</summary>
         internal CancellationTokenRegistration StopHandlingWhenCancelled(CancellationToken token)
         {
            _implementation.Update(it =>
            {
               it.StopDispatchingNonTransactionalTries();
               _notifyingTries = _stopTries.CancelAsync();
            });
            return token.Register(() => _ = StopDispatchingAsync());
         }

         internal void EnqueueTessageTask(TransportTessage.InComing tessage, EndpointId sender, HandlingFailuresSoFar failuresSoFar)
         {
            this.Log().Debug($"Enqueueing {tessage.TessageTypeEnum} tessage {tessage.TessageId}");
            //Made before the lock is taken: finding the tessage's ordering partition reads it from its body, and asks the endpoint's partitioner.
            var execution = NewHandlerExecutionTask(tessage, sender, failuresSoFar);
            _implementation.Update(implementation => implementation.EnqueueForHandling(execution));
         }

         ///<summary>Opens the admission of the tessages the endpoint sends itself: once the recovery scan has enqueued what the<br/>
         /// endpoint's previous process left unhandled, which must have its place in the line first, being older.</summary>
         internal void StartAdmittingTessagesSentToItself() => _implementation.Update(implementation => implementation.StartAdmittingTessagesSentToItself());

         ///<summary>Starts dispatching what the line holds, in its order: once the admission of the tessages the endpoint sends itself<br/>
         /// has opened, behind what the recovery scan took into the line, and once the endpoint's work when claimed has run.</summary>
         internal void StartHandling() => _implementation.Update(implementation => implementation.StartHandling());

         ///<summary>Begins admitting a tessage the endpoint sends itself, <paramref name="whatItAdmits"/>, which <paramref name="sendersTransaction"/><br/>
         /// writes, and which ends as that transaction does — see <see cref="AdmissionOfATessageSentToItself"/>. Throws before the admission<br/>
         /// opens (<see cref="StartAdmittingTessagesSentToItself"/>), and once it has closed (<see cref="StopAdmittingTessagesSentToItselfAsync"/>).</summary>
         internal AdmissionOfATessageSentToItself BeginAdmittingATessageSentToItself(string whatItAdmits, Transaction sendersTransaction)
         {
            var admission = new AdmissionOfATessageSentToItself(this, whatItAdmits);
            _implementation.Update(implementation => implementation.BeginAdmittingATessageSentToItself(admission));
            admission.EndAsItsSendersTransactionDoes(sendersTransaction);
            return admission;
         }

         ///<summary>Refuses new admissions and waits for every admitted sender transaction and administrative retry, telling<br/>
         /// <paramref name="reportTheUnitsOfWorkItWaitsFor"/> which those are, unless there are none.</summary>
         internal async Task StopAdmittingTessagesSentToItselfAsync(Action<IReadOnlyList<string>> reportTheUnitsOfWorkItWaitsFor)
         {
            var waitingFor = _implementation.Update(implementation =>
            {
               implementation.StopAdmittingTessagesSentToItself();
               return implementation.TheUnitsOfWorkTheClosedAdmissionWaitsFor();
            });
            if(waitingFor.Count != 0) reportTheUnitsOfWorkItWaitsFor(waitingFor);
            await _implementation.AwaitAsync(implementation => !implementation.AFailedMarkIsChanging && implementation.AdmissionsOfTessagesSentToItselfInProgress == 0).caf();
         }

         ///<summary>Runs <paramref name="markFailed"/>, which marks a tessage failed and releases it from the line, once no other<br/>
         /// change of a failed mark is under way (see <see cref="NonThreadsafeImplementation.AFailedMarkIsChanging"/>).</summary>
         internal async Task MarkFailedInTurnAsync(Func<Task> markFailed)
         {
            await _implementation.UpdateWhenAsync(implementation => !implementation.AFailedMarkIsChanging, implementation =>
            {
               _stopping.Token.ThrowIfCancellationRequested();
               implementation.BeginChangingAFailedMark();
            }, _stopping.Token).caf();
            try
            {
               await markFailed().caf();
            }
            finally
            {
               _implementation.Update(implementation => implementation.EndChangingAFailedMark());
            }
         }

         ///<summary>Runs <paramref name="retry"/>, which makes the tessage <paramref name="tessageId"/> unhandled again if it is<br/>
         /// marked failed, and enqueues it, once no other change of a failed mark is under way (see<br/>
         /// <see cref="NonThreadsafeImplementation.AFailedMarkIsChanging"/>). Doesn't run it while the line holds the tessage,<br/>
         /// which is then not marked failed: so a retry never waits for a try of the tessage to end. Refused over the span in<br/>
         /// which the inbox refuses the tessages the endpoint sends itself: before its recovery scan, and once the endpoint's stop<br/>
         /// has ended (see <see cref="StartAdmittingTessagesSentToItself"/> and <see cref="StopAdmittingTessagesSentToItselfAsync"/>).<br/>
         /// <paramref name="cancellationToken"/>, the administering caller's, ends the wait for the turn and the retry's write as<br/>
         /// the endpoint's stop does: a retry whose write committed finishes its change to the line.</summary>
         internal async Task RetryInTurnAsync(TessageId tessageId, Func<CancellationToken, Task> retry, CancellationToken cancellationToken)
         {
            using var callerOrStopping = CancellationTokenSource.CreateLinkedTokenSource(_stopping.Token, cancellationToken);
            if(!await _implementation.UpdateWhenAsync(implementation => !implementation.AFailedMarkIsChanging, implementation => implementation.TryBeginRetrying(tessageId), callerOrStopping.Token).caf())
               return;

            try
            {
               await retry(callerOrStopping.Token).caf();
            }
            finally
            {
               _implementation.Update(implementation => implementation.EndChangingAFailedMark());
            }
         }

         ///<summary>Enqueues a retried tessage behind every tessage enqueued before it, as at its arrival. Its failing time is<br/>
         /// zero, as the retry recorded it, so that its retry policy starts over.</summary>
         internal void EnqueueRetriedTessageTask(TransportTessage.InComing tessage, EndpointId sender, HandlingFailuresSoFar failuresSoFar)
         {
            this.Log().Debug($"Enqueueing retried {tessage.TessageTypeEnum} tessage {tessage.TessageId}");
            State.Assert(failuresSoFar.FailingTime == TimeSpan.Zero, $"Retried tessage {tessage.TessageId} was enqueued with the failing time {failuresSoFar.FailingTime}: a retry starts its retry policy over.");
            var execution = NewHandlerExecutionTask(tessage, sender, failuresSoFar);
            _implementation.Update(implementation => implementation.EnqueueForHandling(execution));
         }

         HandlerExecutionTask NewHandlerExecutionTask(TransportTessage.InComing tessage, EndpointId sender, HandlingFailuresSoFar failuresSoFar)
         {
            var type = tessage.TessageTypeId.Type;
            var registration = _roster.NonTransactionalHandlerFor(type);
            State.Assert(!typeof(IAtLeastOnceTommand).IsAssignableFrom(type) || typeof(IExactlyOnceTommand).IsAssignableFrom(type) || registration != null,
                         $"Endpoint {_endpointId} owes handling of {type}, but has no compatible nontransactional registration. Restore its handler and restart this endpoint on its store.");
            var inboxHandling = InboxHandlingOf(tessage);
            return new HandlerExecutionTask(tessage, sender, failuresSoFar, inboxHandling, PlaceInTheHandlingOrderOf(tessage, registration, inboxHandling), this, _taskRunner, _tessageStorage,
               _scopeFactory, _executor, _retryPolicy, _administrationTevents, registration, _stopping.Token);
         }

         ///<summary>Where <paramref name="tessage"/> keeps its place in the handling order: an at-least-once tommand, of the<br/>
         /// non-transactional <paramref name="registration"/>, only in the ordering partition the partitioner names for it; any other,<br/>
         /// unless its handlers all gave up their place, in the ordering partition named for it or else in the endpoint's order.</summary>
         PlaceInTheHandlingOrder PlaceInTheHandlingOrderOf(TransportTessage.InComing tessage, NonTransactionalTommandRegistration? registration, InboxHandlingChoices inboxHandling) =>
            registration != null ? _orderingPartitioner.PlaceOf(tessage, inNoOrderingPartition: PlaceInTheHandlingOrder.None)
            : inboxHandling.Order == HandlingOrder.AsAdmitted ? _orderingPartitioner.PlaceOf(tessage, inNoOrderingPartition: PlaceInTheHandlingOrder.InTheEndpointsOrder)
            : PlaceInTheHandlingOrder.None;

         //Refactor: Switching should not be necessary. See also inbox.
         InboxHandlingChoices InboxHandlingOf(TransportTessage.InComing tessage) =>
            tessage.TessageTypeId.Type == typeof(ScheduledTeventPublication)
               ? InboxHandlingChoices.Chosen(HandlingOrder.None, transactionTimeout: null)
               : tessage.TessageTypeEnum switch
            {
               TransportTessageType.ExactlyOnceTevent  => _roster.InboxHandlingOfTheTevent(tessage.TessageTypeId.Type),
               TransportTessageType.ExactlyOnceTommand => _roster.InboxHandlingOfTheTommand(tessage.TessageTypeId.Type),
               TransportTessageType.BestEffortTevent => throw new ArgumentOutOfRangeException(nameof(tessage), "The inbox handles no best-effort tevent."),
               _                                     => throw new ArgumentOutOfRangeException(nameof(tessage))
            };

         void Succeeded(HandlerExecutionTask queuedTessageInformation) => _implementation.Update(implementation => implementation.Succeeded(queuedTessageInformation));

         void Failed(HandlerExecutionTask queuedTessageInformation, Exception exception) => _implementation.Update(implementation => implementation.Failed(queuedTessageInformation, exception));

         void LeftUnhandledAtStop(HandlerExecutionTask queuedTessageInformation) => _implementation.Update(implementation => implementation.LeftUnhandledAtStop(queuedTessageInformation));

         void RecordedFailedTry(HandlerExecutionTask queuedTessageInformation, Exception exception) => _implementation.Update(implementation => implementation.RecordedFailedTry(queuedTessageInformation, exception));

         void TryAgainWhenDue(HandlerExecutionTask execution)
            => _implementation.Update(it => it.TryAgainWhenDue(execution));

         ///<summary>Keeps <paramref name="executing"/>, whose try failed, out of the line if its ordering partition is offline — see<br/>
         /// <see cref="NonThreadsafeImplementation.KeptAsItsPartitionIsOffline"/>.</summary>
         bool KeptAsItsPartitionIsOffline(HandlerExecutionTask executing) => _implementation.Update(implementation => implementation.KeptAsItsPartitionIsOffline(executing));

         ///<summary><paramref name="executing"/> begins to wait to be tried again: until its next try it is none of the tries the inbox<br/>
         /// runs at once, though it keeps its place in the handling order. False when, its ordering partition offline, it was kept instead.</summary>
         bool StartedWaitingToBeTriedAgain(HandlerExecutionTask executing) => _implementation.Update(implementation => implementation.StartedWaitingToBeTriedAgain(executing));

         ///<summary><paramref name="executing"/>, waiting to be tried again, has waited long enough: from now on it waits only for room<br/>
         /// among the tries of its kind (<see cref="BeginItsNextTryOnceThereIsRoomAsync"/>), and no tessage of its kind is dispatched<br/>
         /// from the line before it. False when, its ordering partition offline, it was kept instead.</summary>
         bool BecameDueToBeTriedAgain(HandlerExecutionTask executing) => _implementation.Update(implementation => implementation.BecameDueToBeTriedAgain(executing));

         ///<summary>Completes once the inbox has room for another try of <paramref name="executing"/>'s kind, having taken that room for<br/>
         /// its next try, or once its ordering partition is offline, having kept it: false then. Throws an<br/>
         /// <see cref="OperationCanceledException"/> once handling has stopped.</summary>
         async Task<bool> BeginItsNextTryOnceThereIsRoomAsync(HandlerExecutionTask executing) =>
            await _implementation.UpdateWhenAsync(implementation => implementation.HasRoomFor(executing) || implementation.IsOfAnOfflineOrderingPartition(executing),
                                                  implementation => implementation.BeginsItsNextTry(executing), _stopping.Token).caf();

         ///<summary>From now on, the inbox tries none of <paramref name="partition"/>'s tessages, until it is brought back online — see<br/>
         /// <see cref="NonThreadsafeImplementation.TakeOffline"/>.</summary>
         internal void TakeOffline(OrderingPartitionId partition) => _implementation.Update(implementation => implementation.TakeOffline(partition));

         ///<summary>Takes <paramref name="partition"/>'s kept tessages back into the line, at its end, in their order.</summary>
         internal void BringOnline(OrderingPartitionId partition) => _implementation.Update(implementation => implementation.BringOnline(partition));

         ///<summary>From now on, work waiting for its time is woken into the ready line when it comes due by the<br/>
         /// <see cref="InboxClock"/>.</summary>
         internal void StartClock() => _implementation.Update(it => it.StartWakingDueWorkWith(WakeForDueWork));

         void WakeForDueWork() => _implementation.Update(it => it.EnqueueDueWork());

         public void Dispose()
         {
            _implementation.Update(it => it.Dispose());
            _stopTries.Dispose();
            _stopping.Dispose();
         }

         public class NonThreadsafeImplementation : IDisposable
         {
            ///<summary>The most transactional tries the inbox runs at once. A tessage waiting to be tried again is none of them, though it<br/>
            /// executes still, and keeps its place in the handling order.</summary>
            const int MostTransactionalTriesRunningAtOnce = 20;
            readonly ITessagesInFlightTracker _globalStateTracker;
            readonly EndpointId _endpointId;
            readonly WorkAwaitingItsTime _workAwaitingItsTime;

            ///<summary>The line, which tells the tessages-in-flight tracker of the tessages it keeps out of it: a kept tessage isn't in<br/>
            /// flight, as one waiting for its time isn't, until its ordering partition is back online.</summary>
            readonly Line _line;

            ///<summary>The executing tessages, each with what it does: runs a try, or waits to be tried again.</summary>
            readonly Dictionary<HandlerExecutionTask, WhatItDoes> _executing = [];
            bool _dispatchingStopped;

            readonly TriesOfAKind _transactionalTries = new(MostTransactionalTriesRunningAtOnce);
            readonly IReadOnlyDictionary<NonTransactionalTommandRegistration, TriesOfAKind> _triesOfEachNonTransactionalRegistration;

            ///<summary>Whether a tessage waiting in the line may be tried now: it is a <see cref="Line.FirstDispatchable"/> condition, made once.</summary>
            readonly Func<HandlerExecutionTask, bool> _mayBeTriedNow;

            internal NonThreadsafeImplementation(ITessagesInFlightTracker globalStateTracker, EndpointId endpointId, InboxClock clock, IReadOnlyCollection<NonTransactionalTommandRegistration> nonTransactionalRegistrations)
            {
               _globalStateTracker = globalStateTracker;
               _endpointId = endpointId;
               _workAwaitingItsTime = new WorkAwaitingItsTime(clock);
               _line = new Line(kept: it => _globalStateTracker.DoneWith(it.TransportTessage, _endpointId, exception: null),
                                takenBackIn: it =>
                                {
                                   it.Step.Began("waiting for its turn in the inbox's line, its ordering partition back online");
                                   _globalStateTracker.EnqueuedForHandling(it.TransportTessage, _endpointId, it.Step);
                                });
               _triesOfEachNonTransactionalRegistration = nonTransactionalRegistrations.ToDictionary(it => it, it => new TriesOfAKind(it.MaximumConcurrentHandlingAttempts));
               _mayBeTriedNow = MayBeTriedNow;
            }

            ///<summary>From now on, the inbox tries none of <paramref name="partition"/>'s tessages: the line keeps them out of it, and a<br/>
            /// tessage of it waiting to be tried again ends its wait, to be kept. A try under way runs to its end.</summary>
            internal void TakeOffline(OrderingPartitionId partition)
            {
               _line.TakeOffline(partition);
               foreach(var (executing, whatItDoes) in _executing)
                  if(whatItDoes == WhatItDoes.WaitsToBeTriedAgain && executing.Place.OrderingPartition == partition) executing.ItsPartitionWentOffline();
            }

            internal void BringOnline(OrderingPartitionId partition) => _line.BringOnline(partition);

            ///<summary>Keeps <paramref name="executing"/>, which wasn't handled, out of the line if its ordering partition is offline: its<br/>
            /// execution then ends, and its failing clock stops until it is dispatched again.</summary>
            ///<returns>Whether it was kept.</returns>
            internal bool KeptAsItsPartitionIsOffline(HandlerExecutionTask executing)
            {
               if(!_line.IsOfAnOfflineOrderingPartition(executing)) return false;

               EndExecution(executing);
               executing.WasKept();
               _line.Keep(executing);
               return true;
            }

            internal void StopDispatchingNonTransactionalTries()
            {
               foreach(var tries in _triesOfEachNonTransactionalRegistration.Values) tries.Stop();
            }

            ///<summary>The tries of <paramref name="execution"/>'s kind: the transactional tries, or those of its non-transactional registration.</summary>
            TriesOfAKind TriesOf(HandlerExecutionTask execution) =>
               execution.NonTransactionalHandler is {} registration ? _triesOfEachNonTransactionalRegistration[registration] : _transactionalTries;

            ///<summary>Whether the inbox has room to run a try of <paramref name="execution"/>, among the tries of its kind.</summary>
            internal bool HasRoomFor(HandlerExecutionTask execution) => TriesOf(execution).HaveRoom;

            internal bool IsOfAnOfflineOrderingPartition(HandlerExecutionTask tessage) => _line.IsOfAnOfflineOrderingPartition(tessage);

            ///<summary>Whether a try of <paramref name="waitingInTheLine"/> may begin now: there is room for it among the tries of its kind,<br/>
            /// and no tessage due to be tried again waits for that room, which goes first.</summary>
            bool MayBeTriedNow(HandlerExecutionTask waitingInTheLine) => TriesOf(waitingInTheLine).HaveRoomForATessageFromTheLine;

            ///<summary>True while no try runs, of any kind.</summary>
            bool NoTryRuns => _transactionalTries.NoneRun && _triesOfEachNonTransactionalRegistration.Values.All(it => it.NoneRun);

            AdmissionOfTessagesSentToItself _admissionOfTessagesSentToItself = AdmissionOfTessagesSentToItself.NotYetOpen;
            bool _tessagesSentToItselfTakeAPlaceInTheLine = true;

            ///<summary>The admissions of the tessages the endpoint sends itself that are in progress: from before their senders'<br/>
            /// transactions write their rows to those transactions' ends.</summary>
            readonly HashSet<AdmissionOfATessageSentToItself> _admissionsOfTessagesSentToItselfInProgress = [];

            internal int AdmissionsOfTessagesSentToItselfInProgress => _admissionsOfTessagesSentToItselfInProgress.Count;

            ///<summary>False once the endpoint has begun to stop: a tessage it sends itself then waits for its next start.</summary>
            internal bool TakesTessagesSentToItselfIntoTheLine => _tessagesSentToItselfTakeAPlaceInTheLine && !_dispatchingStopped;

            ///<summary>True when nothing more will be handled before stopping: no try runs, so every executing tessage, if any, waits<br/>
            /// to be tried again, and no waiting tessage can be dispatched until one of them is. A tessage that keeps its place in the<br/>
            /// order and waits to be tried again holds up the waiting tessages it must stay in order with. A waiting tessage whose sender<br/>
            /// hasn't committed counts as one that can be dispatched: its sender's end makes it ready, or withdraws it.</summary>
            internal bool IsDrained => !_handlingHasStarted
                                    || NoTryRuns && _line.NothingCanBeDispatchedUntilAnExecutingTessageIsDone(HasRoomFor);

            ///<summary>False until the endpoint starts handling (<see cref="StartHandling"/>): nothing is dispatched until then. A recovered<br/>
            /// handler can send the endpoint a tommand or schedule a tevent, so handling starts only once the admission of the tessages the<br/>
            /// endpoint sends itself has opened behind the recovered rows. If recovery fails, none of them has started, and the next endpoint<br/>
            /// process recovers them. And it starts only once the endpoint's work when claimed has run, which its handlers may rely on.</summary>
            bool _handlingHasStarted;
            internal int WaitingCount => _line.Count;
            internal int ExecutingCount => _executing.Count;

            internal bool DispatchIfItsTimeHasCome(HandlerExecutionTask ready)
            {
               //The clock may have moved backwards while a ready publication waited for a handling slot.
               if(_workAwaitingItsTime.TryPostpone(ready))
               {
                  _line.Leave(ready);
                  _globalStateTracker.DoneWith(ready.TransportTessage, _endpointId, exception: null);
                  return false;
               }

               Dispatching(ready);
               return true;
            }

            ///<summary>The first tessage in the line that may be dispatched now: one the inbox has room to try, which no tessage due to be<br/>
            /// tried again goes before, and which no tessage it must stay in order with holds up (<see cref="Line"/>).</summary>
            internal HandlerExecutionTask? FirstDispatchableTessage() =>
               !_handlingHasStarted || _dispatchingStopped ? null : _line.FirstDispatchable(_mayBeTriedNow);

            ///<summary>Takes <paramref name="tessage"/> into the line, to be handled: in flight, for the tessages-in-flight tracker,<br/>
            /// until the endpoint is done with it.</summary>
            internal void EnqueueForHandling(HandlerExecutionTask tessage)
            {
               if(!_workAwaitingItsTime.TryPostpone(tessage)) EnqueueReady(tessage);
            }

            void EnqueueReady(HandlerExecutionTask execution)
            {
               _globalStateTracker.EnqueuedForHandling(execution.TransportTessage, _endpointId, execution.Step);
               _line.TakeAPlace(execution);
            }

            internal void StartWakingDueWorkWith(Action wakeForDueWork)
            {
               _workAwaitingItsTime.StartWakingWith(wakeForDueWork);
               EnqueueDueWork();
            }

            public void Dispose() => _workAwaitingItsTime.Dispose();

            internal void EnqueueDueWork()
            {
               if(TakesTessagesSentToItselfIntoTheLine) _workAwaitingItsTime.ReleaseDueWork(EnqueueReady);
            }

            internal void TryAgainWhenDue(HandlerExecutionTask execution)
            {
               StopExecuting(execution);
               if(_workAwaitingItsTime.TryPostpone(execution))
                  _globalStateTracker.DoneWith(execution.TransportTessage, _endpointId, exception: null);
               else
                  _line.TakeAPlace(execution); //An immediate retry stays in flight.
            }

            ///<summary>Takes a tessage the endpoint sent itself into the line, where it may not be dispatched before its sender<br/>
            /// commits (<see cref="AdmissionOfATessageSentToItselfCommitted"/>), and is withdrawn if its sender doesn't<br/>
            /// (<see cref="AdmissionOfATessageSentToItselfWithdrawn"/>).</summary>
            internal void EnqueueAwaitingItsSendersCommit(HandlerExecutionTask placeInTheLine) => _line.TakeAPlaceAwaitingItsSendersCommit(placeInTheLine);

            internal void StopDispatching() => _dispatchingStopped = true;

            internal void StopTakingTessagesSentToItselfIntoTheLine() => _tessagesSentToItselfTakeAPlaceInTheLine = false;

            internal void StartAdmittingTessagesSentToItself()
            {
               State.Assert(_admissionOfTessagesSentToItself == AdmissionOfTessagesSentToItself.NotYetOpen);
               _admissionOfTessagesSentToItself = AdmissionOfTessagesSentToItself.Open;
            }

            internal void StartHandling()
            {
               State.Assert(_admissionOfTessagesSentToItself == AdmissionOfTessagesSentToItself.Open,
                            $"Handling starts once the admission of the tessages the endpoint sends itself has opened behind what the recovery scan took into the line, and before the endpoint's stop closes it. It is {_admissionOfTessagesSentToItself}.");
               _handlingHasStarted = true;
            }

            internal void BeginAdmittingATessageSentToItself(AdmissionOfATessageSentToItself admission)
            {
               State.Assert(_admissionOfTessagesSentToItself != AdmissionOfTessagesSentToItself.NotYetOpen,
                            () => "The endpoint sent a tommand to itself before it had started. It handles such a tommand in its own inbox, where what its previous process left unhandled must take its place in the line first, being older: send it once the endpoint has started.");
               State.Assert(_admissionOfTessagesSentToItself != AdmissionOfTessagesSentToItself.Closed,
                            () => "The endpoint sent a tommand to itself after its stop had ended. It handles such a tommand in its own inbox, which the endpoint's next process may already own: send it before stopping the endpoint.");
               _admissionsOfTessagesSentToItselfInProgress.Add(admission);
            }

            internal void StopAdmittingTessagesSentToItself() => _admissionOfTessagesSentToItself = AdmissionOfTessagesSentToItself.Closed;

            ///<summary>The units of work the closed admission waits for, each described by what it sent the endpoint.</summary>
            ///<remarks>The endpoint's stop closes the admission once it has joined every unit of work the endpoint runs itself: its<br/>
            /// inbox's, and those of the calls it admitted. So a sender whose transaction hasn't ended by then runs in a unit of work<br/>
            /// the application runs itself.</remarks>
            internal IReadOnlyList<string> TheUnitsOfWorkTheClosedAdmissionWaitsFor() =>
            [
               .._admissionsOfTessagesSentToItselfInProgress.Select(it => $"one that sent it {it.WhatItAdmits}"),
               ..AFailedMarkIsChanging ? ["an administrative retry of a tessage marked failed"] : Array.Empty<string>()
            ];

            ///<summary>True while a tessage's failed mark changes, together with the line: while a tessage is marked failed and<br/>
            /// released from the line, or a retried tessage is made unhandled again and enqueued. One such change at a time, so<br/>
            /// that no retry finds a tessage marked failed while the line still holds it.</summary>
            internal bool AFailedMarkIsChanging { get; private set; }

            internal void BeginChangingAFailedMark()
            {
               State.Assert(!AFailedMarkIsChanging);
               AFailedMarkIsChanging = true;
            }

            ///<summary>Begins retrying the tessage <paramref name="tessageId"/>, unless the line holds it: false then.</summary>
            internal bool TryBeginRetrying(TessageId tessageId)
            {
               State.Assert(_admissionOfTessagesSentToItself != AdmissionOfTessagesSentToItself.NotYetOpen,
                            () => "A tessage marked failed was retried before the endpoint had started. Its inbox takes retries once its recovery scan has enqueued what its previous process left unhandled, which the scan would otherwise enqueue a second time: retry it once the endpoint has started.");
               State.Assert(_admissionOfTessagesSentToItself != AdmissionOfTessagesSentToItself.Closed,
                            () => "A tessage marked failed was retried after the endpoint's stop had ended. Its next process may already own its inbox: retry it there.");
               if(Holds(tessageId)) return false;

               BeginChangingAFailedMark();
               return true;
            }

            bool Holds(TessageId tessageId) => _line.Holds(tessageId) || _executing.Keys.Any(it => it.TessageId == tessageId);

            internal void EndChangingAFailedMark() => AFailedMarkIsChanging = false;

            ///<summary>The sender of a tessage the endpoint sent itself committed: the tessage, if it took a place in the line, may<br/>
            /// be handled, and is in flight until it is, or until the line keeps it out, as its ordering partition is offline.</summary>
            internal void AdmissionOfATessageSentToItselfCommitted(AdmissionOfATessageSentToItself admission, HandlerExecutionTask? placeInTheLine)
            {
               State.Assert(_admissionsOfTessagesSentToItselfInProgress.Remove(admission));
               if(placeInTheLine == null) return;
               if(_workAwaitingItsTime.TryPostpone(placeInTheLine))
                  _line.Leave(placeInTheLine);
               else
               {
                  _globalStateTracker.EnqueuedForHandling(placeInTheLine.TransportTessage, _endpointId, placeInTheLine.Step);
                  _line.ItsSenderCommitted(placeInTheLine);
               }
            }

            ///<summary>The sender of a tessage the endpoint sent itself didn't commit: the tessage's row rolled back with it, and<br/>
            /// its place in the line is withdrawn.</summary>
            internal void AdmissionOfATessageSentToItselfWithdrawn(AdmissionOfATessageSentToItself admission, HandlerExecutionTask? placeInTheLine)
            {
               State.Assert(_admissionsOfTessagesSentToItselfInProgress.Remove(admission));
               if(placeInTheLine != null) _line.Leave(placeInTheLine);
            }

            enum AdmissionOfTessagesSentToItself
            {
               NotYetOpen,
               Open,
               Closed
            }

            internal void RecordedFailedTry(HandlerExecutionTask executing, Exception exception) => _globalStateTracker.FailedTry(executing.TransportTessage, _endpointId, exception);

            ///<returns>False when, its ordering partition offline, it was kept instead (<see cref="KeptAsItsPartitionIsOffline"/>).</returns>
            internal bool StartedWaitingToBeTriedAgain(HandlerExecutionTask executing)
            {
               if(KeptAsItsPartitionIsOffline(executing)) return false;

               Changes(executing, from: WhatItDoes.RunsATry, to: WhatItDoes.WaitsToBeTriedAgain);
               TriesOf(executing).OneEnded();
               return true;
            }

            ///<returns>False when, its ordering partition offline, it was kept instead (<see cref="KeptAsItsPartitionIsOffline"/>).</returns>
            internal bool BecameDueToBeTriedAgain(HandlerExecutionTask executing)
            {
               if(KeptAsItsPartitionIsOffline(executing)) return false;

               Changes(executing, from: WhatItDoes.WaitsToBeTriedAgain, to: WhatItDoes.IsDueToBeTriedAgain);
               TriesOf(executing).ATessageBecameDueToBeTriedAgain();
               return true;
            }

            ///<summary><paramref name="executing"/>, due to be tried again, takes its place among the tries of its kind that run.</summary>
            ///<returns>False when, its ordering partition offline, it was kept instead (<see cref="KeptAsItsPartitionIsOffline"/>).</returns>
            internal bool BeginsItsNextTry(HandlerExecutionTask executing)
            {
               if(KeptAsItsPartitionIsOffline(executing)) return false;

               Changes(executing, from: WhatItDoes.IsDueToBeTriedAgain, to: WhatItDoes.RunsATry);
               TriesOf(executing).ATessageDueToBeTriedAgainBegan();
               return true;
            }

            void Changes(HandlerExecutionTask executing, WhatItDoes from, WhatItDoes to)
            {
               State.Assert(_executing[executing] == from, $"Tessage {executing.TessageId} was to change from {from} to {to}, but it {_executing[executing]}.");
               _executing[executing] = to;
            }

            internal void Succeeded(HandlerExecutionTask queuedTessageInformation) => DoneWith(queuedTessageInformation, exception: null);

            internal void Failed(HandlerExecutionTask queuedTessageInformation, Exception exception) => DoneWith(queuedTessageInformation, exception);

            ///<summary>The tessage's execution ended without it being handled or marked failed: the tessages-in-flight tracker<br/>
            /// is not told it is done, since it isn't. It still holds up the tessages it must stay in order with<br/>
            /// (<see cref="Line.LeftUnhandledAtStop"/>).</summary>
            internal void LeftUnhandledAtStop(HandlerExecutionTask executing)
            {
               EndExecution(executing);
               _line.LeftUnhandledAtStop(executing);
            }

            internal void EndExecutionAfterAFatalFailure(HandlerExecutionTask execution)
            {
               //Publishing the terminal administration tevent can fail after Failed has already released the execution.
               if(_executing.ContainsKey(execution)) StopExecuting(execution);
            }

            void Dispatching(HandlerExecutionTask dispatchable)
            {
               this.Log().Debug($"Dispatching {dispatchable.TransportTessage.TessageTypeEnum} tessage {dispatchable.TessageId} (executing: {ExecutingCount + 1}, waiting: {_line.Count})");
               _executing.Add(dispatchable, WhatItDoes.RunsATry);
               TriesOf(dispatchable).OneBegan();
               _line.Dispatching(dispatchable);
            }

            void DoneWith(HandlerExecutionTask doneExecuting, Exception? exception)
            {
               this.Log().Debug($"Done with {doneExecuting.TransportTessage.TessageTypeEnum} tessage {doneExecuting.TessageId}{(exception != null ? " (FAILED)" : "")} (executing: {ExecutingCount - 1}, waiting: {_line.Count})");
               StopExecuting(doneExecuting);
               _globalStateTracker.DoneWith(doneExecuting.TransportTessage, _endpointId, exception);
            }

            void StopExecuting(HandlerExecutionTask executing)
            {
               EndExecution(executing);
               _line.StoppedExecuting(executing);
            }

            ///<summary>Takes <paramref name="executing"/> out of the executing tessages, and out of the room of its kind of tries that<br/>
            /// it held, whatever it was doing.</summary>
            void EndExecution(HandlerExecutionTask executing)
            {
               State.Assert(_executing.Remove(executing, out var whatItDid), $"Tessage {executing.TessageId} ended an execution it didn't have.");
               if(whatItDid == WhatItDoes.RunsATry) TriesOf(executing).OneEnded();
               else if(whatItDid == WhatItDoes.IsDueToBeTriedAgain) TriesOf(executing).ATessageDueToBeTriedAgainStoppedWaiting();
            }

            ///<summary>What an executing tessage does.</summary>
            enum WhatItDoes
            {
               ///<summary>Runs a try: it is one of the tries of its kind that run.</summary>
               RunsATry,

               ///<summary>Waits for the time it is to be tried again: none of the tries that run.</summary>
               WaitsToBeTriedAgain,

               ///<summary>Has waited long enough to be tried again, and waits for room among the tries of its kind: before any tessage<br/>
               /// of its kind in the line.</summary>
               IsDueToBeTriedAgain
            }
         }
      }
   }
}
