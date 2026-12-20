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
   /// <see cref="ITessagesInFlightTracker"/>, from when its unit of work takes its place in the queue.<br/>
   /// The observations stand in the queue in the order their units of work committed (<see cref="CommitOrderedQueue{TItem}"/>).</remarks>
   sealed class ObserverDispatchQueue
   {
      ///<summary>The queue whose observer's call the current execution runs inside, if any: set for each call, and flowing into<br/>
      /// whatever the observer does in it.</summary>
      static readonly AsyncLocal<ObserverDispatchQueue?> QueueOfTheObserverCallTheCurrentExecutionIsIn = new();

      readonly TeventObserverRegistration _observer;
      readonly IScopeFactory _scopeFactory;
      readonly IBackgroundExceptionReporter _backgroundExceptionReporter;
      readonly ITessagesInFlightTracker _tessagesInFlightTracker;
      readonly ITaskRunner _taskRunner;
      readonly IAwaitableThreadShared<NonThreadSafeState> _state = IAwaitableThreadShared.New(new NonThreadSafeState());

      internal ObserverDispatchQueue(TeventObserverRegistration observer, IScopeFactory scopeFactory, IBackgroundExceptionReporter backgroundExceptionReporter, ITessagesInFlightTracker tessagesInFlightTracker, ITaskRunner taskRunner)
      {
         _observer = observer;
         _scopeFactory = scopeFactory;
         _backgroundExceptionReporter = backgroundExceptionReporter;
         _tessagesInFlightTracker = tessagesInFlightTracker;
         _taskRunner = taskRunner;
      }

      internal bool Observes(Type wrapperTeventType) => _observer.IsMatchingWrapperType(wrapperTeventType);

      ///<summary>Whether a call of its observer is under way, or observations are queued for it, committed or not yet.</summary>
      internal bool IsBusy => _state.Read(it => it.Pumping || it.PendingObservations.Count > 0);

      ///<summary>Whether the current execution runs inside a call of its observer: what waits for that call would wait for itself.</summary>
      internal bool IsTheCurrentExecutionInsideACallOfItsObserver => QueueOfTheObserverCallTheCurrentExecutionIsIn.Value == this;

      ///<summary>Its observer, as a stop that overran its time names it.</summary>
      internal string ObserverDescription => $"the observer of {_observer.SubscribedTeventType.FullName}";

      ///<summary>Queues the observations <paramref name="committedTevents"/>, one unit of work's tevents, give this queue's observer: tevents<br/>
      /// that are committed already, such as those that arrived from another endpoint.</summary>
      internal void EnqueueObservationsOf(IReadOnlyList<IPublisherTevent<ITevent>> committedTevents)
      {
         if(ObservationsOf(committedTevents) is not {} observations) return;
         //Queued is reported before the enqueuing work item completes, so the tracker can never see a momentary at-rest between
         //a tessage finishing and its observation work becoming visible.
         foreach(var observation in observations) ReportQueued(observation);
         var outcome = _state.Update(it =>
         {
            if(it.HasEnded) return EnqueueOutcome.DroppedSinceTheObserverHasEnded;
            it.PendingObservations.Enqueue(observations);
            return it.StartsPumping() ? EnqueueOutcome.QueuedAndThePumpMustStart : EnqueueOutcome.Queued;
         });

         switch(outcome)
         {
            case EnqueueOutcome.QueuedAndThePumpMustStart: StartPumpWithNoFlowingExecutionContext(); break;
            case EnqueueOutcome.DroppedSinceTheObserverHasEnded:
               foreach(var observation in observations) ReportDispatched(observation);
               break;
         }
      }

      ///<summary>Takes a place at the end of the queue for the observations <paramref name="tevents"/> give this queue's observer, the<br/>
      /// tevents of a unit of work whose commit is under way. They are dispatched once it has committed<br/>
      /// (<see cref="PlaceOfAUnitOfWork.Committed"/>), and leave the queue if it doesn't (<see cref="PlaceOfAUnitOfWork.Withdrawn"/>).<br/>
      /// Null if the observer observes none of them, or has ended.</summary>
      internal PlaceOfAUnitOfWork? TakeAPlaceForTheObservationsOf(IReadOnlyList<IPublisherTevent<ITevent>> tevents)
      {
         if(ObservationsOf(tevents) is not {} observations) return null;
         foreach(var observation in observations) ReportQueued(observation);
         var place = _state.Update(it => it.HasEnded ? null : it.PendingObservations.EnqueuePending(observations));
         if(place == null)
         {
            foreach(var observation in observations) ReportDispatched(observation);
            return null;
         }
         return new PlaceOfAUnitOfWork(this, place);
      }

      ///<summary>The place of one unit of work's observations in an observer's queue: the handle the unit of work commits or<br/>
      /// withdraws them by.</summary>
      internal sealed class PlaceOfAUnitOfWork
      {
         readonly ObserverDispatchQueue _queue;
         readonly CommitOrderedQueue<IReadOnlyList<IPublisherTevent<ITevent>>>.Position _place;

         internal PlaceOfAUnitOfWork(ObserverDispatchQueue queue, CommitOrderedQueue<IReadOnlyList<IPublisherTevent<ITevent>>>.Position place)
         {
            _queue = queue;
            _place = place;
         }

         ///<summary>The unit of work committed: its observations are dispatched in their turn.</summary>
         internal void Committed() => _queue.Committed(_place);

         ///<summary>The unit of work didn't commit: its observations leave the queue, and those behind it are dispatched in their turn.</summary>
         internal void Withdrawn() => _queue.Withdrawn(_place);
      }

      void Committed(CommitOrderedQueue<IReadOnlyList<IPublisherTevent<ITevent>>>.Position place)
      {
         //A place the queue dropped as it ended was reported dispatched then.
         if(_state.Update(it => it.PendingObservations.Commit(place) && it.StartsPumping())) StartPumpWithNoFlowingExecutionContext();
      }

      void Withdrawn(CommitOrderedQueue<IReadOnlyList<IPublisherTevent<ITevent>>>.Position place)
      {
         var (withdrawn, thePumpMustStart) = _state.Update(it => (it.PendingObservations.Withdraw(place), it.StartsPumping()));
         foreach(var observation in withdrawn) ReportDispatched(observation);
         if(thePumpMustStart) StartPumpWithNoFlowingExecutionContext();
      }

      ///<summary>The observations <paramref name="tevents"/> give this queue's observer, null if none.</summary>
      IReadOnlyList<IReadOnlyList<IPublisherTevent<ITevent>>>? ObservationsOf(IReadOnlyList<IPublisherTevent<ITevent>> tevents) =>
         _observer.GetObservations(tevents).ToList() is { Count: > 0 } observations ? observations : null;

      ///<summary>Ends this queue, for a dynamic observer that was ended, or a dispatcher disposed before it stopped: nothing is<br/>
      /// queued from now on, and what is queued and not yet taken is dropped, no longer counting as in flight. Returns how many<br/>
      /// observations it dropped. A call already taken from the queue isn't waited for: <see cref="AfterItsLastCall"/> is told<br/>
      /// when it has returned. Ending an ended queue does nothing more.</summary>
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

      ///<summary>Runs <paramref name="then"/> once the queue, which has ended, has no call of its observer under way: here, when none<br/>
      /// is, or on the thread that runs the end of the call under way, as that call returns.</summary>
      internal void AfterItsLastCall(Action then)
      {
         var runNow = _state.Update(it =>
         {
            State.Assert(it.HasEnded, () => $"Only an ended queue has a last call: {nameof(End)} it first.");
            if(!it.Pumping) return true;
            it.AfterTheLastCall.Add(then);
            return false;
         });
         if(runNow) then();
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
      void StartPumpWithNoFlowingExecutionContext()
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
      /// (<see cref="EndOnAFailureOfItsPump"/>): no pump will run it again, so no drain may wait for it.</summary>
      async Task PumpUntilEmptyAsync()
      {
         try
         {
            await DispatchUntilEmptyAsync().caf();
         }
         catch(Exception failure)
         {
            var observationsDropped = EndOnAFailureOfItsPump();
            throw new InvalidOperationException($"The pump of the queue of the observer of {_observer.SubscribedTeventType.FullName} failed outside the observer's call, so the queue has ended, and dropped the {observationsDropped} observations still queued for it.", failure);
         }
      }

      ///<summary>Ends the queue as <see cref="End"/> does, when its pump has failed, and marks it no longer pumping, since its pump<br/>
      /// runs no more: a drain then doesn't wait for it. Returns how many observations it dropped. What waits for its last call<br/>
      /// (<see cref="AfterItsLastCall"/>) runs now.</summary>
      int EndOnAFailureOfItsPump()
      {
         var (dropped, afterTheLastCall) = _state.Update((IReadOnlyList<IReadOnlyList<IPublisherTevent<ITevent>>> Dropped, IReadOnlyList<Action> AfterTheLastCall) (it) =>
         {
            it.HasEnded = true;
            it.Pumping = false;
            return (it.PendingObservations.Clear(), it.TakeWhatWaitsForTheLastCall());
         });
         foreach(var observation in dropped) ReportDispatched(observation);
         foreach(var then in afterTheLastCall) then();
         return dropped.Count;
      }

      ///<summary>Dispatches the queue's observations to the observer one at a time, in order: each is awaited before the next is<br/>
      /// taken, so the queue holds no thread while an async observer awaits, and stays FIFO.</summary>
      async Task DispatchUntilEmptyAsync()
      {
         State.Assert(Transaction.Current == null,
                      () => $"The observation dispatch pump runs context-free — it is started with {nameof(ExecutionContext)} flow suppressed — yet an ambient transaction is present. An observer must never enlist in any caller's transaction.");
         while(true)
         {
            var (nextObservation, afterTheLastCall) = _state.Update((IReadOnlyList<IPublisherTevent<ITevent>>? Next, IReadOnlyList<Action> AfterTheLastCall) (it) =>
            {
               if(it.PendingObservations.TryDequeue(out var next)) return (next, []);
               it.Pumping = false;
               return (null, it.TakeWhatWaitsForTheLastCall());
            });
            if(nextObservation == null)
            {
               foreach(var then in afterTheLastCall) then();
               return;
            }

            await DispatchToTheObserverAsync(nextObservation).caf();
            ReportDispatched(nextObservation);
         }
      }

      async Task DispatchToTheObserverAsync(IReadOnlyList<IPublisherTevent<ITevent>> observation)
      {
         //Set within this async method, so it flows into the observer's call and is gone again for the pump once the call returns.
         QueueOfTheObserverCallTheCurrentExecutionIsIn.Value = this;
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
         QueuedAndThePumpMustStart,
         DroppedSinceTheObserverHasEnded
      }

      class NonThreadSafeState
      {
         internal readonly CommitOrderedQueue<IReadOnlyList<IPublisherTevent<ITevent>>> PendingObservations = new();
         internal bool Pumping;

         ///<summary>Whether the pump must start: it isn't pumping, and the first observation in the queue can be dispatched. Marks<br/>
         /// it pumping if so.</summary>
         internal bool StartsPumping()
         {
            if(Pumping || !PendingObservations.CanDequeue) return false;
            Pumping = true;
            return true;
         }
         internal bool HasEnded;
         ///<summary>What <see cref="AfterItsLastCall"/> was given while a call was under way: the pump runs it once it stops.</summary>
         internal readonly List<Action> AfterTheLastCall = [];

         internal IReadOnlyList<Action> TakeWhatWaitsForTheLastCall()
         {
            IReadOnlyList<Action> waiting = [..AfterTheLastCall];
            AfterTheLastCall.Clear();
            return waiting;
         }
      }
   }
}
