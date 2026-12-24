using Compze.Tessaging.TessageBus._private;
using Compze.Internals.Contracts;
using Compze.DependencyInjection.Abstractions;
using Compze.Tessaging.Engine.HandlerRegistration;
using Compze.Tessaging.Engine.HandlerRegistration._private;
using Compze.Tessaging._internal.TessagesInFlight;
using Compze.Tessaging._private.SystemBX.ThreadingBX;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.TessageTypes;
using Compze.Threading;
using Compze.Threading.ResourceAccess;
using Compze.Threading.Tasks;
using Compze.UnitOfWork;

namespace Compze.Tessaging.Engine._private;

///<summary>Dispatches committed tevents in commit order through a separate FIFO queue per observer.<br/>
/// <see cref="EnqueueOnCommit"/> collects local publications. The unit of work receives a queue position during<br/>
/// preparation and dispatch starts after commit. <see cref="QueueForObservers"/> enqueues remote tevents that<br/>
/// have already committed. A slow or failing observer delays only its own queue.</summary>
///<remarks>The pump suppresses <see cref="ExecutionContext"/> flow. Each observer runs in a fresh scope without<br/>
/// an ambient transaction. The pump reports observer exceptions to <see cref="IBackgroundExceptionReporter"/><br/>
/// and continues without retrying. Queued observations count as tessages in flight.<br/>
/// <see cref="LocalTessagingEngine"/> closes admission and drains observers before container disposal.</remarks>
///<remarks>Two kinds of observer have queues here: composed observers, declared at composition, from the<br/>
/// <see cref="TessageHandlerMap"/>, whose list never changes, and dynamic observers, created through <see cref="ObserveTevents"/>,<br/>
/// whose list changes as they are created and disposed. The dynamic list is replaced whole under <see cref="_dynamicObserversMonitor"/>, and read without it, so<br/>
/// queueing a tevent never waits for an observer being created or disposed. A disposed observer's queue leaves the list once no<br/>
/// call of the observer is running, so that a drain waits for a call that was running when it was disposed.</remarks>
sealed partial class TeventObservationDispatcher : IDisposable
{
   ///<summary>Default timeout for draining one observer queue.</summary>
   internal static readonly WaitTimeout DefaultObserverQueueDrainTimeout = WaitTimeout.Seconds(30);

   readonly IReadOnlyList<ObserverDispatchQueue> _composedObserverQueues;
   readonly Action<TeventObserverRegistration> _assertDynamicObserverSubscriptionCovered;
   readonly IScopeFactory _scopeFactory;
   readonly IBackgroundExceptionReporter _backgroundExceptionReporter;
   readonly ITessagesInFlightTracker _tessagesInFlightTracker;
   readonly ITaskRunner _taskRunner;
   readonly IMonitor _dynamicObserversMonitor = IMonitor.New();
   volatile IReadOnlyList<ObserverDispatchQueue> _dynamicObserverQueues = [];
   readonly IAwaitableThreadShared<UncommittedUnitsOfWork> _uncommittedUnitsOfWork = IAwaitableThreadShared.New(new UncommittedUnitsOfWork());
   volatile bool _hasStopped;
   ///<summary>Identifies the stopped engine or endpoint in rejection messages.</summary>
   string? _stopTarget;
   ///<summary>Whether <see cref="Dispose"/> found the dispatch not stopped, and so ended its queues: nothing can be queued since.</summary>
   volatile bool _wasDisposedBeforeStop;

   ///<summary>Uses <paramref name="assertDynamicObserverSubscriptionCovered"/> to check each new dynamic<br/>
   /// subscription against the endpoint's advertised subscriptions.</summary>
   internal TeventObservationDispatcher(TessageHandlerMap handlerMap, IScopeFactory scopeFactory, IBackgroundExceptionReporter backgroundExceptionReporter, ITessagesInFlightTracker tessagesInFlightTracker, ITaskRunner taskRunner, Action<TeventObserverRegistration> assertDynamicObserverSubscriptionCovered)
   {
      _scopeFactory = scopeFactory;
      _backgroundExceptionReporter = backgroundExceptionReporter;
      _tessagesInFlightTracker = tessagesInFlightTracker;
      _taskRunner = taskRunner;
      _composedObserverQueues = [..handlerMap.TeventObserverRegistrations.Select(CreateObserverQueue)];
      _assertDynamicObserverSubscriptionCovered = assertDynamicObserverSubscriptionCovered;
   }


   ///<summary>Collects <paramref name="wrappedTevent"/> for dispatch if <paramref name="unitOfWork"/> commits.<br/>
   /// All scopes sharing a transaction share a batch, keyed by <see cref="UnitOfWorkId"/>. A per-unit-of-work<br/>
   /// observer receives matching tevents in publication order. Rollback withdraws all pending queue positions.</summary>
   public void EnqueueOnCommit(IUnitOfWorkResolver unitOfWork, IPublisherTevent<ITevent> wrappedTevent)
   {
      var newObservationBatch = _uncommittedUnitsOfWork.Update(UnitOfWorkBatch? (uncommittedUnitsOfWork) =>
      {
         if(uncommittedUnitsOfWork.FindBatch(unitOfWork.Id) is {} observations)
         {
            observations.Add(wrappedTevent);
            return null;
         }

         uncommittedUnitsOfWork.Add(observations = new UnitOfWorkBatch(this, unitOfWork.Id, wrappedTevent));
         return observations;
      });

      newObservationBatch?.EnlistInUnitOfWork();
   }

   ///<summary>Queues <paramref name="wrappedTevent"/> — a committed fact that arrived alone, with no unit of work known to this<br/>
   /// process — for every observer whose subscription matches it. Returns immediately: dispatch is off-thread, per-observer FIFO.</summary>
   public void QueueForObservers(IPublisherTevent<ITevent> wrappedTevent) => QueueCommittedTevents([wrappedTevent]);

   ///<summary>Enqueues matching tevents for each observer in publication order. Observers registered per unit<br/>
   /// of work receive all matching tevents in one call.</summary>
   void QueueCommittedTevents(IReadOnlyList<IPublisherTevent<ITevent>> committedTevents)
   {
      AssertDispatchAllowed(committedTevents[0]);
      foreach(var queue in GetAllQueues()) queue.EnqueueCommittedObservations(committedTevents);
   }

   ///<summary>Asserts that a tevent can still be dispatched to the observers, <paramref name="committedTevent"/> naming what was<br/>
   /// committed or arrived: the dispatch has neither stopped nor been disposed unstopped.</summary>
   void AssertDispatchAllowed(IPublisherTevent<ITevent> committedTevent)
   {
      State.Assert(!_wasDisposedBeforeStop, $"{PrematureDisposalMessage}, so no observer will observe the {committedTevent.Tevent.GetType().FullName} committed afterwards. {StopBeforeDisposalGuidance}");
      Invariant.Assert(!_hasStopped, $"{_stopTarget} has stopped, yet {committedTevent.Tevent.GetType().FullName} was queued for its observers: nothing can be queued once the engine's stop has drained the observers, since its admission of units of work rejects every unit of work that would publish, and it waits for those it admitted before. Something committed or arrived past both.");
   }

   ///<summary>Checks subscriptions against <paramref name="wrapperTeventType"/> before deserializing an incoming tevent.</summary>
   public bool HasMatchingObservers(Type wrapperTeventType) =>
      _composedObserverQueues.Any(it => it.HasMatchingSubscription(wrapperTeventType)) || _dynamicObserverQueues.Any(it => it.HasMatchingSubscription(wrapperTeventType));

   ///<summary>Creates dynamic observers and enqueues matching observations for pending commits in queue order.<br/>
   /// Each observer therefore receives tevents from all units of work that commit after registration returns.<br/>
   /// Rollback withdraws pending positions from the new queues too.</summary>
   public IDynamicTeventObservation ObserveTevents(Action<ITeventObservationRegistrar> observe)
   {
      State.Assert(!_hasStopped, $"{_stopTarget} has stopped, so it publishes no more tevents: an observer created now would observe nothing. Create observers before stopping it.");
      List<TeventObserverRegistration> observers = [];
      HandlerRegistrar.RunCallback<TeventObservationRegistrar>(new(observers.Add), observe);
      observers.ForEach(_assertDynamicObserverSubscriptionCovered);

      IReadOnlyList<ObserverDispatchQueue> queues = [..observers.Select(CreateObserverQueue)];
      _uncommittedUnitsOfWork.Update(uncommittedUnitsOfWork =>
      {
         foreach(var unitOfWork in uncommittedUnitsOfWork.PendingCommits) unitOfWork.EnqueuePendingObservations(queues);
         _dynamicObserversMonitor.Locked(() => _dynamicObserverQueues = [.._dynamicObserverQueues, ..queues]);
      });
      return new DynamicObservation(this, queues);
   }

   ///<summary>Ends the dynamic observers of <paramref name="queues"/>: no tevent is queued for them any more, and what was queued and<br/>
   /// not yet taken is dropped. Doesn't wait for a call already running: a queue with one stays in <see cref="_dynamicObserverQueues"/>,<br/>
   /// dropping what is queued on it, until that call has returned, so that <see cref="DrainAsync"/> waits for it.</summary>
   void EndDynamicObservation(IReadOnlyList<ObserverDispatchQueue> queues)
   {
      foreach(var queue in queues)
      {
         queue.End();
         queue.OnFinalCallCompleted(() => _dynamicObserversMonitor.Locked(() => _dynamicObserverQueues = [.._dynamicObserverQueues.Where(it => it != queue)]));
      }
   }

   ObserverDispatchQueue CreateObserverQueue(TeventObserverRegistration observer) =>
      new(observer, _scopeFactory, _backgroundExceptionReporter, _tessagesInFlightTracker, _taskRunner);

   ///<summary>Drains all queues without blocking a thread. An observer can publish more tevents, so a drain<br/>
   /// repeats until a full pass finds no work. Each queue has its own <paramref name="queueDrainTimeout"/>,<br/>
   /// defaulting to <see cref="DefaultObserverQueueDrainTimeout"/>. Cancellation ends only the wait.</summary>
   public async Task DrainAsync(WaitTimeout? queueDrainTimeout = null, CancellationToken cancellationToken = default)
   {
      bool anyQueueHadWork;
      do
      {
         anyQueueHadWork = false;
         foreach(var queue in GetAllQueues())
            anyQueueHadWork |= await queue.AwaitDrainedAsync(queueDrainTimeout ?? DefaultObserverQueueDrainTimeout, cancellationToken).caf();
      } while(anyQueueHadWork);
   }

   IEnumerable<ObserverDispatchQueue> GetAllQueues() => [.._composedObserverQueues, .._dynamicObserverQueues];

   ///<summary>Names the observers still observing, or with observations queued, for a stop that overran its time; empty when none is.</summary>
   internal string DescribeBusyObservers() =>
      GetAllQueues().Where(it => it.IsBusy).Select(it => it.ObserverDescription).ToList() is { Count: > 0 } busy
         ? $" The observers still observing: {string.Join("; ", busy)}."
         : "";

   ///<summary>After admission closes, waits for pending queue positions to be committed or withdrawn, then<br/>
   /// drains all queues and rejects further registrations. Excludes <paramref name="stopCallerUnitOfWork"/><br/>
   /// because that unit of work can finish only after the stop returns.</summary>
   public async Task StopAsync(string stopTarget, UnitOfWorkId? stopCallerUnitOfWork)
   {
      await _uncommittedUnitsOfWork.AwaitAsync(it => it.UnitsOfWork.All(unitOfWork => unitOfWork == stopCallerUnitOfWork)).caf();
      await DrainAsync(WaitTimeout.Infinite).caf();
      _stopTarget = stopTarget;
      _hasStopped = true;
   }

   ///<summary>Disposed by its container once its engine has stopped (<see cref="LocalTessagingEngine"/>), it has nothing left to do.<br/>
   /// It is disposed unstopped only when the container is disposed before its engine has stopped, or when that stop failed, such as on<br/>
   /// an observer that hangs. The container rejects new scopes from the moment its disposal begins, so it then can't run the observers:<br/>
   /// it drops what is queued for them, and throws an <see cref="InvalidOperationException"/> that says how many observations it<br/>
   /// dropped, if any. A unit of work that commits afterwards fails after its commit, as nothing it published can be observed.</summary>
   public void Dispose()
   {
      //bug: an observation the pump takes after the underlying service provider's disposal has begun, and before that disposal
      //   reaches this dispatcher, fails on the scope the provider rejects: it is reported to the background-exception reporter
      //   as an ObjectDisposedException, one for each observation, rather than counted among those dropped here, so the disposal
      //   may throw nothing. Not silent, but not as ILocalTessagingEngine's documentation says. Found by flake hunt 48236846684,
      //   in the specification of that disposal. It occurs only when a container is disposed before its engine stops.
      if(_hasStopped) return;
      _wasDisposedBeforeStop = true;
      var observationsDropped = GetAllQueues().Sum(it => it.End());
      State.Assert(observationsDropped == 0, $"{PrematureDisposalMessage}, and {observationsDropped} tevent observations its observers had yet to make were dropped: the container rejects the scopes they run in once its disposal has begun. {StopBeforeDisposalGuidance}");
   }

   const string PrematureDisposalMessage = "The Tessaging engine's container was disposed before the engine had stopped";

   const string StopBeforeDisposalGuidance =
      $"Stop the engine first, with {nameof(ILocalTessagingEngine)}.{nameof(ILocalTessagingEngine.StopAsync)}, then dispose its container.";
}
