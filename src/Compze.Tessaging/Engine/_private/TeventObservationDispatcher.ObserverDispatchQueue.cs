using System.Transactions;
using Compze.Contracts;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Threading.Tasks;
using Compze.Tessaging.Engine.HandlerRegistration._private;
using Compze.Tessaging._internal.TessagesInFlight;
using Compze.Tessaging._private.CommitOrder;
using Compze.Tessaging._private.SystemBX.ThreadingBX;
using Compze.Tessaging.TessageTypes;
using Compze.Threading;
using Compze.Threading.ResourceAccess;

namespace Compze.Tessaging.Engine._private;

sealed partial class TeventObservationDispatcher
{
   ///<summary>One observer's FIFO dispatch queue: observations queued for the observer, dispatched to it one at a time, in order,<br/>
   /// by a pump that runs only while there is work. The per-observer granularity is the isolation promise: a slow or failing<br/>
   /// observer delays only its own queue.</summary>
   ///<remarks>An observation is what one call to the observer gets: one tevent, or one unit of work's tevents as a list<br/>
   /// (<see cref="TeventObserverRegistration"/>). Each tevent in it counts as one observation in flight for the<br/>
   /// <see cref="ITessagesInFlightTracker"/>, from the time its unit of work receives a queue position.<br/>
   /// The observations stand in the queue in the order their units of work committed (<see cref="CommitOrderedQueue{TItem}"/>).</remarks>
   sealed class ObserverDispatchQueue
   {
      ///<summary>The queue whose observer's call the current execution runs inside, if any: set for each call, and flowing into<br/>
      /// whatever the observer does in it.</summary>
      static readonly AsyncLocal<ObserverDispatchQueue?> CurrentObserverQueue = new();

      readonly TeventObserverRegistration _observer;
      readonly IScopeFactory _scopeFactory;
      readonly IBackgroundExceptionReporter _backgroundExceptionReporter;
      readonly ITessagesInFlightTracker _tessagesInFlightTracker;
      readonly ITaskRunner _taskRunner;
      readonly IAwaitableThreadShared<DispatchQueueState> _state = IAwaitableThreadShared.New(new DispatchQueueState());

      internal ObserverDispatchQueue(TeventObserverRegistration observer, IScopeFactory scopeFactory, IBackgroundExceptionReporter backgroundExceptionReporter, ITessagesInFlightTracker tessagesInFlightTracker, ITaskRunner taskRunner)
      {
         _observer = observer;
         _scopeFactory = scopeFactory;
         _backgroundExceptionReporter = backgroundExceptionReporter;
         _tessagesInFlightTracker = tessagesInFlightTracker;
         _taskRunner = taskRunner;
      }

      internal bool HasMatchingSubscription(Type wrapperTeventType) => _observer.IsMatchingWrapperType(wrapperTeventType);

      ///<summary>Whether a call of its observer is under way, or observations are queued for it, committed or not yet.</summary>
      internal bool IsBusy => _state.Read(it => it.Pumping || it.PendingObservations.Count > 0);

      ///<summary>Whether the current execution runs inside a call of its observer: what waits for that call would wait for itself.</summary>
      internal bool IsCurrentObserverQueue => CurrentObserverQueue.Value == this;

      ///<summary>Its observer, as a stop that overran its time names it.</summary>
      internal string ObserverDescription => $"the observer of {_observer.SubscribedTeventType.FullName}";

      ///<summary>Queues the observations <paramref name="committedTevents"/>, one unit of work's tevents, give this queue's observer: tevents<br/>
      /// that are committed already, such as those that arrived from another endpoint.</summary>
      internal void EnqueueCommittedObservations(IReadOnlyList<IPublisherTevent<ITevent>> committedTevents)
      {
         if(FindObservations(committedTevents) is not {} observations) return;
         //Report enqueueing before the current work completes so the tracker never briefly reports no tessages in flight.
         foreach(var observation in observations) ReportQueued(observation);
         var outcome = _state.Update(it =>
         {
            if(it.HasEnded) return EnqueueOutcome.DroppedAfterObserverEnd;
            it.PendingObservations.Enqueue(observations);
            return it.TryStartPump() ? EnqueueOutcome.QueuedWithPumpStartRequired : EnqueueOutcome.Queued;
         });

         switch(outcome)
         {
            case EnqueueOutcome.QueuedWithPumpStartRequired: StartPumpWithoutExecutionContextFlow(); break;
            case EnqueueOutcome.DroppedAfterObserverEnd:
               foreach(var observation in observations) ReportDispatched(observation);
               break;
         }
      }

      ///<summary>Enqueues pending observations for <paramref name="tevents"/>. <see cref="UnitOfWorkPosition.Commit"/><br/>
      /// permits dispatch and <see cref="UnitOfWorkPosition.Withdraw"/> removes the observations. Returns null when<br/>
      /// the observer has ended or no tevents match.</summary>
      internal UnitOfWorkPosition? EnqueuePendingObservations(IReadOnlyList<IPublisherTevent<ITevent>> tevents)
      {
         if(FindObservations(tevents) is not {} observations) return null;
         foreach(var observation in observations) ReportQueued(observation);
         var position = _state.Update(it => it.HasEnded ? null : it.PendingObservations.EnqueuePending(observations));
         if(position == null)
         {
            foreach(var observation in observations) ReportDispatched(observation);
            return null;
         }
         return new UnitOfWorkPosition(this, position);
      }

      ///<summary>The position of one unit of work's observations in an observer's queue: the handle the unit of work commits or<br/>
      /// withdraws them by.</summary>
      internal sealed class UnitOfWorkPosition
      {
         readonly ObserverDispatchQueue _queue;
         readonly CommitOrderedQueue<IReadOnlyList<IPublisherTevent<ITevent>>>.Position _position;

         internal UnitOfWorkPosition(ObserverDispatchQueue queue, CommitOrderedQueue<IReadOnlyList<IPublisherTevent<ITevent>>>.Position position)
         {
            _queue = queue;
            _position = position;
         }

         ///<summary>The unit of work committed: its observations are dispatched in their turn.</summary>
         internal void Commit() => _queue.Commit(_position);

         ///<summary>The unit of work didn't commit: its observations leave the queue, and those behind it are dispatched in their turn.</summary>
         internal void Withdraw() => _queue.Withdraw(_position);
      }

      void Commit(CommitOrderedQueue<IReadOnlyList<IPublisherTevent<ITevent>>>.Position position)
      {
         //A position the queue dropped as it ended was reported dispatched then.
         if(_state.Update(it => it.PendingObservations.Commit(position) && it.TryStartPump())) StartPumpWithoutExecutionContextFlow();
      }

      void Withdraw(CommitOrderedQueue<IReadOnlyList<IPublisherTevent<ITevent>>>.Position position)
      {
         var (withdrawn, startPump) = _state.Update(it => (it.PendingObservations.Withdraw(position), it.TryStartPump()));
         foreach(var observation in withdrawn) ReportDispatched(observation);
         if(startPump) StartPumpWithoutExecutionContextFlow();
      }

      ///<summary>The observations <paramref name="tevents"/> give this queue's observer, null if none.</summary>
      IReadOnlyList<IReadOnlyList<IPublisherTevent<ITevent>>>? FindObservations(IReadOnlyList<IPublisherTevent<ITevent>> tevents) =>
         _observer.GetObservations(tevents).ToList() is { Count: > 0 } observations ? observations : null;

      ///<summary>Ends this queue, for a dynamic observer that was ended, or a dispatcher disposed before it stopped: nothing is<br/>
      /// queued from now on, and what is queued and not yet taken is dropped, no longer counting as in flight. Returns how many<br/>
      /// observations it dropped. <see cref="OnFinalCallCompleted"/> registers a callback for the end of any active call.<br/>
      /// Ending an ended queue does nothing more.</summary>
      internal int End()
      {
         var dropped = _state.Update(IReadOnlyList<IReadOnlyList<IPublisherTevent<ITevent>>> (it) =>
         {
            if(it.HasEnded) return [];
            it.HasEnded = true;
            return it.PendingObservations.Clear();
         });
         foreach(var observation in dropped) ReportDispatched(observation);
         return dropped.Count;
      }

      ///<summary>Runs <paramref name="callback"/> once the queue, which has ended, has no call of its observer under way: here, when none<br/>
      /// is, or on the thread that runs the end of the call under way, as that call returns.</summary>
      internal void OnFinalCallCompleted(Action callback)
      {
         var runNow = _state.Update(it =>
         {
            State.Assert(it.HasEnded, () => $"Only an ended queue has a last call: {nameof(End)} it first.");
            if(!it.Pumping) return true;
            it.FinalCallCallbacks.Add(callback);
            return false;
         });
         if(runNow) callback();
      }

      ///<summary>True if the queue had work to wait for; on return the queue is empty and its pump stopped (until new work arrives).</summary>
      internal async Task<bool> AwaitDrainedAsync(WaitTimeout timeout, CancellationToken cancellationToken)
      {
         var hadWork = _state.Read(it => it.Pumping || it.PendingObservations.Count > 0);
         if(hadWork) await _state.AwaitAsync(it => it is { Pumping: false, PendingObservations.Count: 0 }, cancellationToken, timeout).caf();
         return hadWork;
      }

      ///<summary>The pump must not inherit the enqueuing caller's execution context: observation is isolated from the caller in<br/>
      /// both directions, and a local publish enqueues from within the just-committed transaction's completion callback, whose<br/>
      /// ambient transaction would otherwise flow into the pump and enlist every observer's database work. Suppressing<br/>
      /// <see cref="ExecutionContext"/> flow starts the pump context-free; the pump asserts the resulting guarantee.</summary>
      void StartPumpWithoutExecutionContextFlow()
      {
         if(ExecutionContext.IsFlowSuppressed())
         {
            _taskRunner.Run(PumpTaskName, PumpUntilEmptyAsync);
            return;
         }

         using(ExecutionContext.SuppressFlow())
            _taskRunner.Run(PumpTaskName, PumpUntilEmptyAsync);
      }

      const string PumpTaskName = "Tevent observation dispatch";

      ///<summary>Dispatches the queue's observations to the observer one at a time, in order, until the queue is empty. A failure of<br/>
      /// the pump's own, outside the observer's call, which the task runner reports as a fatal failure, first ends the queue<br/>
      /// (<see cref="EndOnPumpFailure"/>): no pump will run it again, so no drain may wait for it.</summary>
      async Task PumpUntilEmptyAsync()
      {
         try
         {
            await DispatchUntilEmptyAsync().caf();
         }
         catch(Exception failure)
         {
            var observationsDropped = EndOnPumpFailure();
            throw new InvalidOperationException($"The pump of the queue of the observer of {_observer.SubscribedTeventType.FullName} failed outside the observer's call, so the queue has ended, and dropped the {observationsDropped} observations still queued for it.", failure);
         }
      }

      ///<summary>Ends the queue as <see cref="End"/> does, when its pump has failed, and marks it no longer pumping, since its pump<br/>
      /// runs no more: a drain then doesn't wait for it. Returns how many observations it dropped. What waits for its last call<br/>
      /// (<see cref="OnFinalCallCompleted"/>) runs now.</summary>
      int EndOnPumpFailure()
      {
         var (dropped, completionCallbacks) = _state.Update((IReadOnlyList<IReadOnlyList<IPublisherTevent<ITevent>>> Dropped, IReadOnlyList<Action> CompletionCallbacks) (it) =>
         {
            it.HasEnded = true;
            it.Pumping = false;
            return (it.PendingObservations.Clear(), it.DrainFinalCallCallbacks());
         });
         foreach(var observation in dropped) ReportDispatched(observation);
         foreach(var callback in completionCallbacks) callback();
         return dropped.Count;
      }

      ///<summary>Dispatches the queue's observations to the observer one at a time, in order: each is awaited before the next is<br/>
      /// taken, so the queue blocks no thread while an async observer awaits, and stays FIFO.</summary>
      async Task DispatchUntilEmptyAsync()
      {
         State.Assert(Transaction.Current == null,
                      () => $"The observation dispatch pump runs context-free — it is started with {nameof(ExecutionContext)} flow suppressed — yet an ambient transaction is present. An observer must never enlist in any caller's transaction.");
         while(true)
         {
            var (nextObservation, completionCallbacks) = _state.Update((IReadOnlyList<IPublisherTevent<ITevent>>? Next, IReadOnlyList<Action> CompletionCallbacks) (it) =>
            {
               if(it.PendingObservations.TryDequeue(out var next)) return (next, []);
               it.Pumping = false;
               return (null, it.DrainFinalCallCallbacks());
            });
            if(nextObservation == null)
            {
               foreach(var callback in completionCallbacks) callback();
               return;
            }

            await DispatchToObserverAsync(nextObservation).caf();
            ReportDispatched(nextObservation);
         }
      }

      async Task DispatchToObserverAsync(IReadOnlyList<IPublisherTevent<ITevent>> observation)
      {
         //Set within this async method, so it flows into the observer's call and is gone again for the pump once the call returns.
         CurrentObserverQueue.Value = this;
         try
         {
            //A fresh scope per invocation: an observer's resolutions belong to no caller's session, and on the context-free pump
            //there is no transaction for them to join.
            await _scopeFactory.ExecuteInIsolatedScopeAsync(scope => _observer.ObserveAsync(observation, scope)).caf();
         }
#pragma warning disable CA1031 //A throwing observer is reported, never retried - and must never stop its queue from dispatching the remaining observations.
         catch(Exception exception)
#pragma warning restore CA1031
         {
            _backgroundExceptionReporter.ReportException(exception);
         }
      }

      void ReportQueued(IReadOnlyList<IPublisherTevent<ITevent>> observation)
      {
         foreach(var tevent in observation) _tessagesInFlightTracker.TeventObservationQueued(tevent.GetType());
      }

      void ReportDispatched(IReadOnlyList<IPublisherTevent<ITevent>> observation)
      {
         foreach(var tevent in observation) _tessagesInFlightTracker.TeventObservationDispatched(tevent.GetType());
      }

      enum EnqueueOutcome
      {
         Queued,
         QueuedWithPumpStartRequired,
         DroppedAfterObserverEnd
      }

      class DispatchQueueState
      {
         internal readonly CommitOrderedQueue<IReadOnlyList<IPublisherTevent<ITevent>>> PendingObservations = new();
         internal bool Pumping;

         ///<summary>Whether the pump must start: it isn't pumping, and the first observation in the queue can be dispatched. Marks<br/>
         /// it pumping if so.</summary>
         internal bool TryStartPump()
         {
            if(Pumping || !PendingObservations.CanDequeue) return false;
            Pumping = true;
            return true;
         }
         internal bool HasEnded;
         ///<summary>What <see cref="ObserverDispatchQueue.OnFinalCallCompleted"/> was given while a call was under way: the pump runs it once it stops.</summary>
         internal readonly List<Action> FinalCallCallbacks = [];

         internal IReadOnlyList<Action> DrainFinalCallCallbacks()
         {
            IReadOnlyList<Action> callbacks = [..FinalCallCallbacks];
            FinalCallCallbacks.Clear();
            return callbacks;
         }
      }
   }
}
