using Compze.Tessaging.TessageBus._private;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Contracts;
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
/// of work it admitted, then reaches <see cref="StopAsync"/>, after which nothing more can be queued. The container's own disposal<br/>
/// of this singleton is only the backstop for a composition that never stops its engine.</remarks>
///<remarks>Two kinds of observer have queues here: composed observers, declared at composition, from the<br/>
/// <see cref="TessageHandlerRoster"/>, whose list never changes, and dynamic observers, created through <see cref="ObserveTevents"/>,<br/>
/// whose list changes as they are created and disposed. The dynamic list is replaced whole under <see cref="_dynamicObserversMonitor"/>, and read without it, so<br/>
/// queueing a tevent never waits for an observer being created or disposed. A disposed observer's queue leaves the list once no<br/>
/// call of the observer is running, so that a drain waits for a call that was running when it was disposed.</remarks>
sealed partial class TeventObservationDispatcher : IDisposable, IAsyncDisposable
{
   static readonly WaitTimeout DrainAtDisposalTimeout = WaitTimeout.Seconds(30);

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

   internal TeventObservationDispatcher(TessageHandlerRoster roster, IScopeFactory scopeFactory, IBackgroundExceptionReporter backgroundExceptionReporter, ITessagesInFlightTracker tessagesInFlightTracker, ITaskRunner taskRunner)
   {
      _scopeFactory = scopeFactory;
      _backgroundExceptionReporter = backgroundExceptionReporter;
      _tessagesInFlightTracker = tessagesInFlightTracker;
      _taskRunner = taskRunner;
      _composedObserverQueues = [..roster.TeventObserverRegistrations.Select(NewQueueFor)];
      _isTheEngineOfAnEndpoint = roster.IsTheEngineOfAnEndpoint;
      _teventTypesSubscribedForDynamicObservers = roster.TeventTypesSubscribedForDynamicObservers;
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
      unitOfWork.OnCommittedSuccessfully(() => QueueCommittedTevents(teventsOfANewUnitOfWork));
      unitOfWork.OnCompleted(() => _teventsOfUncommittedUnitsOfWork.Update(it => it.Remove(unitOfWork.Id)));
   }

   ///<summary>Queues <paramref name="wrappedTevent"/> — a committed fact that arrived alone, with no unit of work known to this<br/>
   /// process — for every observer whose subscription matches it. Returns immediately: dispatch is off-thread, per-observer FIFO.</summary>
   public void QueueForObservers(IPublisherTevent<ITevent> wrappedTevent) => QueueCommittedTevents([wrappedTevent]);

   ///<summary>Queues <paramref name="committedTevents"/>, the tevents of one committed unit of work in the order published, for<br/>
   /// every observer whose subscription matches any: each matching tevent for an observer of each tevent, and the matching ones as<br/>
   /// one list for an observer of each unit of work. Returns immediately: dispatch is off-thread, per-observer FIFO.</summary>
   void QueueCommittedTevents(IReadOnlyList<IPublisherTevent<ITevent>> committedTevents)
   {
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

   ///<summary>Drains every observer queue — no observation is discarded at disposal — holding no thread while it waits. An<br/>
   /// observer can itself publish (through an Independent* publisher), queueing further observation work on another queue, so<br/>
   /// draining runs in passes until one full pass finds every queue already empty. A queue that will not drain — a hanging<br/>
   /// observer — throws on the supplied patience, which defaults to <see cref="DrainAtDisposalTimeout"/>. Cancelling<br/>
   /// <paramref name="cancellationToken"/> ends only the wait: the observers go on, and a later drain waits for them.</summary>
   public async Task DrainAsync(WaitTimeout? patience = null, CancellationToken cancellationToken = default)
   {
      bool anyQueueHadWork;
      do
      {
         anyQueueHadWork = false;
         foreach(var queue in (IEnumerable<ObserverDispatchQueue>)[.._composedObserverQueues, .._dynamicObserverQueues])
            anyQueueHadWork |= await queue.AwaitDrainedAsync(patience ?? DrainAtDisposalTimeout, cancellationToken).caf();
      } while(anyQueueHadWork);
   }

   ///<summary>The dispatch's part of the stop of the engine, <paramref name="whatStops"/>, which has closed its<br/>
   /// <see cref="AdmissionOfUnitsOfWork"/> and waited for every unit of work it admitted: waits until the tevents of each that<br/>
   /// committed are queued, drains every queue, then marks the dispatch stopped. From then on nothing can be queued, and an<br/>
   /// observer created is refused. <paramref name="patience"/> bounds the wait for each queue to drain. A stop whose<br/>
   /// <paramref name="cancellationToken"/> is cancelled before then leaves the dispatch running.</summary>
   public async Task StopAsync(string whatStops, WaitTimeout patience, CancellationToken cancellationToken)
   {
      await _teventsOfUncommittedUnitsOfWork.AwaitAsync(it => it.Count == 0, cancellationToken, patience).caf();
      await DrainAsync(patience, cancellationToken).caf();
      _whatStopped = whatStops;
      _hasStopped = true;
   }

   public async ValueTask DisposeAsync()
   {
      //bug: This backstop can dispatch nothing: both containers refuse BeginScope from the moment their disposal begins, before
      //   they dispose this singleton, so each observation it dispatches fails with ObjectDisposedException, reported to the
      //   IBackgroundExceptionReporter, and is lost. A plain container disposed without ILocalTessagingEngine.StopAsync, whose
      //   documentation says its disposal does a stop's job, loses whatever its observers had not observed. An endpoint's stop
      //   always runs before its container's disposal, so only a plain container meets it. Found 2026-12-08, with the fix that
      //   made the endpoint's stop close the AdmissionOfUnitsOfWork.
      await DrainAsync().caf();
   }

   ///<summary>The backstop for a container disposed synchronously: an endpoint has drained already, so this waits only in a<br/>
   /// composition without the endpoint's lifecycle.</summary>
   public void Dispose()
   {
      //todo:urgent: a synchronous wait on asynchronous work, through WaitUnwrappingException, which VSTHRD002 can't see: it
      //   holds this thread, and stalls while the thread pool is busy. See
      //   dev_docs/TODO/synchronous-paths-that-need-a-free-thread-pool-thread.md (Magnus, 2026-11-24).
      DrainAsync().WaitUnwrappingException();
   }
}
