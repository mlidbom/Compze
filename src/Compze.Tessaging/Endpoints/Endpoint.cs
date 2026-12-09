using System.Runtime.ExceptionServices;
using Compze.Threading;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tessaging.Endpoints.Discovery._private;
using Compze.Contracts;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Logging;
using Compze.Threading.Tasks;
using Compze.Tessaging.Endpoints.BestEffort;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Engine._private;
using Compze.Tessaging._private.HandlerAvailability;
using Compze.Tessaging.Peers._internal;
using Compze.Tessaging._private.SystemCE.ThreadingCE;
using Compze.Tessaging._private.Routing;
using Compze.Tessaging._private.Transport;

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
/// An <see cref="IEndpointHost"/> is an optional convenience starting and disposing several endpoints together; it adds
/// nothing an endpoint cannot do alone.
///</summary>
public abstract partial class Endpoint : IEndpoint
{
   readonly IDependencyInjectionContainer _container;
   readonly EndpointConfiguration _configuration;
   readonly IEndpointTransportServer _transportServer;
#pragma warning disable CA2213 // The endpoint container owns the map; the stopping attempt needs its gate without resolving during a timeout.
   readonly TransportRequestHandlerMap _requestHandlers;
#pragma warning restore CA2213
   readonly EndpointAddressAnnouncement _addressAnnouncement;
   //Null when the endpoint declares no discovery registry: it serves whatever reaches it, and its own roster serves its sends inline, but it connects to no other endpoint.
   readonly IEndpointRegistry? _endpointRegistry;
   readonly ITessagingRouter _router;
   readonly IPeerRegistry _peerRegistry;
   readonly IHandlerAvailability _handlerAvailability;
   readonly IBackgroundExceptionReporter _backgroundExceptionReporter;
   readonly FatalFailures _fatalFailures;
   readonly LocalTessagingEngine _engine;

   //Only one startup mutates the endpoint at once. Stop is requested independently, and joins a startup
   //that already passed its stop check before it runs teardown or releases the process lock.
   readonly IMonitor _stopRequests = IMonitor.New();
   readonly CancellationTokenSource _stopStarting = new();
#pragma warning disable CA2213 // The endpoint never requests AvailableWaitHandle, so the semaphore owns no OS handle. Disposing it would break concurrent and later starts and stops.
   readonly SemaphoreSlim _lifecycleGate = new(1, 1);
#pragma warning restore CA2213
   readonly TaskCompletionSource _stopped = new(TaskCreationOptions.RunContinuationsAsynchronously);
   //Stopped can report a fatal timeout while stopping still owns live scopes and the process lock.
   readonly TaskCompletionSource _stoppingFinished = new(TaskCreationOptions.RunContinuationsAsynchronously);
   ///<summary>Completes after the stopping phases have ended, including when <see cref="Stopped"/> already reported<br/>
   /// a fatal failure. Its final exception also carries any failure from subsequent cleanup.</summary>
   internal Task StoppingFinished => _stoppingFinished.Task;
   internal bool ReportedFatalFailureWithWorkStillRunning { get; private set; }
   readonly TaskCompletionSource _disposed = new(TaskCreationOptions.RunContinuationsAsynchronously);
   readonly Task _stoppingOnTheFirstFatalFailure;
   int _disposalStarted;
   //Final stop accounting includes failures during cleanup, even after an early public report. Disposal surfaces later failures.
   int _fatalFailuresSurfacedByStopping;

   bool _isListening;
   bool _isSending;
   bool _startCompleted;
   volatile Stopping? _stopping;

   private protected Endpoint(IDependencyInjectionContainer container,
                              EndpointConfiguration configuration,
                              IReadOnlyList<IEndpointAddressAnnouncer> addressAnnouncers,
                              IEndpointRegistry? endpointRegistry)
   {
      _container = container;
      _configuration = configuration;
      _addressAnnouncement = new EndpointAddressAnnouncement(configuration.Id, addressAnnouncers);
      _endpointRegistry = endpointRegistry;
      ServiceLocator = container.RootResolver;
      _requestHandlers = ServiceLocator.Resolve<TransportRequestHandlerMap>();
      _transportServer = ServiceLocator.Resolve<IEndpointTransportServer>();
      _router = ServiceLocator.Resolve<ITessagingRouter>();
      _peerRegistry = ServiceLocator.Resolve<IPeerRegistry>();
      _handlerAvailability = ServiceLocator.Resolve<IHandlerAvailability>();
      _backgroundExceptionReporter = ServiceLocator.Resolve<IBackgroundExceptionReporter>();
      _fatalFailures = ServiceLocator.Resolve<FatalFailures>();
      _engine = ServiceLocator.Resolve<LocalTessagingEngine>();
      _stoppingOnTheFirstFatalFailure = StopOnTheFirstFatalFailureAsync();
   }

   ///<summary>The endpoint's stable identity: addresses are per-instance and change across restarts; the <see cref="EndpointId"/> never does.</summary>
   internal EndpointId Id => _configuration.Id;

   ///<summary>The name the endpoint's declaration gives it, which its log lines and failures name it by.</summary>
   internal string Name => _configuration.Name;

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

   public async Task StartAsync(CancellationToken cancellationToken = default)
   {
      Task? stopping;
      try
      {
         stopping = await RunTheStartPhasesUnlessStoppingAsync(cancellationToken).caf();
      }
      catch(OperationCanceledException cancellation) when(cancellationToken.IsCancellationRequested)
      {
         //A cancelled start leaves no half-started endpoint: it stops the endpoint, as a forced stop does, which releases what
         //the start acquired - the process lock last - before the start reports its cancellation.
         this.Log().Info($"Endpoint '{_configuration.Name}' ({Id}) stopping: its start was cancelled");
         await StopAsync(cancellationToken).caf();
         throw new OperationCanceledException($"The start of endpoint '{_configuration.Name}' ({Id}) was cancelled, and the endpoint has stopped.", cancellation, cancellationToken);
      }
      catch(Exception failure) when(AnUnfinishedStartHoldsTheEndpoint)
      {
         //A failed start unwinds as a cancelled one does, so that the endpoint's next process can claim it at once.
         this.Log().Info($"Endpoint '{_configuration.Name}' ({Id}) stopping: its start failed");
         await StopAfterAFailedStartAsync(failure, cancellationToken).caf();
         throw;
      }

      if(stopping == null) return;
      //Surface a fatal or timed-out stop without holding the gate another caller needs to force that stop.
      await stopping.caf();
      State.Assert(false, () => $"Endpoint '{_configuration.Name}' ({Id}) has stopped, and a stopped endpoint never starts again: build a new endpoint from its declaration instead.");
   }

   ///<summary>True when a start has claimed the endpoint - an exactly-once endpoint's process lock - and has not completed,<br/>
   /// while no stop has been requested: nothing but that start then unwinds what it acquired.</summary>
   bool AnUnfinishedStartHoldsTheEndpoint => _isListening && !_startCompleted && _stopping == null;

   ///<summary>Stops the endpoint whose start failed with <paramref name="failure"/>, gracefully unless<br/>
   /// <paramref name="cancellationToken"/> is cancelled. When the stop fails too, throws both failures.</summary>
   async Task StopAfterAFailedStartAsync(Exception failure, CancellationToken cancellationToken)
   {
      try
      {
         await StopAsync(cancellationToken).caf();
      }
      catch(Exception stopFailure)
      {
         throw new AggregateException($"The start of endpoint '{_configuration.Name}' ({Id}) failed, and so did the stop that followed it.", failure, stopFailure);
      }
   }

   ///<summary>Runs the start's phases in order, holding the lifecycle gate, and returns null once they have all run. When a stop<br/>
   /// was requested before this start could begin, runs none and returns that stop's attempt instead.</summary>
   ///<param name="cancellationToken">The starting caller's token. A stop requested meanwhile interrupts the phases too.</param>
   async Task<Task?> RunTheStartPhasesUnlessStoppingAsync(CancellationToken cancellationToken)
   {
      await _lifecycleGate.WaitAsync(cancellationToken).caf();
      try
      {
         ThrowIfDisposed();
         if(_stopping?.Attempt is {} stopping) return stopping;

         using var cancelledOrStopRequested = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _stopStarting.Token);
         await StartListeningAsync(cancelledOrStopRequested.Token).caf();
         await AnnounceAddressAsync(cancelledOrStopRequested.Token).caf();
         await StartSendingAsync(cancelledOrStopRequested.Token).caf();
         _startCompleted = true;
         return null;
      }
      finally { _lifecycleGate.Release(); }
   }

   async Task StartListeningAsync(CancellationToken cancellationToken)
   {
      State.Assert(!_isListening);
      //refactor: Every lifecycle step of every endpoint, here and in the other start and stop phases, is logged at Information,
      //   which a console logger shows by default: a process hosting a few endpoints prints a dozen lines at each start and stop.
      //   Debug would suit steps that go as planned. (website-and-docs, 2026-11-24)
      this.Log().Info($"Endpoint '{_configuration.Name}' ({Id}) starting to listen");

      //Whether this process may run the endpoint at all is decided before the endpoint touches anything else: a refused claim
      //throws out of here with the endpoint still fully un-started, so its teardown has nothing to unwind. The claim itself
      //takes no token: once it has begun, it either holds the lock, which the stop releases, or holds nothing.
      cancellationToken.ThrowIfCancellationRequested();
      await ClaimTheProcessLockAsync().caf();
      _isListening = true;

      cancellationToken.ThrowIfCancellationRequested();
      await _peerRegistry.StartAsync(cancellationToken).caf();
      await StartTheDurableVerticalAsync(cancellationToken).caf();
      cancellationToken.ThrowIfCancellationRequested();
      await _transportServer.StartAsync().caf();
   }

   Task AnnounceAddressAsync(CancellationToken cancellationToken)
   {
      State.Assert(_isListening);
      cancellationToken.ThrowIfCancellationRequested();
      this.Log().Info($"Endpoint '{_configuration.Name}' ({Id}) announcing address");
      _addressAnnouncement.Announce(_transportServer.Address._assert().NotNull()); //The listening phase already ran, so the server has an address.
      return Task.CompletedTask;
   }

   async Task StartSendingAsync(CancellationToken cancellationToken)
   {
      State.Assert(!_isSending);
      this.Log().Info($"Endpoint '{_configuration.Name}' ({Id}) starting to send");
      _isSending = true;

      //The router converges on the registry's membership - minus the endpoint's own announced address: routes lead only to
      //other endpoints, since the roster serves in-roster tommands inline and the endpoint's own tevent subscriptions by
      //in-boundary participation. The endpoint's own listening phase already ran: the transport server's address exists here,
      //and so does every durable storage the exactly-once tier initialized - which is what lets the connections' exactly-once
      //streams load their recovery backlogs when delivery starts.
      await _router.StartMaintainingConnectionsAsync(_endpointRegistry, _transportServer.Address._assert().NotNull(), _addressAnnouncement, cancellationToken).caf();
      _router.StartDelivery();
   }

   async Task StopSendingAsync(Action<string> reportStopPhase)
   {
      if(!_isSending) return;
      this.Log().Info($"Endpoint '{_configuration.Name}' ({Id}) stopping sending");
      _isSending = false;
      await _router.StopDeliveryAsync(reportStopPhase).caf();
      reportStopPhase("stopping its outbox");
      await StopTheDurableVerticalAsync().caf();
   }

   Task RetractAddressAsync(Action<string> reportStopPhase)
   {
      if(!_addressAnnouncement.IsAnnounced) return Task.CompletedTask;
      this.Log().Info($"Endpoint '{_configuration.Name}' ({Id}) retracting address");
      _addressAnnouncement.Retract(reportStopPhase);
      return Task.CompletedTask;
   }

   ///<summary>Stops the listening phase alone — the router stops and the transport server stops accepting — while the address<br/>
   /// stays announced, so to its peers the endpoint is down. For a specification observing delivery waiting out a peer's<br/>
   /// downtime; an application stops the whole endpoint with <see cref="StopAsync"/>.</summary>
   internal async Task StopListeningAsync()
   {
      if(!_isListening) return;
      this.Log().Info($"Endpoint '{_configuration.Name}' ({Id}) stopping listening");
      _isListening = false;
      _requestHandlers.CloseRemoteAdmission();
      await _requestHandlers.AwaitRemoteExecutionsAsync().caf();
      _router.Stop();
      await _transportServer.StopAsync().caf();
   }

#pragma warning disable CA1068 // Magnus, topic 70 (2026-12-02): callers pass the optional patience more rarely than the cancellation token.
   public async Task AwaitReadinessAsync(ReadinessTypes readinessTypes, CancellationToken cancellationToken = default, TimeSpan? patience = null)
#pragma warning restore CA1068
   {
      ThrowIfDisposed();
      //Asserted rather than waited for: readiness measures the world outside the endpoint, and an endpoint that has not
      //started cannot see that world - its router discovers nothing before the sending phase - so awaiting readiness on it
      //would time out with a message blaming the deployment for what is a startup-ordering mistake here.
      State.Assert(IsRunning, () => "Readiness is awaited on a started endpoint: start the endpoint (or the host that owns it) first.");
      await _handlerAvailability.AwaitHandlersForAsync(readinessTypes, patience, cancellationToken).caf();
   }

   ///<summary>The exactly-once tier registers the endpoint in the domain database's endpoint catalog and claims its process<br/>
   /// lock — the first act of starting to listen, before anything else touches the database. The best-effort endpoint has no<br/>
   /// database, so the base does nothing.</summary>
   private protected virtual Task ClaimTheProcessLockAsync() => Task.CompletedTask;

   ///<summary>The exactly-once tier releases its process lock as the last act of stopping — after the observation drain,<br/>
   /// once nothing in this process writes to the domain database anymore, telling <paramref name="reportStopPhase"/> of each<br/>
   /// step. The best-effort endpoint has no database, so the base does nothing.</summary>
   private protected virtual Task FinishProcessOwnershipAsync(bool writersJoined, Action<string> reportStopPhase) => Task.CompletedTask;

   ///<summary>Starts the exactly-once tier's durable vertical in the listening phase — the best-effort endpoint has none, so the base does nothing.</summary>
   private protected virtual Task StartTheDurableVerticalAsync(CancellationToken cancellationToken) => Task.CompletedTask;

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
      _engine.AssertCanBeStoppedFrom(UnitOfWorkId.OfTheAmbientTransaction(), $"{nameof(IEndpoint)}.{nameof(IEndpoint.StopAsync)}", $"endpoint '{_configuration.Name}' ({Id})");
      await StartOrJoinTheStopAsync(StopStarter.ACallOfStopAsync, cancellationToken).caf();
   }

   ///<summary>Stops the endpoint as disposal does, the endpoint's own or its host's: a stop this starts is disposal's, so<br/>
   /// disposal throws what that stop fails on (<see cref="ThrowWhatDisposalFailedOn"/>).</summary>
   internal Task StopForDisposalAsync() => StartOrJoinTheStopAsync(StopStarter.Disposal, CancellationToken.None);

   ///<summary>True once the endpoint has stopped on a fatal failure of its own machinery, which started its stop: no call reports<br/>
   /// what it stopped on, only <see cref="Stopped"/> does.</summary>
   internal bool StoppedOnItsOwnFatalFailure => _stopping?.StartedBy == StopStarter.ItsOwnFatalFailure && _stopped.Task.IsFaulted;

   ///<summary>Starts the endpoint's one stop, recording what started it, unless it was already started, then awaits it.<br/>
   /// Cancelling <paramref name="cancellationToken"/> forces the stop.</summary>
   async Task StartOrJoinTheStopAsync(StopStarter starter, CancellationToken cancellationToken)
   {
      var stopping = _stopRequests.Locked(() =>
      {
         if(_stopping != null) return _stopping;
         _requestHandlers.CloseRemoteAdmission();
         _stopping = new Stopping(this, starter);
         _stopping.Start();
         return _stopping;
      });
      var force = cancellationToken.Register(stopping.Force);
      try { await stopping.Attempt.caf(); }
      finally { await force.DisposeAsync().caf(); }
   }

   async Task StopOnTheFirstFatalFailureAsync()
   {
      if(await Task.WhenAny(_fatalFailures.FirstReported, _disposed.Task).caf() == _disposed.Task) return;
      this.Log().Critical($"Endpoint '{_configuration.Name}' ({Id}) stopping on a fatal failure");
      await StartOrJoinTheStopAsync(StopStarter.ItsOwnFatalFailure, new CancellationToken(canceled: true)).caf(ConfigureAwaitOptions.SuppressThrowing);
   }

   private protected virtual string DescribeProcessLock(IReadOnlyList<Exception> reportedFailures) => "This endpoint has no process lock.";

   void ReportFatalFailureWithWorkStillRunning(string phase, TimeoutException timeout)
   {
      var failures = _fatalFailures.Reported;
      ReportedFatalFailureWithWorkStillRunning = true;
      _stopped.SetException(new EndpointStoppedOnFatalFailureException(
         $"Endpoint '{_configuration.Name}' ({Id}) has a fatal failure. Work is still running ({phase}). {DescribeProcessLock(failures)}",
         [..failures, timeout]));
   }

   void CompleteStopped(Exception? stoppingFailure)
   {
      var fatalFailures = _fatalFailures.Reported;
      _fatalFailuresSurfacedByStopping = fatalFailures.Count;
      var failure = fatalFailures.Count == 0 ? stoppingFailure : new EndpointStoppedOnFatalFailureException(
         _configuration, stoppingFailure is null ? fatalFailures : [..fatalFailures, stoppingFailure]);
      if(failure != null)
      {
         _stoppingFinished.SetException(failure);
         _stopped.TrySetException(failure);
      }
      else
      {
         _stoppingFinished.SetResult();
         _stopped.SetResult();
      }
   }

   public async ValueTask DisposeAsync()
   {
      if(Volatile.Read(ref _disposalStarted) != 0)
      {
         await _disposed.Task.caf();
         return;
      }
      this.Log().Info($"Endpoint '{_configuration.Name}' ({Id}) disposing");
      //Completes synchronously when the caller stopped the endpoint first, so the container's disposal below begins on the
      //calling thread - what a caller whose components are bound to one thread stops first for (see IEndpoint.StopAsync).
      var stopping = StopForDisposalAsync();
      await stopping.caf(ConfigureAwaitOptions.SuppressThrowing);
      if(!_stoppingFinished.Task.IsCompleted)
      {
         //A bounded stop attempt can end before its work, and fails then. A later disposal can release the container on
         //the caller's owning thread once the endpoint really stopped.
         await stopping.caf();
         return;
      }

      var releasing = ReleaseResourcesOnceAsync().AsTask();
      await releasing.caf(ConfigureAwaitOptions.SuppressThrowing);
      ThrowWhatDisposalFailedOn(releasing);
   }

   async ValueTask ReleaseResourcesOnceAsync()
   {
      if(Interlocked.Exchange(ref _disposalStarted, 1) != 0)
      {
         await _disposed.Task.caf();
         return;
      }

      try
      {
         //The container disposes the transport server with the other components it created. The stopping phases have stopped
         //the server, so disposing it touches none of those, such as the request handler map the server served.
         await _container.DisposeAsync().caf();
      }
      finally
      {
         _stopStarting.Dispose();
         _disposed.TrySetResult();
         await _stoppingOnTheFirstFatalFailure.caf();
      }
   }

   internal bool WaitingAfterStopTimeout => _stopping?.WaitingAfterTimeout == true;

   void ThrowIfDisposed()
   {
      if(Volatile.Read(ref _disposalStarted) != 0)
         throw new ObjectDisposedException(_configuration.Name, $"Endpoint '{_configuration.Name}' ({Id}) has been disposed.");
   }

   ///<summary>Throws every failure the endpoint's disposal met that no other call reports, so that none hides another: what its<br/>
   /// stop failed on (<see cref="WhatOnlyDisposalReportsOfTheStop"/>), then the failure releasing its resources,<br/>
   /// <paramref name="releasing"/>'s, then the failures only disposal surfaces (<see cref="WhatOnlyDisposalSurfaces"/>). One failure<br/>
   /// is thrown as it is.</summary>
   void ThrowWhatDisposalFailedOn(Task releasing)
   {
      List<Exception> failures = [..WhatOnlyDisposalReportsOfTheStop(), ..FailuresOf(releasing)];
      if(WhatOnlyDisposalSurfaces() is {} onlyDisposalSurfaces) failures.Add(onlyDisposalSurfaces);
      if(failures.Count == 1) ExceptionDispatchInfo.Throw(failures[0]);
      if(failures.Count > 1)
         throw new AggregateException($"Endpoint '{_configuration.Name}' ({Id}) was disposed with several failures. Of what its stop failed on that no other call reported, the failure releasing its resources and the failures on background threads, these are the ones that occurred, in that order.", failures);

      static IEnumerable<Exception> FailuresOf(Task task) => task.IsCanceled ? [new TaskCanceledException(task)] : task.Exception?.InnerExceptions ?? [];
   }

   ///<summary>What disposal throws of the failure the stop ended on (<see cref="StoppingFinished"/>). All of it when disposal started<br/>
   /// the stop. Otherwise the call that started it reported it, or <see cref="Stopped"/> did, for a fatal failure the endpoint stopped<br/>
   /// on by itself: disposal then throws only what the stop failed on after <see cref="Stopped"/> reported a fatal failure while<br/>
   /// work was still running, which nothing else reports.</summary>
   IEnumerable<Exception> WhatOnlyDisposalReportsOfTheStop()
   {
      if(_stopping._assert().NotNull().StartedBy == StopStarter.Disposal) return _stoppingFinished.Task.Exception?.InnerExceptions ?? [];
      if(!ReportedFatalFailureWithWorkStillRunning) return [];
      return [..FailuresIn(_stoppingFinished.Task).Except(FailuresIn(_stopped.Task))];

      static IEnumerable<Exception> FailuresIn(Task task) => task.Exception?.Flatten().InnerExceptions ?? [];
   }

   ///<summary>The failures that <see cref="StoppingFinished"/> does not carry: the background failures of the application's own<br/>
   /// code (<see cref="IBackgroundExceptionReporter"/>), and the fatal failures reported after the endpoint stopped. Null when there<br/>
   /// are none.</summary>
   AggregateException? WhatOnlyDisposalSurfaces()
   {
      var failures = _fatalFailures.Reported.Skip(_fatalFailuresSurfacedByStopping)
                                   .Concat(_backgroundExceptionReporter.ReportedExceptions)
                                   .ToList();
      return failures.Count > 0 ? new AggregateException("Exceptions were thrown on background threads during endpoint execution.", failures) : null;
   }
}
