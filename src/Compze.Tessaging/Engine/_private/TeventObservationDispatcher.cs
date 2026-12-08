using Compze.Tessaging.TessageBus._private;
using Compze.Contracts;
using Compze.DependencyInjection._internal;
using Compze.DependencyInjection.Abstractions;
using Compze.Tessaging.Engine.HandlerRegistration;
using Compze.Tessaging.Engine.HandlerRegistration._private;
using Compze.Tessaging._internal.TessagesInFlight;
using Compze.Tessaging._private.SystemCE.ThreadingCE;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.TessageTypes;
using Compze.Threading;
using Compze.Threading.ResourceAccess;
using Compze.Threading.Tasks;

namespace Compze.Tessaging.Engine._private;

///<summary>The engine's tevent observation dispatch — its only background machinery: observers observe committed facts only,<br/>
/// off-thread, in per-observer FIFO order. A dispatch site queues committed tevents through <see cref="QueueCommittedTevents"/> —<br/>
/// the local publisher's unit of work when it commits, through <see cref="QueueAtTheCommitOf"/>, and an endpoint's arrival paths<br/>
/// as an already-committed fact arrives — and each matching observer's queue dispatches it in its own time: an observer's<br/>
/// failure never fails the publisher, and an observer's latency never blocks it, while an observing read model still sees the<br/>
/// tevents in order.</summary>
///<remarks>Each observer invocation runs in a fresh scope with no transaction: the dispatch pump is started with<br/>
/// <see cref="ExecutionContext"/> flow suppressed, so no caller's ambient transaction — least of all the just-committed one<br/>
/// whose completion callback queues a local publish — can leak into an observer. A throwing observer is reported through the<br/>
/// <see cref="IBackgroundExceptionReporter"/>, never retried, and never stops its queue. Queued-but-undispatched work is<br/>
/// reported to the <see cref="ITessagesInFlightTracker"/>, so the testing host's at-rest wait covers the observation queues.<br/>
/// Created with the engine, stopped before the container tears down — no observation is discarded — because the drain runs<br/>
/// observers and observers need the container's scopes: the engine's stop, an endpoint's or a plain container's<br/>
/// (<see cref="ILocalTessagingEngine.StopAsync"/>), first closes the <see cref="AdmissionOfUnitsOfWork"/> and waits for the units<br/>
/// of work it admitted, then reaches <see cref="StopAsync"/>, after which nothing more can be queued. For a composition whose<br/>
/// engine hasn't stopped when its container is disposed, the container runs that stop as the first step of its disposal: this<br/>
/// adds it to the container's <see cref="StopsThatPrecedeDisposal"/> as it is created.</remarks>
///<remarks>Two kinds of observer have queues here: composed observers, declared at composition, from the<br/>
/// <see cref="TessageHandlerRoster"/>, whose list never changes, and dynamic observers, created through <see cref="ObserveTevents"/>,<br/>
/// whose list changes as they are created and disposed. The dynamic list is replaced whole under <see cref="_dynamicObserversMonitor"/>, and read without it, so<br/>
/// queueing a tevent never waits for an observer being created or disposed. A disposed observer's queue leaves the list once no<br/>
/// call of the observer is running, so that a drain waits for a call that was running when it was disposed.</remarks>
sealed partial class TeventObservationDispatcher : IDisposable
{
   ///<summary>How long a drain waits for each observer's queue to empty, unless told otherwise.</summary>
   internal static readonly WaitTimeout PatienceWithEachObserverQueue = WaitTimeout.Seconds(30);
   const string WhatTheContainersDisposalStops = "The Tessaging engine of the container, which the container's disposal stopped";

   readonly AdmissionOfUnitsOfWork _admission;
   readonly IReadOnlyList<ObserverDispatchQueue> _composedObserverQueues;
   readonly bool _isTheEngineOfAnEndpoint;
   readonly IReadOnlyList<Type> _teventTypesSubscribedForDynamicObservers;
   readonly IScopeFactory _scopeFactory;
   readonly IBackgroundExceptionReporter _backgroundExceptionReporter;
   readonly ITessagesInFlightTracker _tessagesInFlightTracker;
   readonly ITaskRunner _taskRunner;
   readonly IMonitor _dynamicObserversMonitor = IMonitor.New();
   volatile IReadOnlyList<ObserverDispatchQueue> _dynamicObserverQueues = [];
   readonly IAwaitableThreadShared<Dictionary<UnitOfWorkId, List<IPublisherTevent<ITevent>>>> _teventsOfUncommittedUnitsOfWork = IAwaitableThreadShared.New(new Dictionary<UnitOfWorkId, List<IPublisherTevent<ITevent>>>());
   volatile bool _hasStopped;
   ///<summary>What <see cref="StopAsync"/> stopped, for the messages that refuse what comes after; null until then.</summary>
   string? _whatStopped;
   ///<summary>The unit of work <see cref="StopAsync"/> ran in, which it couldn't wait for; null when it ran in none.</summary>
   UnitOfWorkId? _theUnitOfWorkTheStopDidNotWaitFor;
   ///<summary>Whether <see cref="Dispose"/> found the dispatch not stopped, and so ended its queues: nothing can be queued since.</summary>
   volatile bool _wasDisposedUnstopped;

   internal TeventObservationDispatcher(TessageHandlerRoster roster, IScopeFactory scopeFactory, IBackgroundExceptionReporter backgroundExceptionReporter, ITessagesInFlightTracker tessagesInFlightTracker, ITaskRunner taskRunner, AdmissionOfUnitsOfWork admission, StopsThatPrecedeDisposal stopsThatPrecedeTheContainersDisposal)
   {
      _scopeFactory = scopeFactory;
      _backgroundExceptionReporter = backgroundExceptionReporter;
      _tessagesInFlightTracker = tessagesInFlightTracker;
      _taskRunner = taskRunner;
      _admission = admission;
      _composedObserverQueues = [..roster.TeventObserverRegistrations.Select(NewQueueFor)];
      _isTheEngineOfAnEndpoint = roster.IsTheEngineOfAnEndpoint;
      _teventTypesSubscribedForDynamicObservers = roster.TeventTypesSubscribedForDynamicObservers;
      stopsThatPrecedeTheContainersDisposal.Add(StopTheEngineUnlessItHasStoppedAsync);
   }

   ///<summary>Collects <paramref name="wrappedTevent"/>, published in <paramref name="unitOfWork"/>, for its observers: the unit of<br/>
   /// work's tevents are queued together, in the order published, when it commits, so an observer of each unit of work gets them<br/>
   /// as one list. A unit of work that rolls back queues nothing.</summary>
   ///<remarks>Keyed by the unit of work's <see cref="UnitOfWorkId"/>, its transaction, so the tevents of every scope that publishes<br/>
   /// in the same transaction are one unit of work's. A unit of work leaves the collection only after its committed tevents are<br/>
   /// queued, the two callbacks running in the order they are registered, so <see cref="StopAsync"/> can wait until each has been.</remarks>
   public void QueueAtTheCommitOf(IUnitOfWorkResolver unitOfWork, IPublisherTevent<ITevent> wrappedTevent)
   {
      var teventsOfANewUnitOfWork = _teventsOfUncommittedUnitsOfWork.Update(List<IPublisherTevent<ITevent>>? (teventsByUnitOfWork) =>
      {
         if(teventsByUnitOfWork.TryGetValue(unitOfWork.Id, out var tevents))
         {
            tevents.Add(wrappedTevent);
            return null;
         }

         teventsByUnitOfWork.Add(unitOfWork.Id, tevents = [wrappedTevent]);
         return tevents;
      });

      if(teventsOfANewUnitOfWork == null) return;
      //The list is captured, not looked up. The unit of work leaves the collection after its tevents are queued, as StopAsync needs.
      unitOfWork.OnCommittedSuccessfully(() => QueueTheCommittedTeventsOf(unitOfWork.Id, teventsOfANewUnitOfWork));
      unitOfWork.OnCompleted(() => _teventsOfUncommittedUnitsOfWork.Update(it => it.Remove(unitOfWork.Id)));
   }

   ///<summary>Queues <paramref name="committedTevents"/>, the tevents that <paramref name="unitOfWork"/> committed. Refuses them when<br/>
   /// <paramref name="unitOfWork"/> is the one the stop ran in, which it didn't wait for, and which committed after it.</summary>
   void QueueTheCommittedTeventsOf(UnitOfWorkId unitOfWork, IReadOnlyList<IPublisherTevent<ITevent>> committedTevents)
   {
      State.Assert(!(_hasStopped && unitOfWork == _theUnitOfWorkTheStopDidNotWaitFor),
                   () => $"{_whatStopped} has stopped, and no observer will observe the {committedTevents[0].Tevent.GetType().FullName} that this unit of work committed afterwards. The stop ran in this unit of work, so it couldn't wait for it to end, as when a unit of work disposes its own container. Let the unit of work end before stopping the engine or disposing its container.");
      QueueCommittedTevents(committedTevents);
   }

   ///<summary>Queues <paramref name="wrappedTevent"/> — a committed fact that arrived alone, with no unit of work known to this<br/>
   /// process — for every observer whose subscription matches it. Returns immediately: dispatch is off-thread, per-observer FIFO.</summary>
   public void QueueForObservers(IPublisherTevent<ITevent> wrappedTevent) => QueueCommittedTevents([wrappedTevent]);

   ///<summary>Queues <paramref name="committedTevents"/>, the tevents of one committed unit of work in the order published, for<br/>
   /// every observer whose subscription matches any: each matching tevent for an observer of each tevent, and the matching ones as<br/>
   /// one list for an observer of each unit of work. Returns immediately: dispatch is off-thread, per-observer FIFO.</summary>
   void QueueCommittedTevents(IReadOnlyList<IPublisherTevent<ITevent>> committedTevents)
   {
      State.Assert(!_wasDisposedUnstopped, () => $"{WasDisposedUnstopped}, so no observer will observe the {committedTevents[0].Tevent.GetType().FullName} committed afterwards. {StopTheEngineBeforeTheContainersServiceProviderIsDisposed}");
      Invariant.Assert(!_hasStopped, () => $"{_whatStopped} has stopped, yet {committedTevents[0].Tevent.GetType().FullName} was queued for its observers: nothing can be queued once the engine's stop has drained the observers, since its admission of units of work refuses every unit of work that would publish, and it waits for those it admitted before. Something committed or arrived past both.");
      foreach(var queue in _composedObserverQueues) queue.EnqueueObservationsOf(committedTevents);
      foreach(var queue in _dynamicObserverQueues) queue.EnqueueObservationsOf(committedTevents);
   }

   ///<summary>Whether any observer's subscription matches <paramref name="wrapperTeventType"/> — the deserialization-frugal<br/>
   /// question an arrival site asks from the envelope's type alone, so an arriving tessage nothing observes is never<br/>
   /// deserialized for observation's sake.</summary>
   public bool AnyTeventObserversFor(Type wrapperTeventType) =>
      _composedObserverQueues.Any(it => it.Observes(wrapperTeventType)) || _dynamicObserverQueues.Any(it => it.Observes(wrapperTeventType));

   ///<summary>Creates the observers <paramref name="observe"/> declares, observing from now on, until the returned object is<br/>
   /// disposed: <see cref="IDynamicTeventObservers.ObserveTevents"/>.</summary>
   public IDisposable ObserveTevents(Action<ITeventObservationRegistrar> observe)
   {
      State.Assert(!_hasStopped, () => $"{_whatStopped} has stopped, so it publishes no more tevents: an observer created now would observe nothing. Create observers before stopping it.");
      List<TeventObserverRegistration> observers = [];
      HandlerRegistrar.RunCallback<TeventObservationRegistrar>(new(observers.Add), observe);
      if(_isTheEngineOfAnEndpoint) observers.ForEach(AssertSubscribedForDynamicObservers);

      IReadOnlyList<ObserverDispatchQueue> queues = [..observers.Select(NewQueueFor)];
      _dynamicObserversMonitor.Locked(() => _dynamicObserverQueues = [.._dynamicObserverQueues, ..queues]);
      return new DynamicObservation(this, queues);
   }

   ///<summary>Asserts that <paramref name="observer"/>, a dynamic observer in an endpoint, observes only tevents the endpoint<br/>
   /// subscribed to for its dynamic observers with <see cref="Endpoints.EndpointBuilder.SubscribeForDynamicObservers{TTevent}"/>:<br/>
   /// of what no handler or composed observer subscribes to, its peers send it only those. A plain container has no other<br/>
   /// endpoints, and asserts nothing.</summary>
   void AssertSubscribedForDynamicObservers(TeventObserverRegistration observer) =>
      State.Assert(_teventTypesSubscribedForDynamicObservers.Any(observer.ObservesOnlyTeventsCompatibleWith),
                   () => $"{observer.SubscribedTeventType.FullName} isn't subscribed to for dynamic observers in this endpoint, so a dynamic observer of it is refused, even if only this endpoint's own process publishes it. An endpoint asks its peers for the tevent types it subscribes to only when it starts, and nothing can tell that no peer publishes this one: the observer would observe the tevents published in its own process and, silently, none of those other endpoints publish. Subscribe to it, or to a tevent type it is compatible with, where the endpoint is composed: endpoint.{nameof(Endpoints.EndpointBuilder.SubscribeForDynamicObservers)}<{observer.SubscribedTeventType.Name}>().");

   ///<summary>Ends the dynamic observers of <paramref name="queues"/>: no tevent is queued for them any more, and what was queued and<br/>
   /// not yet taken is dropped. Doesn't wait for a call already running: a queue with one stays in <see cref="_dynamicObserverQueues"/>,<br/>
   /// dropping what is queued on it, until that call has returned, so that <see cref="DrainAsync"/> waits for it.</summary>
   void EndDynamicObservation(IReadOnlyList<ObserverDispatchQueue> queues)
   {
      foreach(var queue in queues) queue.End(whenNoCallIsRunning: () => _dynamicObserversMonitor.Locked(() => _dynamicObserverQueues = [.._dynamicObserverQueues.Where(it => it != queue)]));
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

   ///<summary>The dispatch's part of the stop of the engine, <paramref name="whatStops"/>, which has closed its<br/>
   /// <see cref="AdmissionOfUnitsOfWork"/> and waited for every unit of work it admitted: waits until the tevents of each that<br/>
   /// committed are queued, drains every queue, then marks the dispatch stopped. From then on nothing can be queued, and an<br/>
   /// observer created is refused. <paramref name="patience"/> bounds the wait for each queue to drain. A stop whose<br/>
   /// <paramref name="cancellationToken"/> is cancelled before then leaves the dispatch running. It doesn't wait for<br/>
   /// <paramref name="theUnitOfWorkTheStopRunsIn"/>, which can end only after the stop has.</summary>
   public async Task StopAsync(string whatStops, WaitTimeout patience, CancellationToken cancellationToken, UnitOfWorkId? theUnitOfWorkTheStopRunsIn = null)
   {
      await _teventsOfUncommittedUnitsOfWork.AwaitAsync(it => it.Keys.All(unitOfWork => unitOfWork == theUnitOfWorkTheStopRunsIn), cancellationToken, patience).caf();
      await DrainAsync(patience, cancellationToken).caf();
      _whatStopped = whatStops;
      _theUnitOfWorkTheStopDidNotWaitFor = theUnitOfWorkTheStopRunsIn;
      _hasStopped = true;
   }

   ///<summary>The engine's stop, which the container runs as the first step of its disposal, while it still begins the scopes the<br/>
   /// observers run in: for a container disposed without <see cref="ILocalTessagingEngine.StopAsync"/>, or an endpoint whose stop<br/>
   /// didn't complete, it does what that stop does. Once the engine has stopped, or this was disposed unstopped, it does nothing.</summary>
   ///<remarks>A container disposed in a unit of work of its own, as when its owner disposes it while that work still runs, can't<br/>
   /// wait for that unit of work, which ends only after the disposal: the stop waits for every other. The unit of work then commits<br/>
   /// or rolls back after the container is disposed. If it commits, the commit throws afterwards, since no observer can observe its<br/>
   /// tevents any more.</remarks>
   async Task StopTheEngineUnlessItHasStoppedAsync()
   {
      if(_hasStopped || _wasDisposedUnstopped) return;
      var theUnitOfWorkTheDisposalRunsIn = UnitOfWorkId.OfTheAmbientTransaction();
      await _admission.CloseAsync(WhatTheContainersDisposalStops, static _ => {}, CancellationToken.None, theUnitOfWorkTheDisposalRunsIn).caf();
      await StopAsync(WhatTheContainersDisposalStops, PatienceWithEachObserverQueue, CancellationToken.None, theUnitOfWorkTheDisposalRunsIn).caf();
   }

   ///<summary>Disposed by its container after the container has stopped it (<see cref="StopTheEngineUnlessItHasStoppedAsync"/>),<br/>
   /// it has nothing left to do. It is disposed unstopped only when that stop failed, such as on an observer that hangs, or when the<br/>
   /// service provider of the container that underlies Compze's is disposed directly, bypassing Compze's container. The container<br/>
   /// refuses new scopes from the moment its disposal begins, so it then can't run the observers: it drops what is queued for them,<br/>
   /// and throws an <see cref="InvalidOperationException"/> that says how many observations it dropped, if any. A unit of work that<br/>
   /// commits afterwards fails after its commit, as nothing it published can be observed.</summary>
   public void Dispose()
   {
      if(_hasStopped) return;
      _wasDisposedUnstopped = true;
      var observationsDropped = AllQueues().Sum(it => it.End(whenNoCallIsRunning: static () => {}));
      State.Assert(observationsDropped == 0, () => $"{WasDisposedUnstopped}, and {observationsDropped} tevent observations its observers had yet to make were dropped: the container refuses the scopes they run in once its disposal has begun. {StopTheEngineBeforeTheContainersServiceProviderIsDisposed}");
   }

   const string WasDisposedUnstopped = "The Tessaging engine's container was disposed before the engine had stopped";

   const string StopTheEngineBeforeTheContainersServiceProviderIsDisposed =
      $"Compze's container, disposed through {nameof(IDependencyInjectionContainer)} or through the service provider its factory hands a host, stops its engine as the first step of its disposal. The service provider of the container that underlies it, disposed directly, does not: stop the engine first, with {nameof(ILocalTessagingEngine)}.{nameof(ILocalTessagingEngine.StopAsync)}, or dispose Compze's container instead.";
}
