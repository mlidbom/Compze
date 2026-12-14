using Compze.Contracts;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Logging;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.SystemCE.CollectionsCE.GenericCE;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tessaging.Endpoints.Discovery._internal;
using Compze.Tessaging.Endpoints.Discovery._private;
using Compze.Tessaging.Endpoints._private;
using Compze.Tessaging.Engine.HandlerRegistration;
using Compze.Tessaging._internal.TessagesInFlight;
using Compze.Tessaging.Peers._internal;
using Compze.Tessaging._private.SystemCE.ThreadingCE;
using Compze.Tessaging.TessageBus._internal;
using Compze.Tessaging.TessageTypes;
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

class TessagingRouter : ITessagingRouter, IDisposable
{
   public static void RegisterWith(IComponentRegistrar registrar)
      => registrar.Register(Singleton.For<ITessagingRouter>().CreatedBy(
            (ITessagesInFlightTracker tessagesInFlightTracker, ITypeMap typeMap, ITessagingSerializer serializer, ITransportMessagePoster transportMessagePoster, IEndpointInformationQueryTransport endpointDiscoveryQueryTransport, TessagingConnection.BestEffortDeliveryStream.Factory bestEffortStreamFactory, IComponentSet<TessagingConnection.ExactlyOnceDeliveryStream.Factory> exactlyOnceStreamFactory, IPeerRegistry peerRegistry, EndpointConfiguration configuration, EndpointInstance instance, ITaskRunner taskRunner, FatalFailures fatalFailures)
               => new TessagingRouter(tessagesInFlightTracker, typeMap, serializer, transportMessagePoster, endpointDiscoveryQueryTransport, bestEffortStreamFactory, exactlyOnceStreamFactory, peerRegistry, configuration, instance, taskRunner, fatalFailures)));

   ///<summary>How long a reconciliation pass waits for a registry change signal before running anyway. The signal makes announced<br/>
   /// and retracted endpoints propagate at signal latency; this periodic pass exists for what no signal can carry — a crashed<br/>
   /// process's addresses disappearing (a crash signals nothing) and retrying connections that failed.</summary>
   static readonly TimeSpan ReconcileLivenessInterval = TimeSpan.FromSeconds(1);

   //Awaitable: releasing an update lock wakes every condition wait (TryAwaitConnectionsOrPeerMemorySatisfyingAsync), so state
   //mutations take Update and lookups take Read - on this monitor both are exclusive, only the wake-on-release differs.
   readonly IAwaitableMonitor _monitor = IAwaitableMonitor.New();
   readonly ITessagesInFlightTracker _tessagesInFlightTracker;
   readonly ITypeMap _typeMap;
   readonly ITessagingSerializer _serializer;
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
   readonly IFailuresReportedOncePerRunForEach<EndpointAddress> _failuresToConnect;
   ///<summary>The registry's membership at the last reconciliation pass, this endpoint's own address left out: so that the next<br/>
   /// pass forgets the failures to connect to those that left it.</summary>
   HashSet<EndpointAddress> _registeredAddressesAtTheLastPass = [];
   Task? _reconcileLoop;
   IEndpointRegistry? _endpointRegistry;
   EndpointAddress? _ownAddress;
   EndpointAddressAnnouncement? _ownAnnouncement;

   bool _deliveryStarted;
   bool _stopped;
   bool _disposed;

   readonly Dictionary<EndpointId, TessagingConnection> _connections = new();
   readonly Dictionary<EndpointAddress, RegisteredEndpointOfAnotherProtocolVersion> _registeredEndpointsOfAnotherProtocolVersion = new();
   readonly Dictionary<Type, TessagingConnection> _tommandHandlerRoutes = new();
   //Multi-entry, deliberately: several live endpoints advertising one typermedia type is a diagnosable send-time condition
   //(MultipleHandlersForTypermediaTypeException), never a rebuild failure and never a silent pick.
   readonly Dictionary<Type, List<TessagingConnection>> _typermediaHandlerRoutes = new();
   readonly List<(Type TeventType, TessagingConnection Connection)> _teventSubscriberRoutes = [];
   readonly Dictionary<Type, IReadOnlyList<TessagingConnection>> _teventSubscriberRouteCache = new();

   TessagingRouter(ITessagesInFlightTracker tessagesInFlightTracker, ITypeMap typeMap, ITessagingSerializer serializer, ITransportMessagePoster transportMessagePoster, IEndpointInformationQueryTransport endpointDiscoveryQueryTransport, TessagingConnection.BestEffortDeliveryStream.Factory bestEffortStreamFactory, IEnumerable<TessagingConnection.ExactlyOnceDeliveryStream.Factory> exactlyOnceStreamFactory, IPeerRegistry peerRegistry, EndpointConfiguration configuration, EndpointInstance instance, ITaskRunner taskRunner, FatalFailures fatalFailures)
   {
      _tessagesInFlightTracker = tessagesInFlightTracker;
      _typeMap = typeMap;
      _serializer = serializer;
      _transportMessagePoster = transportMessagePoster;
      _endpointDiscoveryQueryTransport = endpointDiscoveryQueryTransport;
      _bestEffortStreamFactory = bestEffortStreamFactory;
      _exactlyOnceStreamFactory = exactlyOnceStreamFactory.SingleOrDefault();
      _peerRegistry = peerRegistry;
      _configuration = configuration;
      _instance = instance;
      _taskRunner = taskRunner;
      _fatalFailures = fatalFailures;
      _failuresToConnect = IFailuresReportedOncePerRunForEach.New<EndpointAddress>(
         reportAFailure: (address, failure) => this.Log().Warning(failure, $"Connecting to registered endpoint address {address.Uri} failed; will retry on each reconciliation pass, and the log reports again only a failure that differs, and the connection that succeeds."),
         reportTheRecovery: address => this.Log().Info($"Connecting to registered endpoint address {address.Uri} succeeds again."));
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
   /// crosses the wire, because the roster serves in-roster tommands inline, the endpoint's own tevent subscriptions by<br/>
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
      ForgetEndpointsOfAnotherProtocolVersionThatLeftTheRegistry(desiredAddresses);
      ForgetTheFailuresToConnectToTheAddressesThatLeftTheRegistry(desiredAddresses);

      var (addressesToConnect, connectionsToDrop) = _monitor.Read<(List<(EndpointAddress, TessagingConnection?)>, List<TessagingConnection>)>(() =>
      {
         if(_stopped) return ([], []);
         var byAddress = _connections.Values.ToDictionary(it => it.RemoteAddress);
         List<(EndpointAddress, TessagingConnection?)> toDiscover = [];
         foreach(var address in desiredAddresses)
            if(!byAddress.TryGetValue(address, out var current) || current.TakeRediscoveryRequest())
               toDiscover.Add((address, current));
         return (toDiscover, [.._connections.Values.Where(it => !desiredAddresses.Contains(it.RemoteAddress))]);
      });

      //An endpoint whose address left the registry is gone (stopped, or crashed and pruned by liveness). Its undelivered
      //tessages stay in the outbox's storage - exactly-once means they wait for the endpoint's return, and the connection
      //created when it returns loads them, in send order.
      foreach(var connection in connectionsToDrop)
         await DropConnectionAsync(connection).caf();

      foreach(var (address, current) in addressesToConnect)
      {
         try
         {
            await ConnectAsync(address, current, cancellationToken).caf();
            _failuresToConnect.ARoundSucceeded(address);
         }
         //Topology churn, not a bug: a listed address may have just crashed (the liveness filter has not pruned it yet) or not
         //be listening yet, or the endpoint there failed answering, which is that endpoint's to handle. The next pass retries;
         //a persistent failure is logged once per run of failures. Any other failure is this endpoint's own, and fatal.
         catch(PeerExchangeFailedException exception)
         {
            if(exception.CallerException.InnerException is EndpointSpeaksAnotherProtocolVersionException whatTheTransportFound)
               RememberEndpointOfAnotherProtocolVersion(address, whatTheTransportFound);
            _failuresToConnect.Report(address, exception);
         }
      }
   }

   public IReadOnlyList<RegisteredEndpointOfAnotherProtocolVersion> RegisteredEndpointsOfAnotherProtocolVersion =>
      _monitor.Read<IReadOnlyList<RegisteredEndpointOfAnotherProtocolVersion>>(() => [.._registeredEndpointsOfAnotherProtocolVersion.Values]);

   //Both take the update lock only when there is something to change: releasing it wakes every waiting send, and each
   //reconciliation pass gets here.
   void RememberEndpointOfAnotherProtocolVersion(EndpointAddress address, EndpointSpeaksAnotherProtocolVersionException whatTheTransportFound)
   {
      if(_monitor.Read(() => _registeredEndpointsOfAnotherProtocolVersion.ContainsKey(address))) return;
      _monitor.Update(() => _registeredEndpointsOfAnotherProtocolVersion[address] = new RegisteredEndpointOfAnotherProtocolVersion(address, whatTheTransportFound));
   }

   void ForgetEndpointsOfAnotherProtocolVersionThatLeftTheRegistry(HashSet<EndpointAddress> registeredAddresses)
   {
      var addressesThatLeft = _monitor.Read(() => _registeredEndpointsOfAnotherProtocolVersion.Keys.Where(address => !registeredAddresses.Contains(address)).ToList());
      if(addressesThatLeft.Count == 0) return;
      _monitor.Update(() => addressesThatLeft.ForEach(address => _registeredEndpointsOfAnotherProtocolVersion.Remove(address)));
   }

   ///<summary>Forgets the failures to connect to each address that has left the registry since the last pass: a run of failures to<br/>
   /// connect to an address that comes back begins anew, and one that never does takes no room.</summary>
   void ForgetTheFailuresToConnectToTheAddressesThatLeftTheRegistry(HashSet<EndpointAddress> registeredAddresses)
   {
      foreach(var address in _registeredAddressesAtTheLastPass.Where(address => !registeredAddresses.Contains(address)))
         _failuresToConnect.Forget(address);
      _registeredAddressesAtTheLastPass = registeredAddresses;
   }

   async Task DropConnectionAsync(TessagingConnection connection)
   {
      _monitor.Update(() =>
      {
         connection.BeginStoppingDelivery();
         _connections.Remove(connection.EndpointInformation.Id);
         RebuildRoutes();
      });
      //Awaited outside the monitor, so the router's lookups don't wait for the send loops to wind down, and no thread is held
      //while they do. Awaited before the reconciliation pass connects anyone, so a connection to the same endpoint made by a
      //later pass never delivers while this one's loops still run.
      await connection.RetireAsync(_fatalFailures).caf();
   }

   async Task ConnectAsync(EndpointAddress remoteEndpointAddress, TessagingConnection? previouslyInstalledAtAddress, CancellationToken cancellationToken)
   {
#pragma warning disable CA2000//We are passing this disposable into a collection that we track disposal for
      var connection = new TessagingConnection(_tessagesInFlightTracker, remoteEndpointAddress, _serializer, _transportMessagePoster, _endpointDiscoveryQueryTransport, _bestEffortStreamFactory, _exactlyOnceStreamFactory, _taskRunner);
#pragma warning restore CA2000

      //Peer memory is recorded on every advertisement fetch: first contact creates the peer, a re-fetch replaces its stored
      //advertisement (see src/Compze.Tessaging/dev_docs/peers.md).
      try
      {
         await connection.InitAsync(cancellationToken).caf();
         if(previouslyInstalledAtAddress?.EndpointInformation.HasSameAdvertisedIdentityAs(connection.EndpointInformation) == true)
         {
            // A delayed hint from a retired subscriber must not disturb the installed streams or discard their queued tail.
            await connection.DisposeAsync().caf();
            return;
         }

         //Another instance of this endpoint is never a peer: it is never connected to, nor remembered.
         if(connection.EndpointInformation.Id == _instance.Endpoint)
         {
            MeetAnotherInstanceOfThisEndpoint(connection.EndpointInformation.Instance, remoteEndpointAddress);
            await connection.DisposeAsync().caf();
            return;
         }

         await _peerRegistry.RecordAdvertisementAsync(connection.EndpointInformation, cancellationToken).caf();
         if(previouslyInstalledAtAddress != null)
            await DropConnectionAsync(previouslyInstalledAtAddress).caf();
      }
      catch
      {
         //The reconciliation pass retries the whole connect: an unrecorded advertisement must not leave a live connection behind, or no later pass would ever record it.
         await connection.DisposeAsync().caf();
         throw;
      }

      _monitor.Update(() =>
      {
         if(_stopped) //A reconciliation pass racing shutdown: the router is no longer connecting to anyone.
         {
            connection.Dispose();
            return;
         }

         var endpointId = connection.EndpointInformation.Id;
         if(_connections.TryGetValue(endpointId, out var existingConnection))
         {
            //The endpoint restarted at a new address (addresses are per-instance; identity is the EndpointId): replace the
            //connection. The new connection loads the endpoint's undelivered backlog when its delivery starts, so the
            //backlog follows the endpoint to its new address.
            //performance: disposing the replaced connection joins its send loops here, blocking this thread - a thread-pool thread
            //   - inside the monitor, for up to 5 seconds. Deliberately, unlike the drop and the stop: the old loops end
            //   before the new connection starts loading its backlog. Waiting outside the monitor would
            //   either leave the endpoint with no connection for the wait, and best-effort tevents for a peer they are not queued
            //   for would be dropped, or let the old and the new connection's loops deliver to the endpoint at once, which the
            //   delivery-stream ordering has not been walked through for. Only an endpoint restarting at a new address gets here.
            existingConnection.Dispose();
            _connections[endpointId] = connection;
            RebuildRoutes();
         }
         else
         {
            _connections.Add(endpointId, connection);
            RegisterRoutes(connection);
         }

         //Install the route before starting the backlog read. A commit-time lookup that missed the route committed
         //before this point, so the read sees its row. A lookup that finds the route enqueues directly. The send
         //loop loads the whole backlog before sending its first head, and collapses both offers of one sequence.
         if(_deliveryStarted) connection.StartDelivery();
      });
   }

   ///<summary>Decides what this endpoint does on meeting <paramref name="other"/>, another instance of itself, at<br/>
   /// <paramref name="address"/>: the registry lists it, so they overlap, as in a handover to a new process. The older of a<br/>
   /// best-effort endpoint's two instances stops, and the newer runs on, announcing its address again so that a registry that<br/>
   /// lists one address for an endpoint lists the newer one, where the older one then meets it. Both instances decide by the<br/>
   /// same order (<see cref="EndpointInstance.StartedAfter"/>), so never both stop, nor both run on.</summary>
   ///<remarks>The order is that of when each instance started, by the clock of its own machine. When the two clocks differ by<br/>
   /// more than the time between the two starts, or one machine's clock was set back by more than that between them, the<br/>
   /// instance that actually started last is the one that stops. It says so, naming the other, and subscribers order the two<br/>
   /// instances' tevents by the same order, so none are handled out of order: see<br/>
   /// <c>src/Compze.Tessaging/dev_docs/when-two-instances-of-an-endpoint-meet.md</c>.</remarks>
   ///<remarks>An exactly-once endpoint runs in exactly one process at a time: its process lock refuses a second instance at<br/>
   /// its start. Meeting another instance means the two keep their state in different domain databases, a misconfiguration,<br/>
   /// and whichever instance meets the other stops.</remarks>
   void MeetAnotherInstanceOfThisEndpoint(EndpointInstance other, EndpointAddress address)
   {
      State.Assert(other != _instance, $"Endpoint '{_configuration.Name}' ({_configuration.Id}) connected to itself at {address.Uri}: the address it announced is not the address its transport server listens at.");
      State.Assert(!HasExactlyOnceDelivery,
                   $"The endpoint at {address.Uri} answered discovery with this endpoint's own identity ({_configuration.Id}): another process is running under this endpoint's EndpointId, and an endpoint runs in exactly one process at a time.");
      if(other.StartedAfter(_instance)) throw new EndpointSupersededByANewerInstanceException(_configuration, _instance, other, address);

      this.Log().Info($"Endpoint '{_configuration.Name}' ({_configuration.Id}) met an older instance of itself, {other.Id}, at {address.Uri}, and announces its own address again, so that the older instance meets this one and stops.");
      _ownAnnouncement!.AnnounceAgainUnlessRetracted();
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
      reportStopPhase("waiting for connection reconciliation to finish");
      if(_reconcileLoop is not null) await _reconcileLoop.caf();
      reportStopPhase("signalling outgoing delivery streams to stop");
      var stoppingConnections = _monitor.Update(() =>
      {
         _deliveryStarted = false;
         foreach(var connection in _connections.Values)
            connection.BeginStoppingDelivery();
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
      _teventSubscriberRoutes.Clear();
      _teventSubscriberRouteCache.Clear();
      foreach(var connection in _connections.Values)
         RegisterRoutes(connection);
   }

   ///<summary>Builds a route for every type of <paramref name="connection"/>'s advertisement that this endpoint maps — an<br/>
   /// advertised type no route serves would be a silently dead subscription, so anything unroutable is asserted against<br/>
   /// (<see cref="ResolvedAdvertisement"/>), and what this endpoint doesn't map can match nothing it sends or publishes. The<br/>
   /// advertising endpoint's <see cref="TessageHandlerRoster"/> asserts the same soundness when its advertisement is first<br/>
   /// computed, where a violation fails loudest.</summary>
   void RegisterRoutes(TessagingConnection connection)
   {
      var advertisement = new ResolvedAdvertisement(connection.EndpointInformation, _typeMap);
      advertisement.TeventSubscriptions.ForEach(subscription => _teventSubscriberRoutes.Add((subscription, connection)));
      advertisement.TypermediaTommands.Concat(advertisement.Tueries).ForEach(typermediaType => _typermediaHandlerRoutes.GetOrAdd(typermediaType, () => []).Add(connection));
      advertisement.DurableTommands.ForEach(tommandType => _tommandHandlerRoutes.Add(tommandType, connection));

      _teventSubscriberRouteCache.Clear();
   }

   //Update, not Read, deliberately: waiters must wake to observe the stop - their conditions' lookups assert against it, which
   //is how a shutdown propagates out of a wait immediately.
   public void Stop() => _monitor.Update(() => _stopped = true);

   ContractAsserter AssertNotStopped() => State.Assert(!_stopped, () => "router is stopped");

   public bool HasLiveConnectionTo(EndpointId endpointId) => _monitor.Read(() => _connections.ContainsKey(endpointId));

   public ITessagingInboxConnection? LiveConnectionToHandlerFor(Type tommandType) =>
      _monitor.Read(() =>
         AssertNotStopped().__(() => _tommandHandlerRoutes.GetValueOrDefault(tommandType)));

   public IReadOnlyList<TypermediaRoute> TypermediaRoutesFor(Type tessageType) =>
      _monitor.Read(() =>
      {
         AssertNotStopped();
         State.Assert(_endpointRegistry is not null,
                      () => "Remote typermedia navigation requires the registry the endpoint discovers other endpoints through — declare DiscoverEndpointsThrough/ParticipateIn on the endpoint's distributed feature. (An external client application navigates explicitly known addresses through the typermedia client router instead.)");
         return _typermediaHandlerRoutes.TryGetValue(tessageType, out var connections)
                   ? (IReadOnlyList<TypermediaRoute>)[..connections.Select(connection => new TypermediaRoute(connection.EndpointInformation.Id, connection.RemoteAddress))]
                   : [];
      });

   public ITessagingInboxConnection? LiveConnectionToHandlerForACommittedTommand(Type tommandType) =>
      _monitor.Read(() => _stopped ? null : _tommandHandlerRoutes.GetValueOrDefault(tommandType));

   //Read despite the cache fill below: this monitor's read lock is exclusive, so the fill is safe, and a cache fill changes no
   //state a condition wait watches, so it must not wake the waiters the way an update-lock release would.
   public IReadOnlyList<ITessagingInboxConnection> SubscriberConnectionsForACommittedTevent(IPublisherTevent<IRemotableTevent> wrappedTevent) =>
      _monitor.Read(() =>
      {
         if(_stopped) return [];
         var wrapperTeventType = wrappedTevent.GetType();
         if(_teventSubscriberRouteCache.TryGetValue(wrapperTeventType, out var cached)) return cached;

         cached = [.._teventSubscriberRoutes
                    .Where(route => route.TeventType.IsInstanceOfType(wrappedTevent))
                    .Select(route => route.Connection)
                    .Distinct()]; //An endpoint is one subscriber however many of its advertised subscriptions match: it receives the tevent once and its own registry fans out to every matching handler.
         _teventSubscriberRouteCache[wrapperTeventType] = cached;
         return cached;
      });

   //The condition may call this router's own lookups: the monitor is reentrant, and the condition always runs on the thread
   //holding the monitor's lock - whichever thread the wait resumes on - so the nested lock acquisitions are balanced re-entries,
   //never contention.
   public async Task<bool> TryAwaitConnectionsOrPeerMemorySatisfyingAsync(Func<bool> condition, WaitTimeout patience, CancellationToken cancellationToken = default) =>
      await _monitor.TryAwaitAsync(condition, cancellationToken, waitTimeout: patience).caf();

   public bool TryAwaitConnectionsOrPeerMemorySatisfying(Func<bool> condition, WaitTimeout patience, CancellationToken cancellationToken = default) =>
      _monitor.TryAwait(condition, cancellationToken, waitTimeout: patience);

   public void Dispose()
   {
      var alreadyDisposed = false;
      _monitor.Update(() =>
      {
         alreadyDisposed = _disposed;
         _disposed = true;
         _stopped = true;
      });
      if(alreadyDisposed) return;

      _reconcileLoopCancellation.Cancel();
      //Awaited outside the monitor: a reconciliation pass in flight takes the monitor to finish, so waiting for the loop while holding it would deadlock.
      //todo:urgent: a synchronous wait on asynchronous work, through WaitUnwrappingException, which VSTHRD002 can't see: it
      //   holds this thread, and stalls while the thread pool is busy. See
      //   dev_docs/TODO/synchronous-paths-that-need-a-free-thread-pool-thread.md (Magnus, 2026-11-24).
      _reconcileLoop?.WaitUnwrappingException();
      _reconcileLoopCancellation.Dispose();

      _monitor.Update(() => _connections.Values.DisposeAll());
   }
}
