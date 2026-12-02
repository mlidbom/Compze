using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tessaging.Administration._private.Tevents;
using Compze.Contracts;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Logging;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Tessaging.Endpoints.BestEffort;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Engine._private;
using Compze.Tessaging._private.HandlerAvailability;
using Compze.Tessaging.Peers._internal;
using Compze.Tessaging._private.SystemCE.ThreadingCE;
using Compze.Tessaging._private.Routing;
using Compze.Tessaging._internal.Transport;

namespace Compze.Tessaging.Endpoints;

///<summary>
/// An endpoint: a LocalTessagingEngine given identity and a wire — an <see cref="EndpointId"/> (stable identity across
/// restarts), one transport server with one address, discovery and announcement, the router, peer memory, and the TessageBus
/// delivery machinery of its tier. There are exactly two endpoint types, differing only in what crossing the endpoint
/// boundary guarantees: <see cref="BestEffortEndpoint"/> and <see cref="ExactlyOnceEndpoint"/>. Both serve all four tessage
/// kinds, unconditionally.
///
/// The endpoint is first-class: a plain composition root that owns its container and drives its own lifecycle —
/// <see cref="StartAsync"/> runs the up-phases in order (listen → announce → send), <see cref="StopAsync"/> runs the mirror
/// (retract → stop sending → stop listening → drain), so an announced address is always one that is actually listening,
/// and disposal stops the endpoint unless it already stopped, then disposes its container. A fatal failure in the endpoint's
/// own machinery (<see cref="FatalFailures"/>) stops it at once, without draining, and faults <see cref="Stopped"/>.
/// <see cref="StopListeningAsync"/>
/// stays public for a caller scripting that one phase deliberately — a specification stopping the listening to observe
/// delivery waiting out downtime. An <see cref="IEndpointHost"/> is an optional convenience starting and disposing several
/// endpoints together; it adds nothing an endpoint cannot do alone.
///</summary>
public abstract class Endpoint : IEndpoint
{
   readonly IDependencyInjectionContainer _container;
   readonly EndpointConfiguration _configuration;
   readonly IEndpointTransportServer _transportServer;
   TransportRequestHandlerMap RequestHandlers => ServiceLocator.Resolve<TransportRequestHandlerMap>();
   readonly IReadOnlyList<IEndpointAddressAnnouncer> _addressAnnouncers;
   //Null when the endpoint declares no discovery registry: it serves whatever reaches it, and its own roster serves its sends inline, but it connects to no other endpoint.
   readonly IEndpointRegistry? _endpointRegistry;
   readonly ITessagingRouter _router;
   readonly IPeerRegistry _peerRegistry;
   readonly IHandlerAvailability _handlerAvailability;
   readonly IBackgroundExceptionReporter _backgroundExceptionReporter;
   readonly FatalFailures _fatalFailures;

   //One gate for starting, stopping and stopping on a fatal failure, so that a fatal failure reported while the endpoint starts
   //or stops waits for that to finish rather than racing it.
#pragma warning disable CA2213 // The endpoint never requests AvailableWaitHandle, so the semaphore owns no OS handle. Disposing it would break concurrent and later starts and stops.
   readonly SemaphoreSlim _lifecycleGate = new(1, 1);
#pragma warning restore CA2213
   readonly TaskCompletionSource _stopped = new(TaskCreationOptions.RunContinuationsAsynchronously);
   readonly TaskCompletionSource _disposed = new(TaskCreationOptions.RunContinuationsAsynchronously);
   readonly Task _stoppingOnTheFirstFatalFailure;
   int _disposalStarted;
   //How many of the fatal failures Stopped faulted with: those reported later, during disposal, disposal throws.
   int _fatalFailuresSurfacedByStopping;

   bool _isListening;
   bool _hasAnnounced;
   bool _isSending;
   bool _hasStopped;

   private protected Endpoint(IDependencyInjectionContainer container,
                              EndpointConfiguration configuration,
                              IReadOnlyList<IEndpointAddressAnnouncer> addressAnnouncers,
                              IEndpointRegistry? endpointRegistry)
   {
      _container = container;
      _configuration = configuration;
      _addressAnnouncers = addressAnnouncers;
      _endpointRegistry = endpointRegistry;
      ServiceLocator = container.RootResolver;
      _transportServer = ServiceLocator.Resolve<IEndpointTransportServer>();
      _router = ServiceLocator.Resolve<ITessagingRouter>();
      _peerRegistry = ServiceLocator.Resolve<IPeerRegistry>();
      _handlerAvailability = ServiceLocator.Resolve<IHandlerAvailability>();
      _backgroundExceptionReporter = ServiceLocator.Resolve<IBackgroundExceptionReporter>();
      _fatalFailures = ServiceLocator.Resolve<FatalFailures>();
      _stoppingOnTheFirstFatalFailure = StopOnTheFirstFatalFailureAsync();
   }

   ///<summary>The endpoint's stable identity: addresses are per-instance and change across restarts; the <see cref="EndpointId"/> never does.</summary>
   internal EndpointId Id => _configuration.Id;

   public IRootResolver ServiceLocator { get; }

   ///<summary>The address where the endpoint's one transport server listens — serving every remotable capability the endpoint<br/>
   /// speaks, of every tessage kind. Null until the endpoint is listening, and again once it stops: the transport server clears<br/>
   /// its address before tearing down, so this is safe to read concurrently with the endpoint starting or stopping.</summary>
   public EndpointAddress? Address => _transportServer.Address;

   public bool IsRunning => _isListening && _isSending;

   public Task Stopped
   {
      get
      {
         //review-naming: IEndpoint.Stopped, for the task that completes when the endpoint stops and faults on a fatal failure.
         //   Completion, as in TPL Dataflow and channels, is the other candidate. (unmappable-advertised-types, 2026-11-28)
         return _stopped.Task;
      }
   }

   public async Task StartAsync()
   {
      await _lifecycleGate.WaitAsync().caf();
      try
      {
         ThrowIfDisposed();
         //An endpoint a fatal failure stopped throws that failure: why it stopped is what its caller needs to know.
         if(_hasStopped) await Stopped.caf();
         State.Assert(!_hasStopped, () => $"Endpoint '{_configuration.Name}' ({Id}) has stopped, and a stopped endpoint never starts again: build a new endpoint from its declaration instead.");
         await StartListeningAsync().caf();
         await AnnounceAddressAsync().caf();
         await StartSendingAsync().caf();
      }
      finally
      {
         _lifecycleGate.Release();
      }
   }

   async Task StartListeningAsync()
   {
      State.Assert(!_isListening);
      //refactor: Every lifecycle step of every endpoint, here and in the other start and stop phases, is logged at Information,
      //   which a console logger shows by default: a process hosting a few endpoints prints a dozen lines at each start and stop.
      //   Debug would suit steps that go as planned. (website-and-docs, 2026-11-24)
      this.Log().Info($"Endpoint '{_configuration.Name}' ({Id}) starting to listen");

      //Whether this process may run the endpoint at all is decided before the endpoint touches anything else: a refused claim
      //throws out of here with the endpoint still fully un-started, so its teardown has nothing to unwind.
      await ClaimTheProcessLockAsync().caf();
      _isListening = true;

      await _peerRegistry.StartAsync().caf();
      await StartTheDurableVerticalAsync().caf();
      await _transportServer.StartAsync().caf();
   }

   Task AnnounceAddressAsync()
   {
      State.Assert(_isListening && !_hasAnnounced);
      this.Log().Info($"Endpoint '{_configuration.Name}' ({Id}) announcing address");
      _hasAnnounced = true;
      var address = _transportServer.Address._assert().NotNull(); //The listening phase already ran, so the server has an address.
      _addressAnnouncers.ForEach(announcer => announcer.AnnounceEndpointAddress(Id, address));
      return Task.CompletedTask;
   }

   async Task StartSendingAsync()
   {
      State.Assert(!_isSending);
      this.Log().Info($"Endpoint '{_configuration.Name}' ({Id}) starting to send");
      _isSending = true;

      //The router converges on the registry's membership - minus the endpoint's own announced address: routes lead only to
      //other endpoints, since the roster serves in-roster tommands inline and the endpoint's own tevent subscriptions by
      //in-boundary participation. The endpoint's own listening phase already ran: the transport server's address exists here,
      //and so does every durable storage the exactly-once tier initialized - which is what lets the connections' exactly-once
      //streams load their recovery backlogs when delivery starts.
      await _router.StartMaintainingConnectionsAsync(_endpointRegistry, _transportServer.Address._assert().NotNull()).caf();
      _router.StartDelivery();
   }

   async Task StopSendingAsync()
   {
      if(!_isSending) return;
      this.Log().Info($"Endpoint '{_configuration.Name}' ({Id}) stopping sending");
      _isSending = false;
      await _router.StopDeliveryAsync().caf();
      await StopTheDurableVerticalAsync().caf();
   }

   Task RetractAddressAsync()
   {
      if(!_hasAnnounced) return Task.CompletedTask;
      this.Log().Info($"Endpoint '{_configuration.Name}' ({Id}) retracting address");
      _hasAnnounced = false;
      _addressAnnouncers.ForEach(announcer => announcer.RetractEndpointAddress(Id));
      return Task.CompletedTask;
   }

   ///<summary>Stops the listening phase alone — the router stops and the transport server stops accepting — while the address<br/>
   /// stays announced, so to its peers the endpoint is down. For a specification observing delivery waiting out a peer's<br/>
   /// downtime; an application stops the whole endpoint with <see cref="StopAsync"/>.</summary>
   public async Task StopListeningAsync()
   {
      if(!_isListening) return;
      this.Log().Info($"Endpoint '{_configuration.Name}' ({Id}) stopping listening");
      _isListening = false;
      RequestHandlers.CloseRemoteAdmission();
      await RequestHandlers.AwaitRemoteExecutionsAsync().caf();
      _router.Stop();
      await RequestHandlers.EndTransportRepliesAsync().caf();
      await _transportServer.StopAsync().caf();
   }

   public async Task AwaitReadinessAsync(ReadinessTypes readinessTypes, TimeSpan? patience = null)
   {
      ThrowIfDisposed();
      //Asserted rather than waited for: readiness measures the world outside the endpoint, and an endpoint that has not
      //started cannot see that world - its router discovers nothing before the sending phase - so awaiting readiness on it
      //would time out with a message blaming the deployment for what is a startup-ordering mistake here.
      State.Assert(IsRunning, () => "Readiness is awaited on a started endpoint: start the endpoint (or the host that owns it) first.");
      await _handlerAvailability.AwaitHandlersForAsync(readinessTypes, patience).caf();
   }

   ///<summary>The exactly-once tier registers the endpoint in the domain database's endpoint catalog and claims its process<br/>
   /// lock — the first act of starting to listen, before anything else touches the database. The best-effort endpoint has no<br/>
   /// database, so the base does nothing.</summary>
   private protected virtual Task ClaimTheProcessLockAsync() => Task.CompletedTask;

   ///<summary>The exactly-once tier releases its process lock as the last act of stopping — after the observation drain,<br/>
   /// once nothing in this process writes to the domain database anymore. The best-effort endpoint has no database, so the<br/>
   /// base does nothing.</summary>
   private protected virtual Task ReleaseTheProcessLockAsync() => Task.CompletedTask;

   ///<summary>Starts the exactly-once tier's durable vertical in the listening phase — the best-effort endpoint has none, so the base does nothing.</summary>
   private protected virtual Task StartTheDurableVerticalAsync() => Task.CompletedTask;

   ///<summary>Stops the exactly-once tier's durable vertical when sending stops — the best-effort endpoint has none, so the base does nothing.</summary>
   private protected virtual Task StopTheDurableVerticalAsync() => Task.CompletedTask;

   ///<summary>Drains the exactly-once inbox before teardown: waits for every already-received tessage to finish handling so the<br/>
   /// endpoint tears down with empty queues, then stops its handling. A tessage waiting to be tried again, and those behind it,<br/>
   /// are left for the recovery scan at the next start. The best-effort endpoint has no inbox, so the base does nothing.</summary>
   ///<param name="cancellationToken">The stop's token: it ends the wait, cancelling the tries still running.</param>
   private protected virtual Task DrainTheInboxAsync(CancellationToken cancellationToken) => Task.CompletedTask;

   ///<summary>Stops the exactly-once inbox's handling the moment the stop's token is cancelled, in whichever phase the stop then<br/>
   /// is. The best-effort endpoint has no inbox, so the base registers nothing.</summary>
   private protected virtual CancellationTokenRegistration StopHandlingInTheInboxWhenCancelled(CancellationToken cancellationToken) => default;

   public async Task StopAsync(CancellationToken cancellationToken = default)
   {
      //Not the stop's token: cancelling it lets go of what the inbox runs, and never abandons the stop itself.
      await _lifecycleGate.WaitAsync(CancellationToken.None).caf();
      try
      {
         if(!_hasStopped) await RunTheStoppingPhasesAsync(cancellationToken).caf();
      }
      finally
      {
         _lifecycleGate.Release();
      }

      await Stopped.caf();
   }

   ///<summary>Stops the endpoint at once on the first fatal failure reported (<see cref="FatalFailures"/>): the stopping phases<br/>
   /// with a token already cancelled, so the inbox handles nothing more and the tries still running are cancelled, after which<br/>
   /// <see cref="Stopped"/> faults with the failure. Ends without stopping anything when the endpoint is disposed with no<br/>
   /// fatal failure reported.</summary>
   async Task StopOnTheFirstFatalFailureAsync()
   {
      if(await Task.WhenAny(_fatalFailures.FirstReported, _disposed.Task).caf() == _disposed.Task) return;
      await _lifecycleGate.WaitAsync().caf();
      try
      {
         //A stop that already ran surfaced the failure in Stopped, or disposal throws it, if it was reported after.
         if(_hasStopped) return;
         this.Log().Critical($"Endpoint '{_configuration.Name}' ({Id}) stopping on a fatal failure");
         await RunTheStoppingPhasesAsync(new CancellationToken(canceled: true)).caf();
      }
      finally
      {
         _lifecycleGate.Release();
      }
   }

   ///<summary>Runs the stopping phases in the reverse order of <see cref="StartAsync"/>, then completes <see cref="Stopped"/>.<br/>
   /// Called holding the lifecycle gate.</summary>
   ///<param name="cancellationToken">The stop's token: cancelling it lets go of what the inbox runs, and ends its drain.</param>
   async Task RunTheStoppingPhasesAsync(CancellationToken cancellationToken)
   {
      //Set before the first phase, so a stop that throws part-way is never re-run - not by a second call, and not by disposal,
      //which goes straight on to releasing resources.
      RequestHandlers.CloseRemoteAdmission();
      _hasStopped = true;
      this.Log().Info($"Endpoint '{_configuration.Name}' ({Id}) stopping");

      Exception? stoppingFailure = null;
      try
      {
         try
         {
            await StopListeningSendingAndHandlingAsync(cancellationToken).caf();
            //The administration tevents first: an observer of them may publish application tevents, which the drain below then covers.
            await ServiceLocator.Resolve<AdministrationTeventDispatcher>().StopAsync().caf();
            //Drain the observation queues while the container still serves the observers their scopes: once container disposal
            //begins, scope creation is refused, so a drain left to the container's own singleton teardown could no longer run the
            //observers. Nothing enqueues new observation work after listening stopped - except observers themselves, which the
            //drain's passes cover.
            await ServiceLocator.Resolve<TeventObservationDispatcher>().DrainAsync().caf();
         }
         finally
         {
            await RequestHandlers.CloseLoopbackAndDrainAsync().caf();
         }
         //After the drain: nothing in this process writes to the domain database anymore, so the process lock can be freed for
         //the endpoint's next process.
         await ReleaseTheProcessLockAsync().caf();
      }
#pragma warning disable CA1031 //Surfaced, not swallowed: Stopped faults with it, and stopping and disposing the endpoint throw it.
      catch(Exception exception)
#pragma warning restore CA1031
      {
         stoppingFailure = exception;
      }

      CompleteStopped(stoppingFailure);
   }

   async Task StopListeningSendingAndHandlingAsync(CancellationToken cancellationToken)
   {
      //The token lets go of what the inbox runs at once, whichever phase the stop is in: stopping the listening waits for the
      //requests in flight, and a running handler can hold one up, as by holding SQLite's one write lock that the request's
      //admission waits for.
      using var cancelCalls = cancellationToken.Register(() => _ = RequestHandlers.CancelAdmittedCallsAsync());
      var stopHandlingInTheInboxWhenCancelled = StopHandlingInTheInboxWhenCancelled(cancellationToken);
      try
      {
         await RetractAddressAsync().caf();
         await RequestHandlers.AwaitRemoteExecutionsAsync().caf();
         await StopSendingAsync().caf();
         await StopListeningAsync().caf();
         //After listening stops nothing new arrives, so the inbox drains to empty here - while the container still serves its
         //handlers their scopes - before teardown. Empty queues before teardown is the graceful-shutdown property (nothing
         //half-processed) that a rolling restart or a serialization-format change wants.
         await DrainTheInboxAsync(cancellationToken).caf();
      }
      finally
      {
         await stopHandlingInTheInboxWhenCancelled.DisposeAsync().caf();
      }
   }

   void CompleteStopped(Exception? stoppingFailure)
   {
      var fatalFailures = _fatalFailures.Reported;
      _fatalFailuresSurfacedByStopping = fatalFailures.Count;
      if(fatalFailures.Count > 0)
         _stopped.SetException(new EndpointStoppedOnFatalFailureException(_configuration, stoppingFailure is null ? fatalFailures : [..fatalFailures, stoppingFailure]));
      else if(stoppingFailure is not null)
         _stopped.SetException(stoppingFailure);
      else
         _stopped.SetResult();
   }

   public async ValueTask DisposeAsync()
   {
      if(Interlocked.Exchange(ref _disposalStarted, 1) == 1) return;
      this.Log().Info($"Endpoint '{_configuration.Name}' ({Id}) disposing");
      try
      {
         //Completes synchronously when the caller stopped the endpoint first, so the container's disposal below begins on the
         //calling thread - what a caller whose components are bound to one thread stops first for (see IEndpoint.StopAsync).
         await StopAsync().caf();
      }
      finally
      {
         //Resource release must run even when stopping throws - most easily a delivery thread that will not stop, whose 5s join
         //throws out of StopSendingAsync. Disposing the container joins the router's reconcile loop, ending the peer-registry
         //transaction a pass may hold open, and disposes every other singleton. Skipping it abandons that transaction - and its
         //connection, released only by transaction completion and held by a process-wide static pool - open until the
         //transaction-timeout backstop fires. The stopping exception still propagates once the finally completes. A caller that
         //called StopAsync itself and saw it throw still disposes the endpoint, as with any disposable, and the release runs here.
         await _container.DisposeAsync().caf();
         //The container also disposes the server it holds; server disposal is idempotent, and disposing what we hold keeps ownership legible.
         await _transportServer.DisposeAsync().caf();
         //The fatal-stop watcher ends here at the latest: it either stops nothing, or finds the endpoint stopped already.
         _disposed.SetResult();
         await _stoppingOnTheFirstFatalFailure.caf();
      }

      ThrowWhatOnlyDisposalSurfaces();
   }

   void ThrowIfDisposed()
   {
      if(Volatile.Read(ref _disposalStarted) != 0)
         throw new ObjectDisposedException(_configuration.Name, $"Endpoint '{_configuration.Name}' ({Id}) has been disposed.");
   }

   ///<summary>Throws the failures that <see cref="Stopped"/> doesn't carry: the background failures of the application's own<br/>
   /// code (<see cref="IBackgroundExceptionReporter"/>), and the fatal failures reported after the endpoint stopped.</summary>
   void ThrowWhatOnlyDisposalSurfaces()
   {
      var failures = _fatalFailures.Reported.Skip(_fatalFailuresSurfacedByStopping)
                                   .Concat(_backgroundExceptionReporter.ReportedExceptions)
                                   .ToList();
      if(failures.Count > 0)
         throw new AggregateException("Exceptions were thrown on background threads during endpoint execution.", failures);
   }
}
