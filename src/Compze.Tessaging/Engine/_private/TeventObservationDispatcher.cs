using Compze.Tessaging.TessageBus._private;
using Compze.Contracts;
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

///<summary>The engine's tevent observation dispatch — its only background machinery: observers observe committed facts only,<br/>
/// off-thread, each in the order the tevents were committed. A local publisher's unit of work takes its place in each matching<br/>
/// observer's queue as it prepares to commit, and in that of each dynamic observer created while its commit is under way, and its<br/>
/// observations are dispatched once it has committed (<see cref="QueueAtTheCommitOf"/>);<br/>
/// an endpoint's arrival paths queue an already-committed fact as it arrives (<see cref="QueueForObservers"/>). Each observer's<br/>
/// queue dispatches in its own time: an observer's failure never fails the publisher, and an observer's latency never blocks<br/>
/// it, while an observing read model still sees the tevents in order.</summary>
///<remarks>Each observer invocation runs in a fresh scope with no transaction: the dispatch pump is started with<br/>
/// <see cref="ExecutionContext"/> flow suppressed, so no caller's ambient transaction — least of all the just-committed one<br/>
/// whose completion callback queues a local publish — can leak into an observer. A throwing observer is reported through the<br/>
/// <see cref="IBackgroundExceptionReporter"/>, never retried, and never stops its queue. Queued-but-undispatched work is<br/>
/// reported to the <see cref="ITessagesInFlightTracker"/>, so the testing host's at-rest wait covers the observation queues.<br/>
/// Created with the engine, stopped before the container tears down — no observation is discarded — because the drain runs<br/>
/// observers and observers need the container's scopes: the engine's stop, an endpoint's or a plain container's<br/>
/// (<see cref="ILocalTessagingEngine.StopAsync"/>), first closes the <see cref="AdmissionOfUnitsOfWork"/> and waits for the units<br/>
/// of work it admitted, then reaches <see cref="StopAsync"/>, after which nothing more can be queued. For a composition whose<br/>
/// engine hasn't stopped when its container is disposed, the container runs that stop as the first step of asynchronous disposal: the<br/>
/// <see cref="LocalTessagingEngine"/> that owns this sees to it.</remarks>
///<remarks>Two kinds of observer have queues here: composed observers, declared at composition, from the<br/>
/// <see cref="TessageHandlerRoster"/>, whose list never changes, and dynamic observers, created through <see cref="ObserveTevents"/>,<br/>
/// whose list changes as they are created and disposed. The dynamic list is replaced whole under <see cref="_dynamicObserversMonitor"/>, and read without it, so<br/>
/// queueing a tevent never waits for an observer being created or disposed. A disposed observer's queue leaves the list once no<br/>
/// call of the observer is running, so that a drain waits for a call that was running when it was disposed.</remarks>
sealed partial class TeventObservationDispatcher : IDisposable
{
   ///<summary>How long a drain waits for each observer's queue to empty, unless told otherwise.</summary>
   internal static readonly WaitTimeout PatienceWithEachObserverQueue = WaitTimeout.Seconds(30);

   readonly IReadOnlyList<ObserverDispatchQueue> _composedObserverQueues;
   readonly Action<TeventObserverRegistration> _assertADynamicObserverMissesNothing;
   readonly IScopeFactory _scopeFactory;
   readonly IBackgroundExceptionReporter _backgroundExceptionReporter;
   readonly ITessagesInFlightTracker _tessagesInFlightTracker;
   readonly ITaskRunner _taskRunner;
   readonly IMonitor _dynamicObserversMonitor = IMonitor.New();
   volatile IReadOnlyList<ObserverDispatchQueue> _dynamicObserverQueues = [];
   readonly IAwaitableThreadShared<UncommittedUnitsOfWork> _uncommittedUnitsOfWork = IAwaitableThreadShared.New(new UncommittedUnitsOfWork());
   volatile bool _hasStopped;
   ///<summary>What <see cref="StopAsync"/> stopped, for the messages that refuse what comes after; null until then.</summary>
   string? _whatStopped;
   ///<summary>Whether <see cref="Dispose"/> found the dispatch not stopped, and so ended its queues: nothing can be queued since.</summary>
   volatile bool _wasDisposedUnstopped;

   ///<summary>The dispatch of the engine that creates it, whose <paramref name="assertADynamicObserverMissesNothing"/> it asks, as it<br/>
   /// creates a dynamic observer, whether that observer would observe every tevent it subscribes to, wherever those are published:<br/>
   /// the <see cref="LocalTessagingEngine"/> asks its wire, if it has one.</summary>
   internal TeventObservationDispatcher(TessageHandlerRoster roster, IScopeFactory scopeFactory, IBackgroundExceptionReporter backgroundExceptionReporter, ITessagesInFlightTracker tessagesInFlightTracker, ITaskRunner taskRunner, Action<TeventObserverRegistration> assertADynamicObserverMissesNothing)
   {
      _scopeFactory = scopeFactory;
      _backgroundExceptionReporter = backgroundExceptionReporter;
      _tessagesInFlightTracker = tessagesInFlightTracker;
      _taskRunner = taskRunner;
      _composedObserverQueues = [..roster.TeventObserverRegistrations.Select(NewQueueFor)];
      _assertADynamicObserverMissesNothing = assertADynamicObserverMissesNothing;
   }


   ///<summary>Collects <paramref name="wrappedTevent"/>, published in <paramref name="unitOfWork"/>, the ambient transaction's unit of<br/>
   /// work, for its observers: the unit of work's tevents take their places together, in the order published, in the queues of<br/>
   /// their observers as it prepares to commit, and are dispatched once it has committed, so an observer of each unit of work gets<br/>
   /// them as one list. A unit of work that rolls back has its places withdrawn: nothing it published is observed.</summary>
   ///<remarks>Keyed by the unit of work's <see cref="UnitOfWorkId"/>, its transaction, so the tevents of every scope that publishes<br/>
   /// in the same transaction are one unit of work's. A unit of work leaves the collection only after its places are committed or<br/>
   /// withdrawn, so <see cref="StopAsync"/> can wait until each has been.</remarks>
   public void QueueAtTheCommitOf(IUnitOfWorkResolver unitOfWork, IPublisherTevent<ITevent> wrappedTevent)
   {
      var aNewUnitOfWork = _uncommittedUnitsOfWork.Update(ObservationsOfAUnitOfWork? (uncommittedUnitsOfWork) =>
      {
         if(uncommittedUnitsOfWork.Of(unitOfWork.Id) is {} observations)
         {
            observations.Add(wrappedTevent);
            return null;
         }

         uncommittedUnitsOfWork.Add(observations = new ObservationsOfAUnitOfWork(this, unitOfWork.Id, wrappedTevent));
         return observations;
      });

      aNewUnitOfWork?.EnlistInTheUnitOfWork();
   }

   ///<summary>Queues <paramref name="wrappedTevent"/> — a committed fact that arrived alone, with no unit of work known to this<br/>
   /// process — for every observer whose subscription matches it. Returns immediately: dispatch is off-thread, per-observer FIFO.</summary>
   public void QueueForObservers(IPublisherTevent<ITevent> wrappedTevent) => QueueCommittedTevents([wrappedTevent]);

   ///<summary>Queues <paramref name="committedTevents"/>, the tevents of one committed unit of work in the order published, for<br/>
   /// every observer whose subscription matches any: each matching tevent for an observer of each tevent, and the matching ones as<br/>
   /// one list for an observer of each unit of work. Returns immediately: dispatch is off-thread, per-observer FIFO.</summary>
   void QueueCommittedTevents(IReadOnlyList<IPublisherTevent<ITevent>> committedTevents)
   {
      AssertTheObserversCanStillObserve(committedTevents[0]);
      foreach(var queue in AllQueues()) queue.EnqueueObservationsOf(committedTevents);
   }

   ///<summary>Asserts that a tevent can still be dispatched to the observers, <paramref name="aCommittedTevent"/> naming what was<br/>
   /// committed or arrived: the dispatch has neither stopped nor been disposed unstopped.</summary>
   void AssertTheObserversCanStillObserve(IPublisherTevent<ITevent> aCommittedTevent)
   {
      State.Assert(!_wasDisposedUnstopped, $"{WasDisposedUnstopped}, so no observer will observe the {aCommittedTevent.Tevent.GetType().FullName} committed afterwards. {StopTheEngineBeforeTheContainersServiceProviderIsDisposed}");
      Invariant.Assert(!_hasStopped, $"{_whatStopped} has stopped, yet {aCommittedTevent.Tevent.GetType().FullName} was queued for its observers: nothing can be queued once the engine's stop has drained the observers, since its admission of units of work refuses every unit of work that would publish, and it waits for those it admitted before. Something committed or arrived past both.");
   }

   ///<summary>Whether any observer's subscription matches <paramref name="wrapperTeventType"/> — the deserialization-frugal<br/>
   /// question an arrival site asks from the envelope's type alone, so an arriving tessage nothing observes is never<br/>
   /// deserialized for observation's sake.</summary>
   public bool AnyTeventObserversFor(Type wrapperTeventType) =>
      _composedObserverQueues.Any(it => it.Observes(wrapperTeventType)) || _dynamicObserverQueues.Any(it => it.Observes(wrapperTeventType));

   ///<summary>Creates the observers <paramref name="observe"/> declares, observing from now on, until the returned object ends<br/>
   /// them: <see cref="IDynamicTeventObservers.ObserveTevents"/>. Each takes a place for every unit of work whose commit is under<br/>
   /// way, in the order they took their places in the queues there were, before it observes anything else: so it observes every unit of<br/>
   /// work that commits after this returns, and a unit of work that rolls back withdraws its place here too.</summary>
   ///<remarks>A unit of work's commit is under way from when it takes its places in the queues, as it prepares to commit, until its<br/>
   /// transaction has completed. One whose commit ended before has made its changes, in its database and in a memory image alike,<br/>
   /// which installs them as the transaction commits: a read made after this returns sees them.</remarks>
   public IDynamicTeventObservation ObserveTevents(Action<ITeventObservationRegistrar> observe)
   {
      State.Assert(!_hasStopped, $"{_whatStopped} has stopped, so it publishes no more tevents: an observer created now would observe nothing. Create observers before stopping it.");
      List<TeventObserverRegistration> observers = [];
      HandlerRegistrar.RunCallback<TeventObservationRegistrar>(new(observers.Add), observe);
      observers.ForEach(_assertADynamicObserverMissesNothing);

      IReadOnlyList<ObserverDispatchQueue> queues = [..observers.Select(NewQueueFor)];
      _uncommittedUnitsOfWork.Update(uncommittedUnitsOfWork =>
      {
         foreach(var unitOfWork in uncommittedUnitsOfWork.CommitsUnderWay) unitOfWork.TakeThePlacesIn(queues);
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
         queue.AfterItsLastCall(() => _dynamicObserversMonitor.Locked(() => _dynamicObserverQueues = [.._dynamicObserverQueues.Where(it => it != queue)]));
      }
   }

   ObserverDispatchQueue NewQueueFor(TeventObserverRegistration observer) =>
      new(observer, _scopeFactory, _backgroundExceptionReporter, _tessagesInFlightTracker, _taskRunner);

   ///<summary>Drains every observer queue, holding no thread while it waits. An observer can itself publish (through an<br/>
   /// Independent* publisher), queueing further observation work on another queue, so draining runs in passes until one full pass<br/>
   /// finds every queue already empty. A queue that will not drain — a hanging observer — throws on the supplied patience, which<br/>
   /// defaults to <see cref="PatienceWithEachObserverQueue"/>. Cancelling <paramref name="cancellationToken"/> ends only the wait:<br/>
   /// the observers go on, and a later drain waits for them.</summary>
   public async Task DrainAsync(WaitTimeout? patience = null, CancellationToken cancellationToken = default)
   {
      bool anyQueueHadWork;
      do
      {
         anyQueueHadWork = false;
         foreach(var queue in AllQueues())
            anyQueueHadWork |= await queue.AwaitDrainedAsync(patience ?? PatienceWithEachObserverQueue, cancellationToken).caf();
      } while(anyQueueHadWork);
   }

   IEnumerable<ObserverDispatchQueue> AllQueues() => [.._composedObserverQueues, .._dynamicObserverQueues];

   ///<summary>Names the observers still observing, or with observations queued, for a stop that overran its time; empty when none is.</summary>
   internal string DescribeTheObserversStillObserving() =>
      AllQueues().Where(it => it.IsBusy).Select(it => it.ObserverDescription).ToList() is { Count: > 0 } busy
         ? $" The observers still observing: {string.Join("; ", busy)}."
         : "";

   ///<summary>The dispatch's part of the stop of the engine, <paramref name="whatStops"/>, which has closed its<br/>
   /// <see cref="AdmissionOfUnitsOfWork"/> and waited for every unit of work it admitted: waits until each has committed its places<br/>
   /// in the queues or withdrawn them, drains every queue, however long it takes, then marks the dispatch stopped. From then on nothing can be<br/>
   /// queued, and an observer created is refused. It doesn't wait for <paramref name="theUnitOfWorkTheStopRunsIn"/>, which can end<br/>
   /// only after the stop has. The engine's stop bounds how long its caller waits, and goes on.</summary>
   public async Task StopAsync(string whatStops, UnitOfWorkId? theUnitOfWorkTheStopRunsIn)
   {
      await _uncommittedUnitsOfWork.AwaitAsync(it => it.UnitsOfWork.All(unitOfWork => unitOfWork == theUnitOfWorkTheStopRunsIn)).caf();
      await DrainAsync(WaitTimeout.Infinite).caf();
      _whatStopped = whatStops;
      _hasStopped = true;
   }

   ///<summary>Disposed by its container after the container has stopped its engine (<see cref="LocalTessagingEngine"/>),<br/>
   /// it has nothing left to do. It is disposed unstopped only when that stop failed, such as on an observer that hangs, or when the<br/>
   /// service provider of the container that underlies Compze's is disposed directly, bypassing Compze's container. The container<br/>
   /// refuses new scopes from the moment its disposal begins, so it then can't run the observers: it drops what is queued for them,<br/>
   /// and throws an <see cref="InvalidOperationException"/> that says how many observations it dropped, if any. A unit of work that<br/>
   /// commits afterwards fails after its commit, as nothing it published can be observed.</summary>
   public void Dispose()
   {
      //bug: an observation the pump takes after the underlying service provider's disposal has begun, and before that disposal
      //   reaches this dispatcher, fails on the scope the provider refuses: it is reported to the background-exception reporter
      //   as an ObjectDisposedException, one for each observation, rather than counted among those dropped here, so the disposal
      //   may throw nothing. Not silent, but not as ILocalTessagingEngine's documentation says. Found by flake hunt 48236846684,
      //   in the specification of that disposal. Only a disposal that bypasses Compze's container meets it.
      if(_hasStopped) return;
      _wasDisposedUnstopped = true;
      var observationsDropped = AllQueues().Sum(it => it.End());
      State.Assert(observationsDropped == 0, $"{WasDisposedUnstopped}, and {observationsDropped} tevent observations its observers had yet to make were dropped: the container refuses the scopes they run in once its disposal has begun. {StopTheEngineBeforeTheContainersServiceProviderIsDisposed}");
   }

   const string WasDisposedUnstopped = "The Tessaging engine's container was disposed before the engine had stopped";

   const string StopTheEngineBeforeTheContainersServiceProviderIsDisposed =
      $"Compze's container, disposed asynchronously through {nameof(IDependencyInjectionContainer)} or through the service provider its factory hands a host, stops its engine as the first step of its disposal. The service provider of the container that underlies it, disposed directly, does not: stop the engine first, with {nameof(ILocalTessagingEngine)}.{nameof(ILocalTessagingEngine.StopAsync)}, or dispose Compze's container asynchronously instead.";
}
