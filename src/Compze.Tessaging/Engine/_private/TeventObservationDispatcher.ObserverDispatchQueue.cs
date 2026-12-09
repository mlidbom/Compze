using System.Transactions;
using Compze.Contracts;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Threading.Tasks;
using Compze.Tessaging.Engine.HandlerRegistration._private;
using Compze.Tessaging._internal.TessagesInFlight;
using Compze.Tessaging._private.SystemCE.ThreadingCE;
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
   /// <see cref="ITessagesInFlightTracker"/>.</remarks>
   sealed class ObserverDispatchQueue
   {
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

      internal bool Observes(Type wrapperTeventType) => _observer.Observes(wrapperTeventType);

      ///<summary>Whether a call of its observer is under way, or observations are queued for it.</summary>
      internal bool IsBusy => _state.Read(it => it.Pumping || it.PendingObservations.Count > 0);

      ///<summary>Its observer, as a stop that overran its time names it.</summary>
      internal string ObserverDescription => $"the observer of {_observer.SubscribedTeventType.FullName}";

      ///<summary>Queues the observations <paramref name="committedTevents"/>, one unit of work's tevents, give this queue's observer.</summary>
      internal void EnqueueObservationsOf(IReadOnlyList<IPublisherTevent<ITevent>> committedTevents)
      {
         foreach(var observation in _observer.ObservationsOf(committedTevents)) Enqueue(observation);
      }

      void Enqueue(IReadOnlyList<IPublisherTevent<ITevent>> observation)
      {
         //Queued is reported before the enqueuing work item completes, so the tracker can never see a momentary at-rest between
         //a tessage finishing and its observation work becoming visible.
         ReportQueued(observation);
         var outcome = _state.Update(it =>
         {
            if(it.HasEnded) return EnqueueOutcome.DroppedSinceTheObserverHasEnded;
            it.PendingObservations.Enqueue(observation);
            if(it.Pumping) return EnqueueOutcome.Queued;
            it.Pumping = true;
            return EnqueueOutcome.QueuedAndThePumpMustStart;
         });

         switch(outcome)
         {
            case EnqueueOutcome.QueuedAndThePumpMustStart: StartPumpWithNoFlowingExecutionContext(); break;
            case EnqueueOutcome.DroppedSinceTheObserverHasEnded: ReportDispatched(observation); break;
         }
      }

      ///<summary>Ends this queue, for a dynamic observer that was disposed, or a dispatcher disposed before it stopped: nothing is<br/>
      /// queued from now on, and what is queued and not yet taken is dropped, no longer counting as in flight. Returns how many<br/>
      /// observations it dropped. A call already taken from the queue isn't waited for: <paramref name="whenNoCallIsRunning"/> runs<br/>
      /// once it has returned, on the pump's thread, or here when no call is running. Ending an ended queue does nothing more.</summary>
      internal int End(Action whenNoCallIsRunning)
      {
         var (dropped, toRunNow) = _state.Update((IReadOnlyList<IReadOnlyList<IPublisherTevent<ITevent>>> Dropped, Action? ToRunNow) (it) =>
         {
            if(it.HasEnded) return ([], null);
            it.HasEnded = true;
            IReadOnlyList<IReadOnlyList<IPublisherTevent<ITevent>>> pending = [..it.PendingObservations];
            it.PendingObservations.Clear();
            if(!it.Pumping) return (pending, whenNoCallIsRunning);
            it.WhenThePumpStopsAfterEnding = whenNoCallIsRunning;
            return (pending, null);
         });
         foreach(var observation in dropped) ReportDispatched(observation);
         toRunNow?.Invoke();
         return dropped.Count;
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
      /// runs no more: a drain then doesn't wait for it. Returns how many observations it dropped. What <see cref="End"/> was told to<br/>
      /// run once no call is running, it runs now.</summary>
      int EndOnAFailureOfItsPump()
      {
         var (dropped, whenThePumpStopsAfterEnding) = _state.Update((IReadOnlyList<IReadOnlyList<IPublisherTevent<ITevent>>> Dropped, Action? WhenThePumpStops) (it) =>
         {
            it.HasEnded = true;
            it.Pumping = false;
            IReadOnlyList<IReadOnlyList<IPublisherTevent<ITevent>>> pending = [..it.PendingObservations];
            it.PendingObservations.Clear();
            return (pending, it.WhenThePumpStopsAfterEnding);
         });
         foreach(var observation in dropped) ReportDispatched(observation);
         whenThePumpStopsAfterEnding?.Invoke();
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
            var (nextObservation, whenThePumpStopsAfterEnding) = _state.Update((IReadOnlyList<IPublisherTevent<ITevent>>? Next, Action? WhenThePumpStops) (it) =>
            {
               if(it.PendingObservations.Count > 0) return (it.PendingObservations.Dequeue(), null);
               it.Pumping = false;
               return (null, it.WhenThePumpStopsAfterEnding);
            });
            if(nextObservation == null)
            {
               whenThePumpStopsAfterEnding?.Invoke();
               return;
            }

            await DispatchToTheObserverAsync(nextObservation).caf();
            ReportDispatched(nextObservation);
         }
      }

      async Task DispatchToTheObserverAsync(IReadOnlyList<IPublisherTevent<ITevent>> observation)
      {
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
         internal readonly Queue<IReadOnlyList<IPublisherTevent<ITevent>>> PendingObservations = new();
         internal bool Pumping;
         internal bool HasEnded;
         ///<summary>What <see cref="End"/> was given, when it ended the queue with a call running: the pump runs it once it stops.</summary>
         internal Action? WhenThePumpStopsAfterEnding;
      }
   }
}
