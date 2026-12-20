using Compze.Internals.UnitOfWork;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tessaging.Endpoints.Discovery._private;
using Compze.Contracts;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Logging;
using Compze.Internals.TransactionsBX;
using Compze.Threading;
using Compze.Threading.Tasks;
using Compze.Tessaging.Endpoints.BestEffort;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Endpoints._private;
using Compze.Tessaging.Engine._private;
using Compze.Tessaging._private.EndpointCatalog;
using Compze.Tessaging._private.HandlerAvailability;
using Compze.Tessaging.Peers._internal;
using Compze.Tessaging._private.SystemBX.ThreadingBX;
using Compze.Tessaging._private.Routing;
using Compze.Tessaging._private.Transport;
using Compze.UnitOfWork;

namespace Compze.Tessaging.Endpoints;

///<summary>
/// An endpoint: a LocalTessagingEngine given identity and a wire — an <see cref="EndpointId"/> (stable identity across
/// restarts), one transport server with one address, discovery and announcement, the router, its known peers, and the TessageBus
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
#pragma warning disable CA2213 // The endpoint's container created its engine, and disposes it with the other components it created.
   readonly LocalTessagingEngine _engine;
#pragma warning restore CA2213

   //Only one startup mutates the endpoint at once. Stop is requested independently, and joins a startup
   //that already passed its stop check before it runs teardown or releases the process lock.
   readonly CancellationTokenSource _stopStarting = new();
#pragma warning disable CA2213 // The endpoint never requests AvailableWaitHandle, so the semaphore owns no OS handle. Disposing it would break concurrent and later starts and stops.
   readonly SemaphoreSlim _lifecycleGate = new(1, 1);
#pragma warning restore CA2213
   ///<summary>Completes after the stopping phases have ended, including when <see cref="Stopped"/> already reported<br/>
   /// a fatal failure. Its final exception also carries any failure from subsequent cleanup.</summary>
   internal Task StoppingFinished => _engine.StoppingFinished;
   internal bool ReportedFatalFailureWithWorkStillRunning => _engine.ReportedFatalFailureWithWorkStillRunning;
   TaskCompletionSource? _disposal;
   readonly TaskCompletionSource _containerDisposed = new(TaskCreationOptions.RunContinuationsAsynchronously);
   int _containerDisposalStarted;

   bool _isListening;
   bool _isSending;
   bool _startCompleted;
   ///<summary>Orders the start's completion against a hand-over that another process's request begins: see<br/>
   /// <see cref="CompleteTheStartUnlessAHandOverHasBegun"/> and <see cref="HandOverAtOnceIfStillStarting"/>.</summary>
   readonly IMonitor _theStartsCompletion = IMonitor.New();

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
      _engine = ServiceLocator.Resolve<LocalTessagingEngine>();
      _engine.AttachTheWire(new Wire(this));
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
         return _engine.Stopped;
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
         await _engine.StartOrJoinTheStopAsync(LocalTessagingEngine.StopStarter.ACallOfStopAsync, cancellationToken).caf();
         throw new OperationCanceledException($"The start of endpoint '{_configuration.Name}' ({Id}) was cancelled, and the endpoint has stopped.", cancellation, cancellationToken);
      }
      catch(OperationCanceledException interruption) when(_engine.HasAHandOverBegun)
      {
         throw new EndpointHandedOverDuringItsStartException(_configuration, interruption);
      }
      catch(OperationCanceledException) when(_engine.HasAFatalStopBegun)
      {
         throw new EndpointStoppedOnAFatalFailureDuringItsStartException(_configuration, await WhatTheFatalStopStoppedTheEndpointOnAsync().caf());
      }
      catch(Exception failure) when(AnUnfinishedStartHoldsTheEndpoint)
      {
         //A failed start unwinds as a cancelled one does: what it started stops, and the endpoint's disposal releases the rest.
         this.Log().Info($"Endpoint '{_configuration.Name}' ({Id}) stopping: its start failed");
         await StopAfterAFailedStartAsync(failure, cancellationToken).caf();
         throw;
      }

      if(stopping == null) return;
      //Surface a fatal or timed-out stop without holding the gate another caller needs to force that stop.
      await stopping.caf();
      State.Assert(false, $"Endpoint '{_configuration.Name}' ({Id}) has stopped, and a stopped endpoint never starts again: build a new endpoint from its declaration instead.");
   }

   ///<summary>True when a start has claimed the endpoint - an exactly-once endpoint's process lock - and has not completed,<br/>
   /// while no stop has been requested: nothing but that start then unwinds what it acquired.</summary>
   bool AnUnfinishedStartHoldsTheEndpoint => _isListening && !_startCompleted && !_engine.HasAStopBegun;

   ///<summary>What <see cref="Stopped"/> faults with, once the stop that a fatal failure of the endpoint began has ended: it faults<br/>
   /// whenever a fatal failure stopped the endpoint. A fatal stop is forced, so it faults within its final join, five seconds, at most.</summary>
   async Task<Exception> WhatTheFatalStopStoppedTheEndpointOnAsync()
   {
      await Stopped.caf(ConfigureAwaitOptions.SuppressThrowing);
      return Stopped.Exception._assert().NotNull().InnerException._assert().NotNull();
   }

   ///<summary>Stops the endpoint whose start failed with <paramref name="failure"/>, gracefully unless<br/>
   /// <paramref name="cancellationToken"/> is cancelled. When the stop fails too, throws both failures.</summary>
   async Task StopAfterAFailedStartAsync(Exception failure, CancellationToken cancellationToken)
   {
      try
      {
         await _engine.StartOrJoinTheStopAsync(LocalTessagingEngine.StopStarter.ACallOfStopAsync, cancellationToken).caf();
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
         if(_engine.AttemptOfTheStopBegun is {} stopping) return stopping;

         using var cancelledOrStopRequested = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _stopStarting.Token);
         await StartListeningAsync(cancelledOrStopRequested.Token).caf();
         await AnnounceAddressAsync(cancelledOrStopRequested.Token).caf();
         await StartSendingAsync(cancelledOrStopRequested.Token).caf();
         CompleteTheStartUnlessAHandOverHasBegun();
         return null;
      }
      finally { _lifecycleGate.Release(); }
   }

   ///<summary>Completes the start, unless another process's request began a hand-over while it ran (<see cref="HandOverAtOnceIfStillStarting"/>):<br/>
   /// then throws the <see cref="OperationCanceledException"/> of a start the hand-over interrupted. So once a start has completed, the<br/>
   /// endpoint runs its work when requested to hand over before any hand-over, and the application never begins work through an endpoint that a<br/>
   /// hand-over then stops without that work.</summary>
   void CompleteTheStartUnlessAHandOverHasBegun() => _theStartsCompletion.Locked(() =>
   {
      if(_engine.HasAHandOverBegun) throw new OperationCanceledException($"The start of endpoint '{_configuration.Name}' ({Id}) was interrupted as it completed: another process requested the endpoint.");
      _startCompleted = true;
   });

   async Task StartListeningAsync(CancellationToken cancellationToken)
   {
      State.Assert(!_isListening);
      //refactor: Every lifecycle step of every endpoint, here and in the other start and stop phases, is logged at Information,
      //   which a console logger shows by default: a process hosting a few endpoints prints a dozen lines at each start and stop.
      //   Debug would suit steps that go as planned. (website-and-docs, 2026-11-24)
      this.Log().Info($"Endpoint '{_configuration.Name}' ({Id}) starting to listen");

      //Whether this process may run the endpoint at all is decided before the endpoint touches anything else: a refused claim
      //throws out of here with the endpoint still fully un-started, so its teardown has nothing to unwind. However the claim
      //ends, cancelled included, it either holds the lock, which the stop releases, or holds nothing.
      cancellationToken.ThrowIfCancellationRequested();
      await ClaimTheProcessLockAsync(cancellationToken).caf();
      _isListening = true;

      cancellationToken.ThrowIfCancellationRequested();
      await _peerRegistry.StartAsync(cancellationToken).caf();
      await StartTheDurableVerticalAsync(cancellationToken).caf();
      //Once the endpoint knows the peers it has met and its storage is ready, what the work publishes or sends is delivered as from any
      //unit of work. Before the endpoint handles anything, its handlers find what that work readied, such as a store's first load.
      await RunTheWorkWhenClaimedAsync(cancellationToken).caf();
      StartHandling();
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
   public async Task AwaitReadinessAsync(ReadinessTypes readinessTypes, CancellationToken cancellationToken = default, TimeSpan? timeout = null)
#pragma warning restore CA1068
   {
      ThrowIfDisposed();
      //Asserted rather than waited for: readiness measures the world outside the endpoint, and an endpoint that has not
      //started cannot see that world - its router discovers nothing before the sending phase - so awaiting readiness on it
      //would time out with a message blaming the deployment for what is a startup-ordering mistake here.
      State.Assert(IsRunning, () => "Readiness is awaited on a started endpoint: start the endpoint (or the host that owns it) first.");
      await _handlerAvailability.AwaitHandlersForAsync(readinessTypes, timeout, cancellationToken).caf();
   }

   ///<summary>The exactly-once tier registers the endpoint in the domain database's endpoint catalog and claims its process<br/>
   /// lock — the first act of starting to listen, before anything else touches the database. The best-effort endpoint has no<br/>
   /// database, so the base does nothing.</summary>
   ///<param name="cancellationToken">The start's: it cancels a claim that waits for another process to hand the endpoint over.</param>
   private protected virtual Task ClaimTheProcessLockAsync(CancellationToken cancellationToken) => Task.CompletedTask;

   ///<summary>The exactly-once tier runs the work its declaration gives to run once the endpoint is claimed: once its peer registry has<br/>
   /// loaded the peers it has discovered and its durable vertical is ready, and before its inbox handles anything or it listens. The best-effort<br/>
   /// endpoint claims nothing, so the base does nothing.</summary>
   private protected virtual Task RunTheWorkWhenClaimedAsync(CancellationToken cancellationToken) => Task.CompletedTask;

   ///<summary>The exactly-once tier's inbox starts handling, once the work run when the endpoint is claimed has run. The best-effort<br/>
   /// endpoint has no inbox, so the base does nothing.</summary>
   private protected virtual void StartHandling() {}

   ///<summary>The exactly-once tier stops watching for another process requesting the endpoint, as a stop's first act once the endpoint's<br/>
   /// start has left it, and waits for the work it runs when requested to hand over, if that runs, to end: <paramref name="stop"/> forcing<br/>
   /// itself cancels that work, and retains what it failed on. The best-effort endpoint has no process lock to request, so the base does nothing.</summary>
   private protected virtual Task StopWatchingForAnAskAsync(LocalTessagingEngine.Stopping stop) => Task.CompletedTask;

   ///<summary>The exactly-once tier settles its process ownership as the last act of stopping — after the observation drain: it<br/>
   /// joins the writers that remain, reporting each step to <paramref name="reportStopPhase"/>, and, if <paramref name="writersJoined"/><br/>
   /// and they join, leaves its process lock to be released once its container is disposed (<see cref="ReleaseTheProcessLockAsync"/>).<br/>
   /// The best-effort endpoint has no database, so the base does nothing.</summary>
   private protected virtual Task FinishProcessOwnershipAsync(bool writersJoined, Action<string> reportStopPhase) => Task.CompletedTask;

   ///<summary>The exactly-once tier hands the endpoint over, once the phases of a stop that hands it over have ended: it disposes the<br/>
   /// endpoint's container, which releases its process lock last, unless those phases retained the lock. The best-effort endpoint has no<br/>
   /// process lock to hand over, so the base does nothing.</summary>
   private protected virtual Task HandOverAsync(Action<string> reportStopPhase) => Task.CompletedTask;

   ///<summary>The exactly-once tier releases its process lock, once the endpoint's container is disposed, reporting to <paramref name="reportStep"/>,<br/>
   /// unless its stop retained the lock, as when the writers it joins didn't join. Nothing in this process then writes to its domain<br/>
   /// database, nor holds what the container held, such as a memory image state store's tables, so the process that claims the<br/>
   /// endpoint next finds all of it free. The best-effort endpoint has no process lock, so the base does nothing.</summary>
   private protected virtual Task ReleaseTheProcessLockAsync(Action<string> reportStep) => Task.CompletedTask;

   ///<summary>Starts the stop that hands the endpoint over to the process that requested it, unless a stop has begun: the process that<br/>
   /// requested it then gets the endpoint once that stop has ended and the endpoint is disposed, as after any stop. Doesn't wait for the stop:<br/>
   /// <see cref="Stopped"/> reports it.</summary>
   private protected void StartTheStopToHandOver() => _ = StopToHandOverAsync();

   ///<summary>Starts the stop that hands the endpoint over (<see cref="StartTheStopToHandOver"/>) at once, if the endpoint's start hasn't<br/>
   /// completed, and returns true: a request during the start interrupts it, and the start throws, saying so, before the application could<br/>
   /// begin any work through the endpoint. Returns false once the start has completed: the application may then run work through the<br/>
   /// endpoint, which the work the endpoint runs when requested to hand over stops before the stop begins.</summary>
   private protected bool HandOverAtOnceIfStillStarting() => _theStartsCompletion.Locked(() =>
   {
      if(_startCompleted) return false;
      StartTheStopToHandOver();
      return true;
   });

   async Task StopToHandOverAsync() =>
      await _engine.StartOrJoinTheStopAsync(LocalTessagingEngine.StopStarter.AHandOver, CancellationToken.None).caf(ConfigureAwaitOptions.SuppressThrowing);

   ///<summary>Starts the exactly-once tier's durable vertical in the listening phase — the best-effort endpoint has none, so the base does nothing.</summary>
   private protected virtual Task StartTheDurableVerticalAsync(CancellationToken cancellationToken) => Task.CompletedTask;

   ///<summary>Stops the exactly-once tier's durable vertical when sending stops — the best-effort endpoint has none, so the base does nothing.</summary>
   private protected virtual Task StopTheDurableVerticalAsync() => Task.CompletedTask;

   ///<summary>Drains the exactly-once inbox before teardown: waits for every already-received tessage to finish handling so the<br/>
   /// endpoint tears down with empty queues, then stops its handling. A tessage waiting to be retried, and those behind it,<br/>
   /// are left for the recovery scan at the next start. The best-effort endpoint has no inbox, so the base does nothing.</summary>
   ///<param name="cancellationToken">The stop's token: it ends the wait, cancelling the handling attempts still running.</param>
   private protected virtual Task DrainTheInboxAsync(CancellationToken cancellationToken) => Task.CompletedTask;

   ///<summary>Stops the exactly-once inbox's handling the moment the stop's token is cancelled, in whichever phase the stop then<br/>
   /// is. The best-effort endpoint has no inbox, so the base registers nothing.</summary>
   private protected virtual CancellationTokenRegistration StopHandlingInTheInboxWhenCancelled(CancellationToken cancellationToken) => default;

   public async Task StopAsync(CancellationToken cancellationToken = default)
   {
      _engine.AssertCanBeStoppedFrom(UnitOfWorkId.OfTheAmbientTransaction(), $"{nameof(IEndpoint)}.{nameof(IEndpoint.StopAsync)}", $"endpoint '{_configuration.Name}' ({Id})");
      await _engine.StartOrJoinTheStopAsync(LocalTessagingEngine.StopStarter.ACallOfStopAsync, cancellationToken).caf();
   }

   public async Task HandOverToASuccessorAsync(TimeSpan successorAnnouncesWithin, CancellationToken cancellationToken = default)
   {
      //review-naming: HandOverToASuccessorAsync, and its parameter successorAnnouncesWithin.
      Argument.Assert(successorAnnouncesWithin > TimeSpan.Zero, $"A successor announces the endpoint some time after the retraction, so the time it has is positive: {successorAnnouncesWithin}.");
      _engine.AssertCanBeStoppedFrom(UnitOfWorkId.OfTheAmbientTransaction(), $"{nameof(IEndpoint)}.{nameof(IEndpoint.HandOverToASuccessorAsync)}", $"endpoint '{_configuration.Name}' ({Id})");
      ExpectASuccessorWithin(successorAnnouncesWithin);
      await _engine.StartOrJoinTheStopAsync(LocalTessagingEngine.StopStarter.ACallOfStopAsync, cancellationToken).caf();
   }

   ///<summary>Has the stop's retraction of the endpoint's address tell the registries that can tell of it that a successor announces the<br/>
   /// endpoint within <paramref name="successorAnnouncesWithin"/>, unless the address is already retracted.</summary>
   private protected void ExpectASuccessorWithin(TimeSpan successorAnnouncesWithin) => _addressAnnouncement.ExpectASuccessorWithin(successorAnnouncesWithin);

   ///<summary>True once the endpoint has stopped on a fatal failure of its own machinery, which started its stop: no call reports<br/>
   /// what it stopped on, only <see cref="Stopped"/> does.</summary>
   internal bool StoppedOnItsOwnFatalFailure => _engine.StoppedOnItsOwnFatalFailure;

   private protected virtual string DescribeProcessLock(IReadOnlyList<Exception> reportedFailures) => "This endpoint has no process lock.";

   ///<summary>Stops the endpoint and releases its resources. If the stop times out, the call throws and the release runs on<br/>
   /// the thread pool once the stop finishes. A later call awaits that release and throws what it failed on.</summary>
   public ValueTask DisposeAsync() => new(DisposeWithinStopTimeoutAsync(null));

   ///<summary>The release once requested. Null if disposal was rejected in a unit of work the stop must wait for.<br/>
   /// An ordinary disposal reports its own failures. Only a release after a timeout reports them to later callers.</summary>
   internal Task? Disposal => Volatile.Read(ref _disposal)?.Task;

   ///<summary>The first disposal, by the owner or its host. The host needs the bounded attempt even when the owner<br/>
   /// already requested disposal. On timeout it awaits the release separately, before disposing its own resources.</summary>
   internal async Task DisposeWithinStopTimeoutAsync(Action<Task>? onTimeout)
   {
      if(!StoppingFinished.IsCompleted)
         _engine.AssertCanBeStoppedFrom(UnitOfWorkId.OfTheAmbientTransaction(), nameof(IAsyncDisposable.DisposeAsync), $"endpoint '{_configuration.Name}' ({Id})");

      if(Disposal is {} requested && (onTimeout == null || StoppingFinished.IsCompleted))
      {
         await requested.caf();
         return;
      }

      this.Log().Info($"Endpoint '{_configuration.Name}' ({Id}) disposing");
      //Completes synchronously when the caller stopped the endpoint first, so the container's disposal below begins on the
      //calling thread - what a caller whose components are bound to one thread stops first for (see IEndpoint.StopAsync).
      var stopping = _engine.StartOrJoinTheStopAsync(LocalTessagingEngine.StopStarter.Disposal, CancellationToken.None);
      await stopping.caf(ConfigureAwaitOptions.SuppressThrowing);
      var disposal = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
      var previous = Interlocked.CompareExchange(ref _disposal, disposal, null);
      if(!StoppingFinished.IsCompleted)
      {
         if(previous == null) _ = ReleaseAfterTimeoutAsync(disposal, stopping);
         onTimeout?.Invoke((previous ?? disposal).Task);
         await stopping.caf();
         return;
      }

      if(previous != null)
      {
         await previous.Task.caf();
         return;
      }

      try { await ReleaseResourcesAsync().caf(); }
      finally { disposal.SetResult(); }
   }

   async Task ReleaseAfterTimeoutAsync(TaskCompletionSource disposal, Task timedOutAttempt)
   {
      var release = Task.Run(() => TransactionScopeBX.SuppressAmbientAsync(async () =>
      {
         await StoppingFinished.caf(ConfigureAwaitOptions.SuppressThrowing);
         await ReleaseResourcesAsync(timedOutAttempt).caf();
      }));
      await release.caf(ConfigureAwaitOptions.SuppressThrowing);
      disposal.SetFromTask(release);
      if(disposal.Task.Exception is {} failure) _backgroundExceptionReporter.ReportException(failure.InnerExceptions.Single());
      if(disposal.Task.IsCanceled) _backgroundExceptionReporter.ReportException(new TaskCanceledException(disposal.Task));
   }

   async Task ReleaseResourcesAsync(Task? timedOutAttempt = null)
   {
      var releasing = DisposeTheContainerOnceAsync(reportStep: static _ => {});
      await releasing.caf(ConfigureAwaitOptions.SuppressThrowing);
      await _engine.StoppingOnTheFirstFatalFailure.caf();
      ThrowWhatDisposalFailedOn(releasing, timedOutAttempt);
   }

   ///<summary>Disposes the endpoint's container, then releases its process lock (<see cref="ReleaseTheProcessLockAsync"/>), reporting to<br/>
   /// <paramref name="reportStep"/>, unless that has begun: the endpoint's disposal does, once it has stopped, and so does the stop of a<br/>
   /// hand-over. The lock is released even when the container's disposal fails: the stop that left it to be released has joined the<br/>
   /// endpoint's writers. A later call waits for the first to end, the release included, and throws nothing of what it failed on, which<br/>
   /// the first call throws.</summary>
   private protected async Task DisposeTheContainerOnceAsync(Action<string> reportStep)
   {
      if(Interlocked.Exchange(ref _containerDisposalStarted, 1) != 0)
      {
         await _containerDisposed.Task.caf();
         return;
      }

      try
      {
         //The container disposes the transport server with the other components it created. The stopping phases have stopped
         //the server, so disposing it touches none of those, such as the request handler map the server served.
         await FailureGatherer.RunEachAsync($"Endpoint '{_configuration.Name}' ({Id}) failed both to dispose its container and to release its process lock.",
                                            () => _container.DisposeAsync().AsTask(),
                                            () => ReleaseTheProcessLockAsync(reportStep)).caf();
      }
      finally
      {
         _stopStarting.Dispose();
         _containerDisposed.TrySetResult();
      }
   }

   internal bool WaitingAfterStopTimeout => _engine.WaitingAfterStopTimeout;

   void ThrowIfDisposed()
   {
      if(Disposal != null)
         throw new ObjectDisposedException(_configuration.Name, $"Endpoint '{_configuration.Name}' ({Id}) has been disposed.");
   }

   ///<summary>Throws every failure the endpoint's disposal encountered that no other call reports, so that none hides another: what its<br/>
   /// stop failed on (<see cref="LocalTessagingEngine.WhatOnlyDisposalReportsOfTheStop"/>), then the failure releasing its resources,<br/>
   /// <paramref name="releasing"/>'s, then the failures only disposal surfaces (<see cref="WhatOnlyDisposalSurfaces"/>). One failure<br/>
   /// is thrown as it is.</summary>
   void ThrowWhatDisposalFailedOn(Task releasing, Task? timedOutAttempt)
   {
      var failures = new FailureGatherer();
      failures.Add(_engine.WhatOnlyDisposalReportsOfTheStop(timedOutAttempt));
      failures.Add(FailuresOf(releasing));
      if(WhatOnlyDisposalSurfaces() is {} onlyDisposalSurfaces) failures.Add(onlyDisposalSurfaces);
      failures.ThrowIfAny($"Endpoint '{_configuration.Name}' ({Id}) was disposed with several failures. Of what its stop failed on that no other call reported, the failure releasing its resources and the failures on background threads, these are the ones that occurred, in that order.");

      static IEnumerable<Exception> FailuresOf(Task task) => task.IsCanceled ? [new TaskCanceledException(task)] : task.Exception?.InnerExceptions ?? [];
   }

   ///<summary>The failures that <see cref="StoppingFinished"/> does not carry: the background failures of the application's own<br/>
   /// code (<see cref="IBackgroundExceptionReporter"/>), and the fatal failures reported after the endpoint stopped. Null when there<br/>
   /// are none.</summary>
   AggregateException? WhatOnlyDisposalSurfaces()
   {
      var failures = _engine.FatalFailuresTheStopDidNotSurface
                            .Concat(_backgroundExceptionReporter.ReportedExceptions)
                            .ToList();
      return failures.Count > 0 ? new AggregateException("Exceptions were thrown on background threads during endpoint execution.", failures) : null;
   }
}
