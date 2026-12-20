using Compze.Contracts;
using Compze.Internals.Logging;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tessaging._internal.TessagesInFlight;
using Compze.Tessaging._private.SystemBX.ThreadingBX;
using Compze.Tessaging._private.Transport;
using Compze.Tessaging._private.Transport.Advertisement;
using Compze.Threading.Tasks;

namespace Compze.Tessaging._private.Routing;

partial class TessagingConnection : ITessagingInboxConnection, IAsyncDisposable
{
   public EndpointInformation EndpointInformation { get; private set; } = null!;

   ///<summary>The address this connection delivers to — the endpoint's location when the connection was made; the endpoint's identity is <see cref="EndpointInformation"/>'s id.</summary>
   internal EndpointAddress RemoteAddress { get; }
   internal bool TakeRediscoveryRequest() => _bestEffortStream.TakeRediscoveryRequest();

   readonly ITessagesInFlightTracker _tessagesInFlightTracker;
   readonly ITransportMessagePoster _transportMessagePoster;
   readonly IEndpointInformationQueryTransport _endpointDiscoveryQueryTransport;
   readonly ITaskRunner _taskRunner;

   readonly ExactlyOnceDeliveryStream? _exactlyOnceStream;
   readonly BestEffortDeliveryStream _bestEffortStream;
   readonly CancellationTokenSource _cancellationSource = new();
   bool _deliveryRunning;
   ///<summary>Whether the tessages-in-flight tracker counts this connection as being installed (<see cref="BeginInstalling"/>).</summary>
   bool _beingInstalled;

   internal TessagingConnection(ITessagesInFlightTracker tessagesInFlightTracker,
                                EndpointAddress remoteAddress,
                                ITransportMessagePoster transportMessagePoster,
                                IEndpointInformationQueryTransport endpointDiscoveryQueryTransport,
                                BestEffortDeliveryStream.Factory bestEffortStreamFactory,
                                ExactlyOnceDeliveryStream.Factory? exactlyOnceStreamFactory,
                                ITaskRunner taskRunner)
   {
      _tessagesInFlightTracker = tessagesInFlightTracker;
      RemoteAddress = remoteAddress;
      _transportMessagePoster = transportMessagePoster;
      _endpointDiscoveryQueryTransport = endpointDiscoveryQueryTransport;
      _taskRunner = taskRunner;

      //Which delivery streams a connection carries mirrors which delivery machinery the endpoint wires: the best-effort stream -
      //draining the peer's queue in the endpoint's best-effort delivery wiring - is intrinsic to every connection, while the
      //exactly-once stream exists exactly when the outbox's wiring granted the router the factory carrying the storage that backs it.
      _bestEffortStream = bestEffortStreamFactory.CreateFor(this);
      _exactlyOnceStream = exactlyOnceStreamFactory?.CreateFor(this);
   }

   public async Task InitAsync(CancellationToken cancellationToken) =>
      EndpointInformation = await _endpointDiscoveryQueryTransport.GetAsync(new EndpointInformationQuery(), RemoteAddress, cancellationToken).caf();

   internal void EnqueueForExactlyOnceDelivery(TransportTessage.Outgoing tessage)
   {
      State.Assert(_exactlyOnceStream is not null, () => "An exactly-once delivery reached a connection that carries no exactly-once stream. Only the outbox sends exactly-once, and the wiring that registers the outbox is the wiring that grants every connection its exactly-once stream — this endpoint wires neither.");

      _exactlyOnceStream!.Enqueue([tessage]);
   }

   ///<summary>Has the tessages-in-flight tracker count this connection as being installed, until its delivery has started or it is<br/>
   /// disposed. The router begins installing it before it records the peer: from then on, what this endpoint publishes fans out to<br/>
   /// the peer, and reaches no delivery stream until this connection's delivery has started, so that the testing host's wait for<br/>
   /// rest waits through the install.</summary>
   internal void BeginInstalling()
   {
      State.Assert(!Interlocked.Exchange(ref _beingInstalled, true), () => "A connection is installed once.");
      _tessagesInFlightTracker.BeganInstallingAConnectionTo(EndpointInformation.Id);
   }

   void EndInstalling()
   {
      if(Interlocked.Exchange(ref _beingInstalled, false)) _tessagesInFlightTracker.FinishedInstallingAConnectionTo(EndpointInformation.Id);
   }

   ///<summary>Starts the delivery streams, and so ends the install: the exactly-once stream counts what it owes the peer from its<br/>
   /// start.</summary>
   public void StartDelivery()
   {
      _deliveryRunning = true;
      _bestEffortStream.Start();
      _exactlyOnceStream?.Start();
      EndInstalling();
   }

   ///<summary>Stops this connection being the peer's delivery path and tells its send loops to stop, without waiting for them to<br/>
   /// end: brief, so the router does it while holding its monitor. <see cref="AwaitDeliveryStoppedAsync"/> waits for the loops.</summary>
   public void BeginStoppingDelivery()
   {
      if(!_deliveryRunning) return;

      _deliveryRunning = false;
      this.Log().Info($"Stopping delivery to endpoint {EndpointInformation.Id}...");
      //Before the cancellation, and before the loops are joined: this connection stops being the peer's delivery path here, so
      //here is where its queue must stop accepting - not whenever the send loop's thread gets round to noticing it was cancelled.
      _bestEffortStream.DetachFromThePeersQueue();
      _cancellationSource.Cancel();
   }

   ///<summary>Completes once the send loops <see cref="BeginStoppingDelivery"/> told to stop have ended, holding no thread while<br/>
   /// they wind down. Endpoint shutdown owns the bounded wait.</summary>
   public async Task AwaitDeliveryStoppedAsync() =>
      await Task.WhenAll(_exactlyOnceStream?.AwaitSendLoopTerminationAsync() ?? Task.CompletedTask, _bestEffortStream.AwaitSendLoopTerminationAsync()).caf();

   ///<summary>Dropping a connection during reconciliation has a five-second bound before reporting a fatal failure.<br/>
   /// The pass still owns the actual join so shutdown cannot release the retired writer's process lock early.</summary>
   internal async Task RetireAsync(FatalFailures fatalFailures)
   {
      var retiring = DisposeAsync().AsTask();
      try { await retiring.WaitAsync(TimeSpan.FromSeconds(5)).caf(); }
      catch(TimeoutException) when(!retiring.IsCompleted)
      {
         fatalFailures.Report(new TimeoutException($"Delivery to retired endpoint {EndpointInformation.Id} is still running after five seconds."));
         //StopDeliveryAsync joins this reconciliation pass. A fatal timeout must not orphan the retired writer.
         await retiring.caf();
      }
   }

   public async ValueTask DisposeAsync()
   {
      EndInstalling();
      BeginStoppingDelivery();
      await AwaitDeliveryStoppedAsync().caf();
      _cancellationSource.Dispose();
      _exactlyOnceStream?.Dispose();
   }
}
