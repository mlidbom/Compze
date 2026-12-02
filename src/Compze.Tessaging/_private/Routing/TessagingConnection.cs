using Compze.Contracts;
using Compze.Internals.Logging;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tessaging._internal.TessagesInFlight;
using Compze.Tessaging._private.SystemCE.ThreadingCE;
using Compze.Tessaging.TessageBus._internal;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging._private.Transport;
using Compze.Tessaging._private.Transport.Advertisement;

namespace Compze.Tessaging._private.Routing;

partial class TessagingConnection : ITessagingInboxConnection, IDisposable, IAsyncDisposable
{
   public EndpointInformation EndpointInformation { get; private set; } = null!;

   ///<summary>The address this connection delivers to — the endpoint's location when the connection was made; the endpoint's identity is <see cref="EndpointInformation"/>'s id.</summary>
   internal EndpointAddress RemoteAddress { get; }

   readonly ITessagesInFlightTracker _tessagesInFlightTracker;
   readonly ITessagingSerializer _serializer;
   readonly ITransportMessagePoster _transportMessagePoster;
   readonly IEndpointInformationQueryTransport _endpointDiscoveryQueryTransport;
   readonly ITaskRunner _taskRunner;

   readonly ExactlyOnceDeliveryStream? _exactlyOnceStream;
   readonly BestEffortDeliveryStream _bestEffortStream;
   readonly CancellationTokenSource _cancellationSource = new();
   bool _deliveryRunning;

   internal TessagingConnection(ITessagesInFlightTracker tessagesInFlightTracker,
                                EndpointAddress remoteAddress,
                                ITessagingSerializer serializer,
                                ITransportMessagePoster transportMessagePoster,
                                IEndpointInformationQueryTransport endpointDiscoveryQueryTransport,
                                BestEffortDeliveryStream.Factory bestEffortStreamFactory,
                                ExactlyOnceDeliveryStream.Factory? exactlyOnceStreamFactory,
                                ITaskRunner taskRunner)
   {
      _tessagesInFlightTracker = tessagesInFlightTracker;
      RemoteAddress = remoteAddress;
      _serializer = serializer;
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

   public void EnqueueForExactlyOnceDelivery(TransportTessage.OutGoing tessage)
   {
      State.Assert(_exactlyOnceStream is not null, () => "An exactly-once delivery reached a connection that carries no exactly-once stream. Only the outbox sends exactly-once, and the wiring that registers the outbox is the wiring that grants every connection its exactly-once stream — this endpoint wires neither.");

      _exactlyOnceStream!.Enqueue(tessage);
   }

   public void StartDelivery()
   {
      _deliveryRunning = true;
      //The best-effort stream first: its start touches no storage, while the exactly-once stream's loads its backlog, which can
      //fail. Such a failure is fatal, and leaves a connection whose stop finds what it stops: the peer's queue attached, and a
      //send loop to cancel.
      _bestEffortStream.Start();
      _exactlyOnceStream?.Start();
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
   public async Task AwaitDeliveryStoppedAsync()
   {
      await Task.WhenAll(_exactlyOnceStream?.AwaitSendLoopTerminationAsync() ?? Task.CompletedTask, _bestEffortStream.AwaitSendLoopTerminationAsync()).caf();
   }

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
      BeginStoppingDelivery();
      await AwaitDeliveryStoppedAsync().caf();
      ReleaseResources();
   }

   ///<summary>For the router's paths that dispose a connection while holding its monitor: a connection whose delivery never<br/>
   /// started, or one that already stopped, has no send loop to wait for, so only the replacement of a live connection blocks.</summary>
   public void Dispose()
   {
      BeginStoppingDelivery();
      //todo:urgent: a synchronous wait on asynchronous work, through WaitUnwrappingException, which VSTHRD002 can't see: it
      //   holds this thread, and stalls while the thread pool is busy. See
      //   dev_docs/TODO/synchronous-paths-that-need-a-free-thread-pool-thread.md (Magnus, 2026-11-24).
      AwaitDeliveryStoppedAsync().WaitAsync(5.Seconds()).WaitUnwrappingException();
      ReleaseResources();
   }

   void ReleaseResources()
   {
      _cancellationSource.Dispose();
      _exactlyOnceStream?.Dispose();
   }
}
