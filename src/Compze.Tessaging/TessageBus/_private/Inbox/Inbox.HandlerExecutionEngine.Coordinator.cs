using System.Transactions;
using Compze.Threading;
using Compze.Threading.Tasks;
using Compze.Internals.Contracts;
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
      // ReSharper disable once ArrangeTypeMemberModifiers The engine exposes Coordinator.SelfSendAdmission, so the nested coordinator must be internal.
      internal partial class Coordinator(ITessagesInFlightTracker globalStateTracker, ITaskRunner taskRunner, ITessageStorage tessageStorage, IScopeFactory scopeFactory, TessageHandlerExecutor executor, TessageHandlerMap handlerMap, OrderingPartitioner orderingPartitioner, RetryPolicy retryPolicy, AdministrationTeventDispatcher administrationTevents, EndpointId endpointId, InboxClock clock) : IDisposable
      {
         readonly ITaskRunner _taskRunner = taskRunner;
         readonly TessageHandlerMap _handlerMap = handlerMap;
         readonly OrderingPartitioner _orderingPartitioner = orderingPartitioner;
         readonly ITessageStorage _tessageStorage = tessageStorage;
         readonly IScopeFactory _scopeFactory = scopeFactory;
         readonly TessageHandlerExecutor _executor = executor;
         readonly RetryPolicy _retryPolicy = retryPolicy;
         readonly AdministrationTeventDispatcher _administrationTevents = administrationTevents;
         readonly EndpointId _endpointId = endpointId;
         readonly IAwaitableThreadShared<CoordinatorState> _implementation = IAwaitableThreadShared.New(new CoordinatorState(globalStateTracker, endpointId, clock, handlerMap.NonTransactionalRegistrations));

         ///<summary>Cancels dispatch and retry waits when handling stops.</summary>
         readonly CancellationTokenSource _stopping = new();

         readonly InboxClock _clock = clock;

         internal DateTime UtcNow => _clock.UtcNow;

         NonTransactionalTommandRunner? _tommandRunner;
         readonly CancellationTokenSource _stopNonTransactionalAttempts = new();
         Task _attemptCancellation = Task.CompletedTask;
         internal async Task OpenTommandRunnerAsync(CancellationToken stopping)
         {
            if(!_handlerMap.HasNonTransactionalHandlers) return;
            var scope = _scopeFactory.BeginScope();
            await using var _ = scope.caf();
            _tommandRunner = scope.Resolver.Resolve<NonTransactionalTommandRunner>();
            await _tommandRunner.OpenAsync(stopping).caf();
         }

         internal Task CloseTommandRunnerAfterJoiningAsync() => _tommandRunner?.CloseAfterJoiningAsync() ?? Task.CompletedTask;

         internal bool IsStopping => _stopping.IsCancellationRequested;

         ///<summary>Waits for the next dispatchable tessage. Throws <see cref="OperationCanceledException"/> when handling stops.</summary>
         internal HandlerExecutionTask AwaitNextDispatch()
         {
            while(true)
            {
               HandlerExecutionTask? ready = null;
               //The alarm on Coordinator.DelayedWorkQueue moves due work to the ready queue.
               _implementation.UpdateWhen(
                  it => (ready = it.FindFirstDispatchableTessage()) != null,
                  it =>
                  {
                     it.EnqueueDueWork();
                     if(!it.TryDispatchDueTessage(ready!)) ready = null;
                  },
                  _stopping.Token, WaitTimeout.Infinite);
               if(ready != null) return ready;
            }
         }

         ///<summary>Drains dispatchable work and waits for running handling attempts before releasing the process lock.<br/>
         /// Cancellation ends the wait for new work.</summary>
         internal async Task DrainAndStopAsync(CancellationToken cancellationToken)
         {
            _implementation.Update(implementation => implementation.StopEnqueuingSelfSends());
            try { await _implementation.AwaitAsync(implementation => implementation.IsDrained, cancellationToken).caf(); }
            catch(OperationCanceledException) when(cancellationToken.IsCancellationRequested) {}
            await StopAsync().caf();
            await _attemptCancellation.caf();
         }

         Task? _notifyingHandlers;
         Task StopDispatchingAsync() => _implementation.Update(implementation =>
         {
            implementation.StopDispatching();
            return _notifyingHandlers ??= _stopping.CancelAsync();
         });

         ///<summary>Stops dispatch before releasing the execution's ordering dependencies. The task runner reports<br/>
         /// the failure before a concurrent stop can finish.</summary>
         void StopDispatchingAfterFatalFailure(HandlerExecutionTask execution)
         {
            _ = StopDispatchingAsync(); //StopAsync joins the cancellation callbacks.
            _implementation.Update(it => it.EndExecutionAfterFatalFailure(execution));
         }

         ///<summary>Stops dispatch, cancels handlers and awaits running handling attempts and changes to failure status.</summary>
         internal async Task StopAsync()
         {
            try { await StopDispatchingAsync().caf(); }
            finally { await _implementation.AwaitAsync(implementation => implementation.ExecutingCount == 0 && !implementation.IsFailureStatusChanging).caf(); }
         }

         ///<summary>Stops dispatch on cancellation. <see cref="StopAsync"/> then waits for running work.</summary>
         internal CancellationTokenRegistration StopHandlingWhenCancelled(CancellationToken token)
         {
            _implementation.Update(it =>
            {
               it.StopNonTransactionalHandlingAttempts();
               _attemptCancellation = _stopNonTransactionalAttempts.CancelAsync();
            });
            return token.Register(() => _ = StopDispatchingAsync());
         }

         internal void EnqueueTessageTask(TransportTessage.Incoming tessage, EndpointId sender, HandlingFailureHistory failureHistory)
         {
            this.Log().Debug($"Enqueueing {tessage.TessageTypeEnum} tessage {tessage.TessageId}");
            //Determine the ordering partition before taking the lock. This deserializes the tessage and calls consumer code.
            var execution = CreateHandlerExecutionTask(tessage, sender, failureHistory);
            _implementation.Update(implementation => implementation.EnqueueForHandling(execution));
         }

         ///<summary>Opens admission for self-sent tessages after the recovery scan has queued older unhandled tessages.</summary>
         internal void OpenSelfSendAdmission() => _implementation.Update(implementation => implementation.OpenSelfSendAdmission());

         ///<summary>Starts dispatch after recovery, opening self-send admission and completing the endpoint's work on claim.</summary>
         internal void StartHandling() => _implementation.Update(implementation => implementation.StartHandling());

         ///<summary>Admits a self-sent tessage for the lifetime of <paramref name="senderTransaction"/>.<br/>
         /// Throws before <see cref="OpenSelfSendAdmission"/> or after <see cref="CloseSelfSendAdmissionAsync"/>.</summary>
         internal SelfSendAdmission StartSelfSendAdmission(string tessageDescription, Transaction senderTransaction)
         {
            var admission = new SelfSendAdmission(this, tessageDescription);
            _implementation.Update(implementation => implementation.StartSelfSendAdmission(admission));
            admission.RegisterTransactionCompletion(senderTransaction);
            return admission;
         }

         ///<summary>Rejects new admissions and waits for pending sender transactions and administrative retries.<br/>
         /// Calls <paramref name="reportPendingUnitsOfWork"/> if any remain.</summary>
         internal async Task CloseSelfSendAdmissionAsync(Action<IReadOnlyList<string>> reportPendingUnitsOfWork)
         {
            var pendingUnitsOfWork = _implementation.Update(implementation =>
            {
               implementation.CloseSelfSendAdmission();
               return implementation.GetPendingUnitsOfWork();
            });
            if(pendingUnitsOfWork.Count != 0) reportPendingUnitsOfWork(pendingUnitsOfWork);
            await _implementation.AwaitAsync(implementation => !implementation.IsFailureStatusChanging && implementation.PendingSelfSendAdmissionCount == 0).caf();
         }

         ///<summary>Serializes <paramref name="markFailed"/> with administrative retries so that marking a tessage failed<br/>
         /// and removing it from dispatch complete together.</summary>
         internal async Task MarkFailedExclusivelyAsync(Func<Task> markFailed)
         {
            await _implementation.UpdateWhenAsync(implementation => !implementation.IsFailureStatusChanging, implementation =>
            {
               _stopping.Token.ThrowIfCancellationRequested();
               implementation.StartFailureStatusChange();
            }, _stopping.Token).caf();
            try
            {
               await markFailed().caf();
            }
            finally
            {
               _implementation.Update(implementation => implementation.EndFailureStatusChange());
            }
         }

         ///<summary>Retries a failed tessage after any pending failure status change. Skips tessages already queued or executing.<br/>
         /// Rejects retries before recovery and after shutdown. Cancellation by the caller or endpoint cancels<br/>
         /// the wait and the write. A committed retry always completes its queue update.</summary>
         internal async Task RetryExclusivelyAsync(TessageId tessageId, Func<CancellationToken, Task> retry, CancellationToken cancellationToken)
         {
            using var linkedCancellation = CancellationTokenSource.CreateLinkedTokenSource(_stopping.Token, cancellationToken);
            if(!await _implementation.UpdateWhenAsync(implementation => !implementation.IsFailureStatusChanging, implementation => implementation.TryStartRetry(tessageId), linkedCancellation.Token).caf())
               return;

            try
            {
               await retry(linkedCancellation.Token).caf();
            }
            finally
            {
               _implementation.Update(implementation => implementation.EndFailureStatusChange());
            }
         }

         ///<summary>Enqueues a retried tessage at the end of the ready queue. The retry resets its failing duration to zero.</summary>
         internal void EnqueueRetriedTessageTask(TransportTessage.Incoming tessage, EndpointId sender, HandlingFailureHistory failureHistory)
         {
            this.Log().Debug($"Enqueueing retried {tessage.TessageTypeEnum} tessage {tessage.TessageId}");
            State.Assert(failureHistory.FailingDuration == TimeSpan.Zero, $"Retried tessage {tessage.TessageId} was enqueued with a failing duration of {failureHistory.FailingDuration}: a retry starts its retry policy over.");
            var execution = CreateHandlerExecutionTask(tessage, sender, failureHistory);
            _implementation.Update(implementation => implementation.EnqueueForHandling(execution));
         }

         HandlerExecutionTask CreateHandlerExecutionTask(TransportTessage.Incoming tessage, EndpointId sender, HandlingFailureHistory failureHistory)
         {
            var type = tessage.TessageTypeId.Type;
            var registration = _handlerMap.FindNonTransactionalTommandRegistration(type);
            State.Assert(!typeof(IAtLeastOnceTommand).IsAssignableFrom(type) || typeof(IExactlyOnceTommand).IsAssignableFrom(type) || registration != null,
                         $"Endpoint {_endpointId} owes handling of {type}, but has no compatible nontransactional registration. Restore its handler and restart this endpoint on its store.");
            var inboxHandling = GetInboxHandlingChoices(tessage);
            return new HandlerExecutionTask(tessage, sender, failureHistory, inboxHandling, GetHandlingOrderScope(tessage, registration, inboxHandling), this, _taskRunner, _tessageStorage,
               _scopeFactory, _executor, _retryPolicy, _administrationTevents, registration, _stopping.Token);
         }

         ///<summary>A nontransactional tommand is ordered only if the partitioner returns a partition. An ordered<br/>
         /// transactional tessage uses endpoint-wide ordering when the partitioner returns null.</summary>
         HandlingOrderScope GetHandlingOrderScope(TransportTessage.Incoming tessage, NonTransactionalTommandRegistration? registration, InboxHandlingChoices inboxHandling) =>
            registration != null ? _orderingPartitioner.GetHandlingOrderScope(tessage, defaultScope: HandlingOrderScope.Unordered)
            : inboxHandling.Order == HandlingOrder.Ordered ? _orderingPartitioner.GetHandlingOrderScope(tessage, defaultScope: HandlingOrderScope.EndpointWide)
            : HandlingOrderScope.Unordered;

         //Refactor: Switching should not be necessary. See also inbox.
         InboxHandlingChoices GetInboxHandlingChoices(TransportTessage.Incoming tessage) =>
            tessage.TessageTypeId.Type == typeof(ScheduledTeventPublication)
               ? InboxHandlingChoices.Create(HandlingOrder.Unordered, transactionTimeout: null)
               : tessage.TessageTypeEnum switch
            {
               TransportTessageType.ExactlyOnceTevent  => _handlerMap.GetTeventInboxHandling(tessage.TessageTypeId.Type),
               TransportTessageType.ExactlyOnceTommand => _handlerMap.GetTommandInboxHandling(tessage.TessageTypeId.Type),
               TransportTessageType.BestEffortTevent => throw new ArgumentOutOfRangeException(nameof(tessage), "The inbox handles no best-effort tevent."),
               _                                     => throw new ArgumentOutOfRangeException(nameof(tessage))
            };

         void Succeeded(HandlerExecutionTask queuedTessageInformation) => _implementation.Update(implementation => implementation.Succeeded(queuedTessageInformation));

         void Failed(HandlerExecutionTask queuedTessageInformation, Exception exception) => _implementation.Update(implementation => implementation.Failed(queuedTessageInformation, exception));

         void LeftUnhandledAtStop(HandlerExecutionTask queuedTessageInformation) => _implementation.Update(implementation => implementation.LeftUnhandledAtStop(queuedTessageInformation));

         void OnHandlingAttemptFailed(HandlerExecutionTask queuedTessageInformation, Exception exception) => _implementation.Update(implementation => implementation.OnHandlingAttemptFailed(queuedTessageInformation, exception));

         void ScheduleRetry(HandlerExecutionTask execution)
            => _implementation.Update(it => it.ScheduleRetry(execution));

         ///<summary>Holds an unhandled tessage outside the ready queue if its partition is offline.</summary>
         bool TryHoldOffline(HandlerExecutionTask executing) => _implementation.Update(implementation => implementation.TryHoldOffline(executing));

         ///<summary>Releases handling capacity for the retry delay while preserving ordering dependencies.<br/>
         /// Returns false if the tessage was held offline instead.</summary>
         bool TryStartRetryDelay(HandlerExecutionTask executing) => _implementation.Update(implementation => implementation.TryStartRetryDelay(executing));

         ///<summary>Gives the pending retry priority over the ready queue once its delay expires.<br/>
         /// Returns false if the tessage was held offline instead.</summary>
         bool TryMarkRetryDue(HandlerExecutionTask executing) => _implementation.Update(implementation => implementation.TryMarkRetryDue(executing));

         ///<summary>Waits for capacity and starts the next handling attempt. Returns false if the partition goes offline<br/>
         /// and throws <see cref="OperationCanceledException"/> if handling stops.</summary>
         async Task<bool> WaitForCapacityAndStartRetryAsync(HandlerExecutionTask executing) =>
            await _implementation.UpdateWhenAsync(implementation => implementation.HasCapacityFor(executing) || implementation.IsPartitionOffline(executing),
                                                  implementation => implementation.TryStartNextHandlingAttempt(executing), _stopping.Token).caf();

         ///<summary>Suspends new handling attempts in <paramref name="partition"/> until it comes online.</summary>
         internal void TakeOffline(OrderingPartitionId partition) => _implementation.Update(implementation => implementation.TakeOffline(partition));

         ///<summary>Appends tessages held offline to the ready queue in their original order.</summary>
         internal void BringOnline(OrderingPartitionId partition) => _implementation.Update(implementation => implementation.BringOnline(partition));

         ///<summary>Schedules a wakeup when the earliest delayed work becomes due according to the <see cref="InboxClock"/>.</summary>
         internal void StartClock() => _implementation.Update(it => it.StartDelayedWorkQueue(WakeForDueWork));

         void WakeForDueWork() => _implementation.Update(it => it.EnqueueDueWork());

         public void Dispose()
         {
            _implementation.Update(it => it.Dispose());
            _stopNonTransactionalAttempts.Dispose();
            _stopping.Dispose();
         }

         public class CoordinatorState : IDisposable
         {
            ///<summary>Maximum concurrent transactional handling attempts. A retry delay preserves ordering without using a slot.</summary>
            const int MaxConcurrentTransactionalHandlingAttempts = 20;
            readonly ITessagesInFlightTracker _globalStateTracker;
            readonly EndpointId _endpointId;
            readonly DelayedWorkQueue _delayedWorkQueue;

            ///<summary>The ready queue notifies the tracker when tessages leave or reenter flight as their partitions change state.</summary>
            readonly ReadyQueue _readyQueue;

            ///<summary>Current execution state for each dispatched tessage, including those waiting for a retry.</summary>
            readonly Dictionary<HandlerExecutionTask, ExecutionState> _executing = [];
            bool _dispatchingStopped;

            readonly HandlingAttemptCapacity _transactionalCapacity = new(MaxConcurrentTransactionalHandlingAttempts);
            readonly IReadOnlyDictionary<NonTransactionalTommandRegistration, HandlingAttemptCapacity> _capacityByRegistration;

            ///<summary>Cached capacity check for <see cref="ReadyQueue.FindFirstDispatchable"/>.</summary>
            readonly Func<HandlerExecutionTask, bool> _canStartHandling;

            internal CoordinatorState(ITessagesInFlightTracker globalStateTracker, EndpointId endpointId, InboxClock clock, IReadOnlyCollection<NonTransactionalTommandRegistration> nonTransactionalRegistrations)
            {
               _globalStateTracker = globalStateTracker;
               _endpointId = endpointId;
               _delayedWorkQueue = new DelayedWorkQueue(clock);
               _readyQueue = new ReadyQueue(onHeldOffline: it => _globalStateTracker.HandlingEnded(it.TransportTessage, _endpointId, exception: null),
                                onRequeued: it =>
                                {
                                   it.Step.StartStep("waiting in the inbox ready queue after its ordering partition came online");
                                   _globalStateTracker.EnqueuedForHandling(it.TransportTessage, _endpointId, it.Step);
                                });
               _capacityByRegistration = nonTransactionalRegistrations.ToDictionary(it => it, it => new HandlingAttemptCapacity(it.MaximumConcurrentHandlingAttempts));
               _canStartHandling = CanStartHandling;
            }

            ///<summary>Suspends dispatch in <paramref name="partition"/> and interrupts pending retry delays.<br/>
            /// An active handling attempt runs to completion.</summary>
            internal void TakeOffline(OrderingPartitionId partition)
            {
               _readyQueue.TakeOffline(partition);
               foreach(var (executing, executionState) in _executing)
                  if(executionState == ExecutionState.WaitingForRetry && executing.OrderScope.OrderingPartition == partition) executing.OnPartitionOffline();
            }

            internal void BringOnline(OrderingPartitionId partition) => _readyQueue.BringOnline(partition);

            ///<summary>Returns true if the tessage moves to an offline partition. This ends its execution and pauses its failing duration.</summary>
            internal bool TryHoldOffline(HandlerExecutionTask executing)
            {
               if(!_readyQueue.IsPartitionOffline(executing)) return false;

               EndExecution(executing);
               executing.OnHeldOffline();
               _readyQueue.HoldInterruptedTessageOffline(executing);
               return true;
            }

            internal void StopNonTransactionalHandlingAttempts()
            {
               foreach(var capacity in _capacityByRegistration.Values) capacity.Stop();
            }

            ///<summary>Capacity shared by transactional handlers or allocated to a single nontransactional registration.</summary>
            HandlingAttemptCapacity GetCapacity(HandlerExecutionTask execution) =>
               execution.NonTransactionalHandler is {} registration ? _capacityByRegistration[registration] : _transactionalCapacity;

            ///<summary>Whether another handling attempt can start for this registration.</summary>
            internal bool HasCapacityFor(HandlerExecutionTask execution) => GetCapacity(execution).HasCapacity;

            internal bool IsPartitionOffline(HandlerExecutionTask tessage) => _readyQueue.IsPartitionOffline(tessage);

            ///<summary>Whether the queued tessage can start a handling attempt without delaying a pending retry.</summary>
            bool CanStartHandling(HandlerExecutionTask queuedTessage) => GetCapacity(queuedTessage).CanDispatchFromReadyQueue;

            ///<summary>True while no handling attempts are running.</summary>
            bool IsHandlingIdle => _transactionalCapacity.IsIdle && _capacityByRegistration.Values.All(it => it.IsIdle);

            SelfSendAdmissionState _selfSendAdmissionState = SelfSendAdmissionState.NotYetOpen;
            bool _queueSelfSends = true;

            ///<summary>Self-send admissions pending completion of their sender transactions.</summary>
            readonly HashSet<SelfSendAdmission> _pendingSelfSendAdmissions = [];

            internal int PendingSelfSendAdmissionCount => _pendingSelfSendAdmissions.Count;

            ///<summary>False once the endpoint has begun to stop: a tessage it sends itself then waits for its next start.</summary>
            internal bool CanEnqueueSelfSends => _queueSelfSends && !_dispatchingStopped;

            ///<summary>True before handling starts or when no handling attempt is running and dispatch depends on an<br/>
            /// existing execution. Ordered retries block conflicting tessages while delayed. A self-send waiting<br/>
            /// for commit can still become dispatchable, so it can prevent the inbox from draining.</summary>
            internal bool IsDrained => !_handlingHasStarted
                                    || IsHandlingIdle && _readyQueue.IsDispatchBlockedUntilExecutionEnds(HasCapacityFor);

            ///<summary>Dispatch starts after the recovery scan, self-send admission and the endpoint's work on claim.<br/>
            /// Recovered handlers can send tommands to their own endpoint and schedule tevents. If recovery fails,<br/>
            /// the next process recovers the same rows.</summary>
            bool _handlingHasStarted;
            internal int WaitingCount => _readyQueue.Count;
            internal int ExecutingCount => _executing.Count;

            internal bool TryDispatchDueTessage(HandlerExecutionTask ready)
            {
               //The clock may have moved backwards while a ready publication waited for a handling slot.
               if(_delayedWorkQueue.TryPostpone(ready))
               {
                  _readyQueue.Withdraw(ready);
                  _globalStateTracker.HandlingEnded(ready.TransportTessage, _endpointId, exception: null);
                  return false;
               }

               Dispatching(ready);
               return true;
            }

            ///<summary>Finds the earliest ready tessage with handling capacity and no ordering dependency or retry ahead of it.</summary>
            internal HandlerExecutionTask? FindFirstDispatchableTessage() =>
               !_handlingHasStarted || _dispatchingStopped ? null : _readyQueue.FindFirstDispatchable(_canStartHandling);

            ///<summary>Queues the tessage for handling immediately or when its earliest handling time arrives.</summary>
            internal void EnqueueForHandling(HandlerExecutionTask tessage)
            {
               if(!_delayedWorkQueue.TryPostpone(tessage)) EnqueueReady(tessage);
            }

            void EnqueueReady(HandlerExecutionTask execution)
            {
               _globalStateTracker.EnqueuedForHandling(execution.TransportTessage, _endpointId, execution.Step);
               _readyQueue.Enqueue(execution);
            }

            internal void StartDelayedWorkQueue(Action wakeForDueWork)
            {
               _delayedWorkQueue.Start(wakeForDueWork);
               EnqueueDueWork();
            }

            public void Dispose() => _delayedWorkQueue.Dispose();

            internal void EnqueueDueWork()
            {
               if(CanEnqueueSelfSends) _delayedWorkQueue.ReleaseDueWork(EnqueueReady);
            }

            internal void ScheduleRetry(HandlerExecutionTask execution)
            {
               StopExecuting(execution);
               if(_delayedWorkQueue.TryPostpone(execution))
                  _globalStateTracker.HandlingEnded(execution.TransportTessage, _endpointId, exception: null);
               else
                  _readyQueue.Enqueue(execution); //An immediate retry stays in flight.
            }

            ///<summary>Reserves a position for a self-sent tessage. Commit makes it eligible for handling<br/>
            /// (<see cref="OnSelfSendCommitted"/>) and rollback withdraws it (<see cref="OnSelfSendWithdrawn"/>).</summary>
            internal void EnqueuePendingSenderCommit(HandlerExecutionTask execution) => _readyQueue.EnqueuePendingSenderCommit(execution);

            internal void StopDispatching() => _dispatchingStopped = true;

            internal void StopEnqueuingSelfSends() => _queueSelfSends = false;

            internal void OpenSelfSendAdmission()
            {
               State.Assert(_selfSendAdmissionState == SelfSendAdmissionState.NotYetOpen);
               _selfSendAdmissionState = SelfSendAdmissionState.Open;
            }

            internal void StartHandling()
            {
               State.Assert(_selfSendAdmissionState == SelfSendAdmissionState.Open,
                            $"Handling requires open admission for self-sent tessages after recovery and before shutdown. The current state is {_selfSendAdmissionState}.");
               _handlingHasStarted = true;
            }

            internal void StartSelfSendAdmission(SelfSendAdmission admission)
            {
               State.Assert(_selfSendAdmissionState != SelfSendAdmissionState.NotYetOpen,
                            () => "The endpoint sent a tommand to itself before it had started. It handles such a tommand in its own inbox, where the recovery scan must enqueue older unhandled tessages first: send it once the endpoint has started.");
               State.Assert(_selfSendAdmissionState != SelfSendAdmissionState.Closed,
                            () => "The endpoint sent a tommand to itself after its stop had ended. It handles such a tommand in its own inbox, which the endpoint's next process may already own: send it before stopping the endpoint.");
               _pendingSelfSendAdmissions.Add(admission);
            }

            internal void CloseSelfSendAdmission() => _selfSendAdmissionState = SelfSendAdmissionState.Closed;

            ///<summary>The units of work the closed admission waits for, each described by what it sent the endpoint.</summary>
            ///<remarks>The endpoint's stop closes the admission once it has joined every unit of work the endpoint runs itself: its<br/>
            /// inbox's, and those of the calls it admitted. So a sender whose transaction hasn't ended by then runs in a unit of work<br/>
            /// the application runs itself.</remarks>
            internal IReadOnlyList<string> GetPendingUnitsOfWork() =>
            [
               .._pendingSelfSendAdmissions.Select(it => $"one that sent it {it.TessageDescription}"),
               ..IsFailureStatusChanging ? ["an administrative retry of a tessage marked failed"] : Array.Empty<string>()
            ];

            ///<summary>Serializes failure status and queue updates so a retry cannot find a failed tessage still queued or executing.</summary>
            internal bool IsFailureStatusChanging { get; private set; }

            internal void StartFailureStatusChange()
            {
               State.Assert(!IsFailureStatusChanging);
               IsFailureStatusChanging = true;
            }

            ///<summary>Starts an administrative retry unless <paramref name="tessageId"/> is already queued or executing.</summary>
            internal bool TryStartRetry(TessageId tessageId)
            {
               State.Assert(_selfSendAdmissionState != SelfSendAdmissionState.NotYetOpen,
                            () => "A tessage marked failed was retried before the endpoint had started. Its inbox takes retries once its recovery scan has enqueued what its previous process left unhandled, which the scan would otherwise enqueue a second time: retry it once the endpoint has started.");
               State.Assert(_selfSendAdmissionState != SelfSendAdmissionState.Closed,
                            () => "A tessage marked failed was retried after the endpoint's stop had ended. Its next process may already own its inbox: retry it there.");
               if(Contains(tessageId)) return false;

               StartFailureStatusChange();
               return true;
            }

            bool Contains(TessageId tessageId) => _readyQueue.Contains(tessageId) || _executing.Keys.Any(it => it.TessageId == tessageId);

            internal void EndFailureStatusChange() => IsFailureStatusChanging = false;

            ///<summary>On sender commit, queues delayed work or releases the pending self-send for ordered dispatch.</summary>
            internal void OnSelfSendCommitted(SelfSendAdmission admission, HandlerExecutionTask? execution)
            {
               State.Assert(_pendingSelfSendAdmissions.Remove(admission));
               if(execution == null) return;
               if(_delayedWorkQueue.TryPostpone(execution))
                  _readyQueue.Withdraw(execution);
               else
               {
                  _globalStateTracker.EnqueuedForHandling(execution.TransportTessage, _endpointId, execution.Step);
                  _readyQueue.OnSenderCommitted(execution);
               }
            }

            ///<summary>Withdraws the pending self-send when the sender transaction does not commit.</summary>
            internal void OnSelfSendWithdrawn(SelfSendAdmission admission, HandlerExecutionTask? execution)
            {
               State.Assert(_pendingSelfSendAdmissions.Remove(admission));
               if(execution != null) _readyQueue.Withdraw(execution);
            }

            enum SelfSendAdmissionState
            {
               NotYetOpen,
               Open,
               Closed
            }

            internal void OnHandlingAttemptFailed(HandlerExecutionTask executing, Exception exception) => _globalStateTracker.HandlingAttemptFailed(executing.TransportTessage, _endpointId, exception);

            ///<returns>False if the tessage was held offline instead (<see cref="TryHoldOffline"/>).</returns>
            internal bool TryStartRetryDelay(HandlerExecutionTask executing)
            {
               if(TryHoldOffline(executing)) return false;

               ChangeExecutionState(executing, from: ExecutionState.Handling, to: ExecutionState.WaitingForRetry);
               GetCapacity(executing).OnHandlingAttemptEnded();
               return true;
            }

            ///<returns>False if the tessage was held offline instead (<see cref="TryHoldOffline"/>).</returns>
            internal bool TryMarkRetryDue(HandlerExecutionTask executing)
            {
               if(TryHoldOffline(executing)) return false;

               ChangeExecutionState(executing, from: ExecutionState.WaitingForRetry, to: ExecutionState.RetryDue);
               GetCapacity(executing).OnRetryDue();
               return true;
            }

            ///<summary>Starts the next handling attempt for a pending retry.</summary>
            ///<returns>False if the tessage was held offline instead (<see cref="TryHoldOffline"/>).</returns>
            internal bool TryStartNextHandlingAttempt(HandlerExecutionTask executing)
            {
               if(TryHoldOffline(executing)) return false;

               ChangeExecutionState(executing, from: ExecutionState.RetryDue, to: ExecutionState.Handling);
               GetCapacity(executing).OnRetryStarted();
               return true;
            }

            void ChangeExecutionState(HandlerExecutionTask executing, ExecutionState from, ExecutionState to)
            {
               State.Assert(_executing[executing] == from, $"Tessage {executing.TessageId} was to change from {from} to {to}, but its state was {_executing[executing]}.");
               _executing[executing] = to;
            }

            internal void Succeeded(HandlerExecutionTask queuedTessageInformation) => CompleteExecution(queuedTessageInformation, exception: null);

            internal void Failed(HandlerExecutionTask queuedTessageInformation, Exception exception) => CompleteExecution(queuedTessageInformation, exception);

            ///<summary>Ends the execution without reporting completion. Unhandled ordered tessages continue to block<br/>
            /// conflicting tessages until shutdown (<see cref="ReadyQueue.AssertBlockedOnStop"/>).</summary>
            internal void LeftUnhandledAtStop(HandlerExecutionTask executing)
            {
               EndExecution(executing);
               _readyQueue.AssertBlockedOnStop(executing);
            }

            internal void EndExecutionAfterFatalFailure(HandlerExecutionTask execution)
            {
               //Publishing the terminal administration tevent can fail after Failed has already released the execution.
               if(_executing.ContainsKey(execution)) StopExecuting(execution);
            }

            void Dispatching(HandlerExecutionTask dispatchable)
            {
               this.Log().Debug($"Dispatching {dispatchable.TransportTessage.TessageTypeEnum} tessage {dispatchable.TessageId} (executing: {ExecutingCount + 1}, waiting: {_readyQueue.Count})");
               _executing.Add(dispatchable, ExecutionState.Handling);
               GetCapacity(dispatchable).OnHandlingAttemptStarted();
               _readyQueue.StartExecution(dispatchable);
            }

            void CompleteExecution(HandlerExecutionTask doneExecuting, Exception? exception)
            {
               this.Log().Debug($"Done with {doneExecuting.TransportTessage.TessageTypeEnum} tessage {doneExecuting.TessageId}{(exception != null ? " (FAILED)" : "")} (executing: {ExecutingCount - 1}, waiting: {_readyQueue.Count})");
               StopExecuting(doneExecuting);
               _globalStateTracker.HandlingEnded(doneExecuting.TransportTessage, _endpointId, exception);
            }

            void StopExecuting(HandlerExecutionTask executing)
            {
               EndExecution(executing);
               _readyQueue.EndExecution(executing);
            }

            ///<summary>Removes the execution and releases its handling slot or pending retry, according to its state.</summary>
            void EndExecution(HandlerExecutionTask executing)
            {
               State.Assert(_executing.Remove(executing, out var executionState), $"Tessage {executing.TessageId} ended an execution it didn't have.");
               if(executionState == ExecutionState.Handling) GetCapacity(executing).OnHandlingAttemptEnded();
               else if(executionState == ExecutionState.RetryDue) GetCapacity(executing).RemovePendingRetry();
            }

            ///<summary>What an executing tessage does.</summary>
            enum ExecutionState
            {
               ///<summary>A handling attempt occupies a slot.</summary>
               Handling,

               ///<summary>The retry delay is running without occupying a handling slot.</summary>
               WaitingForRetry,

               ///<summary>A retry is due and has priority over the ready queue for the next available slot.</summary>
               RetryDue
            }
         }
      }
   }
}
