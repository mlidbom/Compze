using Compze.Internals.Contracts;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Logging;
using Compze.SystemBX.CollectionsBX.GenericBX;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tessaging.Endpoints.Discovery._internal;
using Compze.Tessaging.Endpoints.Discovery._private;
using Compze.Tessaging.Endpoints._private;
using Compze.Tessaging.Engine.HandlerRegistration;
using Compze.Tessaging._internal.TessagesInFlight;
using Compze.Tessaging.Peers._internal;
using Compze.Tessaging._private.SystemBX.ThreadingBX;
using Compze.Tessaging.Typermedia;
using Compze.Threading;
using Compze.Threading.Tasks;
using Compze.TypeIdentifiers;
using Compze.Tessaging._private.Transport;
using Compze.Tessaging._private.Transport.Advertisement;

namespace Compze.Tessaging._private.Routing;

static class TessagingTransportRegistrar
{
   internal static IComponentRegistrar TessagingTransport(this IComponentRegistrar registrar)
      => registrar.Register(TessagingRouter.RegisterWith)
                  .Register(ReceivedTessageTypes.RegisterWith);
}

class TessagingRouter : ITessagingRouter, IAsyncDisposable
{
   public static void RegisterWith(IComponentRegistrar registrar)
      => registrar.Register(Singleton.For<ITessagingRouter>().CreatedBy(
            (ITessagesInFlightTracker tessagesInFlightTracker, ITypeMap typeMap,
             ITransportMessagePoster transportMessagePoster, IEndpointInformationQueryTransport endpointDiscoveryQueryTransport,
             TessagingConnection.BestEffortDeliveryStream.Factory bestEffortStreamFactory,
             IComponentSet<TessagingConnection.ExactlyOnceDeliveryStream.Factory> exactlyOnceStreamFactory,
             IPeerRegistry peerRegistry, EndpointConfiguration configuration, EndpointInstance instance,
             ITaskRunner taskRunner, FatalFailures fatalFailures, TimeProvider clock)
               => new TessagingRouter(tessagesInFlightTracker, typeMap, transportMessagePoster, endpointDiscoveryQueryTransport,
                                      bestEffortStreamFactory, exactlyOnceStreamFactory, peerRegistry, configuration, instance,
                                      taskRunner, fatalFailures, clock)));

   ///<summary>How long a reconciliation pass waits for a registry change signal before running anyway. The signal makes announced<br/>
   /// and retracted endpoints propagate at signal latency; this periodic pass exists for what no signal can carry — a crashed<br/>
   /// process's addresses disappearing (a crash signals nothing) and retrying connections that failed.</summary>
   static readonly TimeSpan ReconcileLivenessInterval = TimeSpan.FromSeconds(1);

   //Awaitable: releasing an update lock wakes every condition wait (ITessagingRouter.TryAwaitRoutingConditionAsync), so state
   //mutations take Update and lookups take Read - on this monitor both are exclusive, only the wake-on-release differs.
   readonly IAwaitableMonitor _monitor;
   readonly ITessagesInFlightTracker _tessagesInFlightTracker;
   readonly ITypeMap _typeMap;
   readonly ITransportMessagePoster _transportMessagePoster;
   readonly IEndpointInformationQueryTransport _endpointDiscoveryQueryTransport;
   readonly TessagingConnection.BestEffortDeliveryStream.Factory _bestEffortStreamFactory;
   //Null when the endpoint wires no outbox — the guarantee-free distributed composition: its connections then carry no exactly-once delivery stream.
   readonly TessagingConnection.ExactlyOnceDeliveryStream.Factory? _exactlyOnceStreamFactory;
   readonly IPeerRegistry _peerRegistry;
   readonly EndpointConfiguration _configuration;
   readonly EndpointInstance _instance;
   readonly ITaskRunner _taskRunner;
   readonly FatalFailures _fatalFailures;

   readonly CancellationTokenSource _reconcileLoopCancellation = new();
   ///<summary>Reports to the log the registered endpoint addresses the reconciliation passes fail to connect to, once per run of failures<br/>
   /// of each, rather than at every pass.</summary>
   readonly IDeduplicatingFailureReporter<EndpointAddress> _connectionFailures;
   ///<summary>The registry's membership at the last reconciliation pass, this endpoint's own address left out: so that the next<br/>
   /// pass clears connection failures for removed addresses.</summary>
   HashSet<EndpointAddress> _previousRegisteredAddresses = [];
   Task? _reconcileLoop;
   IEndpointRegistry? _endpointRegistry;
   EndpointAddress? _ownAddress;
   EndpointAddressAnnouncement? _ownAnnouncement;

   bool _deliveryStarted;
   bool _stopRequested;
   bool _stopped;
   bool _typermediaRoutesClosed;
   bool _disposed;

   readonly Dictionary<EndpointId, TessagingConnection> _connections = new();
   readonly Dictionary<EndpointAddress, ProtocolIncompatibleEndpoint> _protocolIncompatibleEndpoints = new();
   readonly Dictionary<Type, TessagingConnection> _tommandHandlerRoutes = new();
   //Multi-entry, deliberately: several live endpoints advertising one typermedia type is a diagnosable send-time condition
   //(MultipleHandlersForTypermediaTypeException), never a rebuild failure and never a silent pick.
   readonly Dictionary<Type, List<TessagingConnection>> _typermediaHandlerRoutes = new();

   TessagingRouter(ITessagesInFlightTracker tessagesInFlightTracker, ITypeMap typeMap,
                   ITransportMessagePoster transportMessagePoster, IEndpointInformationQueryTransport endpointDiscoveryQueryTransport,
                   TessagingConnection.BestEffortDeliveryStream.Factory bestEffortStreamFactory,
                   IEnumerable<TessagingConnection.ExactlyOnceDeliveryStream.Factory> exactlyOnceStreamFactory,
                   IPeerRegistry peerRegistry, EndpointConfiguration configuration, EndpointInstance instance,
                   ITaskRunner taskRunner, FatalFailures fatalFailures, TimeProvider clock)
   {
      _monitor = IAwaitableMonitor.New(clock);
      _tessagesInFlightTracker = tessagesInFlightTracker;
      _typeMap = typeMap;
      _transportMessagePoster = transportMessagePoster;
      _endpointDiscoveryQueryTransport = endpointDiscoveryQueryTransport;
      _bestEffortStreamFactory = bestEffortStreamFactory;
      _exactlyOnceStreamFactory = exactlyOnceStreamFactory.SingleOrDefault();
      _peerRegistry = peerRegistry;
      _configuration = configuration;
      _instance = instance;
      _taskRunner = taskRunner;
      _fatalFailures = fatalFailures;
      _connectionFailures = IDeduplicatingFailureReporter.New<EndpointAddress>(
         onFailure: (address, failure) => this.Log().Warning(failure, $"Connecting to registered endpoint address {address.Uri} failed; will retry on each reconciliation pass, and the log reports again only a failure that differs, and the connection that succeeds."),
         onRecovery: address => this.Log().Info($"Connecting to registered endpoint address {address.Uri} succeeds again."));
   }

   public async Task StartMaintainingConnectionsAsync(IEndpointRegistry? endpointRegistry, EndpointAddress ownAddress, EndpointAddressAnnouncement ownAnnouncement, CancellationToken cancellationToken)
   {
      _endpointRegistry = endpointRegistry;
      _ownAddress = ownAddress;
      _ownAnnouncement = ownAnnouncement;
      await ReconcileConnectionsAsync(cancellationToken).caf();
      cancellationToken.ThrowIfCancellationRequested();
      //With no registry declared there is no membership to converge on - the endpoint connects to no other endpoint - so there is nothing to keep reconciling.
      if(endpointRegistry is not null)
         _reconcileLoop = Task.RunOnThreadPoolAsync(ReconcileLoopAsync);
   }

   ///<summary>Waits until the registry signals that membership may have changed — or <see cref="ReconcileLivenessInterval"/><br/>
   /// elapses, covering what no signal carries — then reconciles. An async loop, not a thread blocked on the reconcile.</summary>
   ///<remarks>The reconcile pass runs as an awaited continuation, never a thread blocked on it. A pass records peer advertisements<br/>
   /// (<see cref="IPeerRegistry"/>) inside a <see cref="System.Transactions.TransactionScope"/>; blocking a thread on that async<br/>
   /// work — the previous <c>WaitUnwrappingException</c> — stranded the ambient transaction, so its connection held its locks until<br/>
   /// the transaction timeout. Only the registry wait blocks, and it blocks on a dedicated thread: the loop waits in it for up to<br/>
   /// <see cref="ReconcileLivenessInterval"/> on every pass, for the endpoint's whole life, so on a thread-pool thread it would hold<br/>
   /// one of the pool's few threads (about one per processor) almost permanently, per endpoint. A few endpoints in one process on<br/>
   /// a small machine then left no pool thread free for anything else, and every async continuation in the process waited seconds<br/>
   /// for one: found 2026-11-12 as a peer advertisement recording that timed out on a 4-processor CI runner.</remarks>
   async Task ReconcileLoopAsync()
   {
      //todo: Discovery runs here, on the thread pool, so a synchronous call to an endpoint not yet discovered still needs a free
      //   pool thread, though the call itself waits without one. Accepted when synchronous calls were built, 2026-12-03: not designed.
      while(!_reconcileLoopCancellation.IsCancellationRequested)
      {
         try
         {
            await Task.RunOnDedicatedThreadAsync(() => _endpointRegistry!.AwaitPossibleMembershipChange(ReconcileLivenessInterval, _reconcileLoopCancellation.Token)).caf();
            if(_reconcileLoopCancellation.IsCancellationRequested) return;
            await ReconcileConnectionsAsync(_reconcileLoopCancellation.Token).caf();
         }
         catch(OperationCanceledException) when(_reconcileLoopCancellation.IsCancellationRequested)
         {
            return;
         }
#pragma warning disable CA1031 //The boundary where the loop's failure is surfaced: as a fatal failure, which stops the endpoint, and with it this loop.
         catch(Exception exception)
#pragma warning restore CA1031
         {
            _fatalFailures.Report(exception);
            return;
         }
      }
   }

   ///<summary>One reconciliation pass: connections converge on the registry's current membership — minus our own announced<br/>
   /// address, which the registry lists like any other. Routes lead only to <em>other</em> endpoints: nothing self-addressed ever<br/>
   /// crosses the wire, because the handler map serves local tommands inline, the endpoint's own tevent subscriptions by<br/>
   /// in-boundary participation (the consistency law), and the typermedia it serves itself through the typermedia loopback, so<br/>
   /// the router maintains no connection to self.</summary>
   async Task ReconcileConnectionsAsync(CancellationToken cancellationToken)
   {
      cancellationToken.ThrowIfCancellationRequested();
      var membership = _endpointRegistry is ICancellableEndpointRegistry registry
                          ? registry.ReadServerEndpointAddresses(cancellationToken)
                          : _endpointRegistry?.ServerEndpointAddresses ?? [];
      var desiredAddresses = membership.ToHashSet();
      desiredAddresses.Remove(_ownAddress!);
      RemoveUnregisteredProtocolMismatches(desiredAddresses);
      ClearConnectionFailuresForRemovedAddresses(desiredAddresses);

      var (addressesToConnect, connectionsToDrop) = _monitor.Read<(List<(EndpointAddress, TessagingConnection?)>, List<TessagingConnection>)>(() =>
      {
         if(_stopped) return ([], []);
         var byAddress = _connections.Values.ToDictionary(it => it.RemoteAddress);
         List<(EndpointAddress, TessagingConnection?)> discoveryCandidates = [];
         foreach(var address in desiredAddresses)
            //While a connection that isn't open for calls is at a registered address, every pass asks who listens there: the endpoint's next
            //process can listen, and be registered, at the same address, and a process that couldn't be reached may be reachable again.
            if(!byAddress.TryGetValue(address, out var current) || current.ConsumeRediscoveryRequest() || !current.IsOpenForCalls)
               discoveryCandidates.Add((address, current));
         return (discoveryCandidates, [.._connections.Values.Where(it => !desiredAddresses.Contains(it.RemoteAddress))]);
      });

      //An endpoint whose address left the registry is gone (stopped, or crashed and pruned by liveness). Its undelivered
      //tessages stay in the outbox's storage - exactly-once means they wait for the endpoint's return, and the connection
      //created when it returns loads them, in send order.
      foreach(var connection in connectionsToDrop)
         await DropConnectionAsync(connection).caf();

      //performance: The addresses are asked one after another, and one whose machine is down, or that refuses the connection, takes 2 to
      //   5 seconds over TCP. So a single such address delays the discovery of every other endpoint by that much in each pass: one that was
      //   never connected, or one whose connection isn't open for calls. Ask them at the same time instead.
      foreach(var (address, current) in addressesToConnect)
      {
         try
         {
            await ConnectAsync(address, current, cancellationToken).caf();
            _connectionFailures.ReportSuccess(address);
            RemoveProtocolMismatches([address]); //A process that speaks this one's version has replaced one that didn't.
         }
         //Topology churn, not a bug: a listed address may have just crashed (the liveness filter has not pruned it yet) or not
         //be listening yet, or the endpoint there failed to respond, which is that endpoint's to handle. The next pass retries;
         //a persistent failure is logged once per run of failures. Any other failure is this endpoint's own, and fatal.
         catch(PeerExchangeFailedException exception)
         {
            if(exception.CallerException.InnerException is ProtocolVersionMismatchException versionMismatch)
               RecordProtocolMismatch(address, versionMismatch);
            _connectionFailures.Report(address, exception);
         }
      }
   }

   public IReadOnlyList<ProtocolIncompatibleEndpoint> ProtocolIncompatibleEndpoints =>
      _monitor.Read<IReadOnlyList<ProtocolIncompatibleEndpoint>>(() => [.._protocolIncompatibleEndpoints.Values]);

   //Both take the update lock only when there is something to change: releasing it wakes every waiting send, and each
   //reconciliation pass gets here.
   void RecordProtocolMismatch(EndpointAddress address, ProtocolVersionMismatchException versionMismatch)
   {
      if(_monitor.Read(() => _protocolIncompatibleEndpoints.ContainsKey(address))) return;
      _monitor.Update(() => _protocolIncompatibleEndpoints[address] = new ProtocolIncompatibleEndpoint(address, versionMismatch));
   }

   void RemoveUnregisteredProtocolMismatches(HashSet<EndpointAddress> registeredAddresses) =>
      RemoveProtocolMismatches(_monitor.Read(() => _protocolIncompatibleEndpoints.Keys.Where(address => !registeredAddresses.Contains(address)).ToList()));

   void RemoveProtocolMismatches(IReadOnlyList<EndpointAddress> addresses)
   {
      if(!_monitor.Read(() => addresses.Any(_protocolIncompatibleEndpoints.ContainsKey))) return;
      _monitor.Update(() => addresses.ForEach(address => _protocolIncompatibleEndpoints.Remove(address)));
   }

   ///<summary>Clears connection failures for each address that has left the registry since the last pass: a run of failures to<br/>
   /// connect to an address that comes back begins anew, and one that never does takes no room.</summary>
   void ClearConnectionFailuresForRemovedAddresses(HashSet<EndpointAddress> registeredAddresses)
   {
      foreach(var address in _previousRegisteredAddresses.Where(address => !registeredAddresses.Contains(address)))
         _connectionFailures.Reset(address);
      _previousRegisteredAddresses = registeredAddresses;
   }

   async Task DropConnectionAsync(TessagingConnection connection)
   {
      var removed = _monitor.Update(() =>
      {
         //An earlier discovery in this pass may already have replaced the connection selected for rediscovery.
         if(_connections.GetValueOrDefault(connection.EndpointInformation.Id) != connection) return false;
         connection.RequestDeliveryStop();
         _connections.Remove(connection.EndpointInformation.Id);
         RebuildRoutes();
         return true;
      });
      if(!removed) return;

      //Awaited outside the monitor, so the router's lookups don't wait for the send loops to wind down, and no thread is held
      //while they do. Awaited before the reconciliation pass connects anyone, so a connection to the same endpoint made by a
      //later pass never delivers while this one's loops still run.
      await connection.RetireAsync(_fatalFailures).caf();
   }

   async Task ConnectAsync(EndpointAddress remoteEndpointAddress, TessagingConnection? previouslyInstalledAtAddress, CancellationToken cancellationToken)
   {
#pragma warning disable CA2000//We are passing this disposable into a collection that we track disposal for
      var connection = new TessagingConnection(_tessagesInFlightTracker, remoteEndpointAddress, _transportMessagePoster, _endpointDiscoveryQueryTransport, _bestEffortStreamFactory, _exactlyOnceStreamFactory, _taskRunner);
#pragma warning restore CA2000

      //Each advertisement fetch updates the known peers: first contact creates the peer, a re-fetch replaces its stored
      //advertisement (see src/Compze.Tessaging/dev_docs/peers.md).
      try
      {
         await connection.InitAsync(cancellationToken).caf();
         if(previouslyInstalledAtAddress?.EndpointInformation.HasSameAdvertisedIdentityAs(connection.EndpointInformation) == true)
         {
            // A delayed hint from a retired subscriber must not disturb the installed streams or discard their queued tail.
            await connection.DisposeAsync().caf();
            ResumeCallsOver(previouslyInstalledAtAddress);
            return;
         }

         //Another instance of this endpoint is never a peer: it is never connected to, nor recorded in the peer registry.
         if(connection.EndpointInformation.Id == _instance.Endpoint)
         {
            HandleInstanceConflict(connection.EndpointInformation.Instance, remoteEndpointAddress);
            await connection.DisposeAsync().caf();
            return;
         }

         connection.StartInstallation(); //Before the recording, from which what this endpoint publishes fans out to the peer.
         await _peerRegistry.RecordAdvertisementAsync(connection.EndpointInformation, cancellationToken).caf();
         if(previouslyInstalledAtAddress != null)
            await DropConnectionAsync(previouslyInstalledAtAddress).caf();

         //Only the reconciliation pass installs connections, one at a time. A restart can advertise the same
         //endpoint id at a different address. Join and unregister its old streams before starting the new backlog.
         var previous = _monitor.Read(() => _connections.GetValueOrDefault(connection.EndpointInformation.Id));
         if(previous != null) await DropConnectionAsync(previous).caf();
      }
      catch
      {
         //The reconciliation pass retries the whole connect: an unrecorded advertisement must not leave a live connection behind, or no later pass would ever record it.
         await connection.DisposeAsync().caf();
         throw;
      }

      if(!_monitor.Update(() => TryInstall(connection)))
         await connection.DisposeAsync().caf();
   }

   bool TryInstall(TessagingConnection connection)
   {
      if(_stopped) return false;

      //Publish the route and start delivery in one update. Numbering enqueues on the new stream every row numbered
      //after registration. Its backlog includes rows numbered while there was no stream for this receiver.
      _connections.Add(connection.EndpointInformation.Id, connection);
      RegisterRoutes(connection);
      if(_deliveryStarted) connection.StartDelivery();
      return true;
   }

   ///<summary>Decides what this endpoint does on discovering <paramref name="other"/>, another instance of itself, at<br/>
   /// <paramref name="address"/>: the registry lists it, so they overlap, as in a handover to a new process. The older of a<br/>
   /// best-effort endpoint's two instances stops, and the newer runs on, announcing its address again so that a registry that<br/>
   /// lists one address for an endpoint lists the newer one, where the older one then discovers it. Both instances decide by the<br/>
   /// same order (<see cref="EndpointInstance.IsNewerThan"/>), so never both stop, nor both run on.</summary>
   ///<remarks>The order is that of when each instance started, by the clock of its own machine. When the two clocks differ by<br/>
   /// more than the time between the two starts, or one machine's clock was set back by more than that between them, the<br/>
   /// instance that actually started last is the one that stops. It says so, naming the other, and subscribers order the two<br/>
   /// instances' tevents by the same order, so none are handled out of order: see<br/>
   /// <c>src/Compze.Tessaging/dev_docs/when-two-instances-of-an-endpoint-discover-each-other.md</c>.</remarks>
   ///<remarks>An exactly-once endpoint runs in exactly one process at a time: its process lock rejects a second instance at<br/>
   /// its start. Discovering another instance means the two store their state in different domain databases, a misconfiguration,<br/>
   /// and whichever instance discovers the other stops.</remarks>
   void HandleInstanceConflict(EndpointInstance other, EndpointAddress address)
   {
      State.Assert(other != _instance, $"Endpoint '{_configuration.Name}' ({_configuration.Id}) connected to itself at {address.Uri}: the address it announced is not the address its transport server listens at.");
      State.Assert(!HasExactlyOnceDelivery,
                   $"The endpoint at {address.Uri} responded to discovery with this endpoint's own identity ({_configuration.Id}): another process is running under this endpoint's EndpointId, and an endpoint runs in exactly one process at a time.");
      if(other.IsNewerThan(_instance)) throw new EndpointInstanceSupersededException(_configuration, _instance, other, address);

      this.Log().Info($"Endpoint '{_configuration.Name}' ({_configuration.Id}) discovered an older instance of itself, {other.Id}, at {address.Uri}, and announces its own address again, so that the older instance discovers this one and stops.");
      _ownAnnouncement!.ReannounceIfActive();
   }

   ///<summary>Whether this endpoint delivers exactly-once: it has an outbox, and so the exactly-once delivery streams.</summary>
   bool HasExactlyOnceDelivery => _exactlyOnceStreamFactory != null;

   public void StartDelivery() => _monitor.Update(() =>
   {
      _deliveryStarted = true;
      foreach(var connection in _connections.Values)
         connection.StartDelivery();
   });

   public async Task StopDeliveryAsync(Action<string> reportStopPhase)
   {
      reportStopPhase("cancelling connection reconciliation");
      await _reconcileLoopCancellation.CancelAsync().caf();
      //Join the reconcile loop before returning: a pass in flight holds the peer-registry advertisement transaction open
      //(ReconcileConnectionsAsync -> ConnectAsync -> RecordAdvertisementAsync), so stopping delivery must mean that transaction
      //has reached its terminal state - not merely that the loop was signalled. Awaited outside the monitor: a pass in flight
      //takes the monitor to finish, so joining while holding it would deadlock. Ordered before the connections are stopped so
      //their delivery threads are no longer blocked behind that transaction's locks when they are joined.
      //bug: This wait once took 4,966 ms and made a forced stop outlive its last wait of 5 seconds (Cloyt, 2026-12-24, Compze
      //   0.107.0-alpha). The cause is unknown. DropConnectionAsync and the commit in DurablePeerRegistry.RecordAdvertisementAsync
      //   wait without a cancellation token. If it happens again, let the pass report which step it is in, so that the timeout's
      //   message says what the stop waited for.
      reportStopPhase("waiting for connection reconciliation to finish");
      if(_reconcileLoop is not null) await _reconcileLoop.caf();
      reportStopPhase("signalling outgoing delivery streams to stop");
      var stoppingConnections = _monitor.Update(() =>
      {
         _deliveryStarted = false;
         foreach(var connection in _connections.Values)
            connection.RequestDeliveryStop();
         return _connections.Values.ToList();
      });
      //Awaited outside the monitor, so the router's lookups don't wait for the send loops to wind down, and no thread is held
      //while they do.
      reportStopPhase("waiting for outgoing delivery streams to finish");
      await Task.WhenAll(stoppingConnections.Select(connection => connection.AwaitDeliveryStoppedAsync())).caf();
   }

   ///<summary>Rebuilds the route tables from the current connections — membership changed, so routes derived from a dropped or replaced connection must not survive.</summary>
   void RebuildRoutes()
   {
      _tommandHandlerRoutes.Clear();
      _typermediaHandlerRoutes.Clear();
      foreach(var connection in _connections.Values)
         RegisterRoutes(connection);
   }

   ///<summary>Builds a route for every type of <paramref name="connection"/>'s advertisement that this endpoint maps — an<br/>
   /// advertised type no route serves would be a silently dead subscription, so anything unroutable is asserted against<br/>
   /// (<see cref="ResolvedAdvertisement"/>), and what this endpoint doesn't map can match nothing it sends or publishes. The<br/>
   /// advertising endpoint's <see cref="TessageHandlerMap"/> asserts the same soundness when its advertisement is first<br/>
   /// computed, where a violation fails loudest.</summary>
   void RegisterRoutes(TessagingConnection connection)
   {
      var advertisement = new ResolvedAdvertisement(connection.EndpointInformation, _typeMap);
      advertisement.TypermediaTommands.Concat(advertisement.Tueries).ForEach(typermediaType => _typermediaHandlerRoutes.GetOrAdd(typermediaType, () => []).Add(connection));
      advertisement.DurableTommands.ForEach(tommandType => _tommandHandlerRoutes.Add(tommandType, connection));
   }

   //Update, not Read, deliberately: waiters must wake to observe that the stop has been requested, and end their waits.
   public void OnStopRequested() => _monitor.Update(() => _stopRequested = true);

   public bool IsStopRequested => _monitor.Read(() => _stopRequested || _stopped);

   public void Stop() => _monitor.Update(() => _stopped = true);

   public void CloseTypermediaRoutes() => _monitor.Update(() => _typermediaRoutesClosed = true);

   public void CloseTypermediaRoute(TypermediaRoute route)
   {
      if(EndCallsOver(route.Connection, it => it.CloseForCalls()))
         this.Log().Info($"Endpoint {route.HandlerEndpointId} at {route.Address.Uri} rejected a call because it is stopping. Calls to it wait for its next process from now on.");
   }

   public void SuspendTypermediaRoute(TypermediaRoute route, PeerExchangeFailedException failure)
   {
      if(EndCallsOver(route.Connection, it => it.SuspendCalls()))
         this.Log().Warning(failure, $"A call could not reach endpoint {route.HandlerEndpointId} at {route.Address.Uri}. Calls to it wait, from now on, for its next process, or for this one to be reachable again.");
   }

   ///<summary>Runs <paramref name="end"/>, which ends the calls over <paramref name="connection"/>. Returns whether the connection was open for calls.</summary>
   bool EndCallsOver(TessagingConnection connection, Action<TessagingConnection> end) => _monitor.Update(() =>
   {
      var wasOpen = connection.IsOpenForCalls;
      end(connection);
      return wasOpen;
   });

   ///<summary>Has calls go over <paramref name="connection"/> again if a call couldn't reach its endpoint: the same process has now responded to<br/>
   /// discovery. One that has rejected a call because it is stopping gets no calls again.</summary>
   void ResumeCallsOver(TessagingConnection connection)
   {
      if(_monitor.Read(() => connection.IsOpenForCalls)) return;
      var resumed = _monitor.Update(() =>
      {
         connection.ResumeCalls();
         return connection.IsOpenForCalls;
      });
      if(resumed) this.Log().Info($"Endpoint {connection.EndpointInformation.Id} at {connection.RemoteAddress.Uri} can be reached again, and gets calls again.");
   }

   public bool HasLiveConnectionTo(EndpointId endpointId) => _monitor.Read(() => _connections.TryGetValue(endpointId, out var connection) && connection.IsOpenForCalls);

   public ITessagingInboxConnection? FindLiveHandlerConnection(Type tommandType) => _monitor.Read(() => _tommandHandlerRoutes.GetValueOrDefault(tommandType));

   public IReadOnlyList<TypermediaRoute> GetTypermediaRoutes(Type tessageType) =>
      _monitor.Read(() =>
      {
         State.Assert(!_typermediaRoutesClosed, () => "The endpoint has stopped, so it sends no tuery or typermedia tommand to another endpoint any more.");
         State.Assert(_endpointRegistry is not null,
                      () => "Remote typermedia navigation requires the registry the endpoint discovers other endpoints through — declare DiscoverEndpointsThrough/ParticipateIn on the endpoint's distributed feature. (An external client application navigates explicitly known addresses through the typermedia client router instead.)");
         return _typermediaHandlerRoutes.TryGetValue(tessageType, out var connections)
                   ? (IReadOnlyList<TypermediaRoute>)[..connections.Where(connection => connection.IsOpenForCalls).Select(connection => new TypermediaRoute(connection))]
                   : [];
      });

   //The condition may call this router's own lookups: the monitor is reentrant, and the condition always runs on the thread
   //holding the monitor's lock - whichever thread the wait resumes on - so the nested lock acquisitions are balanced re-entries,
   //never contention.
   public async Task<bool> TryAwaitRoutingConditionAsync(Func<bool> condition, WaitTimeout timeout, CancellationToken cancellationToken = default) =>
      await _monitor.TryAwaitAsync(condition, cancellationToken, waitTimeout: timeout).caf();

   public bool TryAwaitRoutingCondition(Func<bool> condition, WaitTimeout timeout, CancellationToken cancellationToken = default) =>
      _monitor.TryAwait(condition, cancellationToken, waitTimeout: timeout);

   public async ValueTask DisposeAsync()
   {
      var alreadyDisposed = false;
      _monitor.Update(() =>
      {
         alreadyDisposed = _disposed;
         _disposed = true;
         _stopped = true;
         _typermediaRoutesClosed = true;
      });
      if(alreadyDisposed) return;

      await _reconcileLoopCancellation.CancelAsync().caf();
      if(_reconcileLoop != null) await _reconcileLoop.caf();
      _reconcileLoopCancellation.Dispose();

      var connections = _monitor.Update(() =>
      {
         foreach(var connection in _connections.Values) connection.RequestDeliveryStop();
         return _connections.Values.ToList();
      });
      var failures = new FailureGatherer();
      foreach(var connection in connections)
         await failures.RunAsync(() => connection.DisposeAsync().AsTask()).caf();
      failures.ThrowIfAny("Several outgoing Tessaging connections failed to dispose.");
   }
}
