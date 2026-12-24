using Compze.Internals.Contracts;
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
   internal bool ConsumeRediscoveryRequest() => _bestEffortStream.ConsumeRediscoveryRequest();

   ///<summary>Whether the router sends tueries and typermedia tommands over this connection. The delivery streams don't depend on it: each has<br/>
   /// its own handling of an endpoint that stops or can't be reached. The router reads and changes it while holding its monitor.</summary>
   internal bool IsOpenForCalls => !_isClosedForCalls && !_areCallsSuspended;
   bool _isClosedForCalls;
   bool _areCallsSuspended;

   ///<summary>For good: the endpoint's process has rejected a call because it is stopping.</summary>
   internal void CloseForCalls() => _isClosedForCalls = true;

   ///<summary>Until <see cref="ResumeCalls"/>: a call couldn't reach the endpoint's process.</summary>
   internal void SuspendCalls() => _areCallsSuspended = true;
   internal void ResumeCalls() => _areCallsSuspended = false;

   readonly ITessagesInFlightTracker _tessagesInFlightTracker;
   readonly ITransportMessagePoster _transportMessagePoster;
   readonly IEndpointInformationQueryTransport _endpointDiscoveryQueryTransport;
   readonly ITaskRunner _taskRunner;

   readonly ExactlyOnceDeliveryStream? _exactlyOnceStream;
   readonly BestEffortDeliveryStream _bestEffortStream;
   readonly CancellationTokenSource _cancellationSource = new();
   bool _deliveryRunning;
   ///<summary>Whether the tessages-in-flight tracker counts this connection as being installed (<see cref="StartInstallation"/>).</summary>
   bool _isInstalling;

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
      _bestEffortStream = bestEffortStreamFactory.Create(this);
      _exactlyOnceStream = exactlyOnceStreamFactory?.Create(this);
   }

   public async Task InitAsync(CancellationToken cancellationToken) =>
      EndpointInformation = await _endpointDiscoveryQueryTransport.GetAsync(new EndpointInformationQuery(), RemoteAddress, cancellationToken).caf();

   internal void EnqueueForExactlyOnceDelivery(TransportTessage.Outgoing tessage)
   {
      State.Assert(_exactlyOnceStream is not null, () => "An exactly-once delivery reached a connection that carries no exactly-once stream. Only the outbox sends exactly-once, and the wiring that registers the outbox is the wiring that grants every connection its exactly-once stream — this endpoint wires neither.");

      _exactlyOnceStream!.Enqueue([tessage]);
   }

   ///<summary>Tracks installation as work in flight from before the peer is recorded until delivery starts<br/>
   /// or the connection is disposed. Publications can target the peer during this interval.</summary>
   internal void StartInstallation()
   {
      State.Assert(!Interlocked.Exchange(ref _isInstalling, true), () => "A connection is installed once.");
      _tessagesInFlightTracker.ConnectionInstallationStarted(EndpointInformation.Id);
   }

   void FinishInstallation()
   {
      if(Interlocked.Exchange(ref _isInstalling, false)) _tessagesInFlightTracker.ConnectionInstallationFinished(EndpointInformation.Id);
   }

   ///<summary>Starts the delivery streams, and so ends the install: the exactly-once stream counts what it owes the peer from its<br/>
   /// start.</summary>
   public void StartDelivery()
   {
      _deliveryRunning = true;
      _bestEffortStream.Start();
      _exactlyOnceStream?.Start();
      FinishInstallation();
   }

   ///<summary>Stops this connection being the peer's delivery path and requests shutdown of its send loops, without waiting for them to<br/>
   /// end: brief, so the router does it while holding its monitor. <see cref="AwaitDeliveryStoppedAsync"/> waits for the loops.</summary>
   public void RequestDeliveryStop()
   {
      if(!_deliveryRunning) return;

      _deliveryRunning = false;
      this.Log().Info($"Stopping delivery to endpoint {EndpointInformation.Id}...");
      //Before the cancellation, and before the loops are joined: this connection stops being the peer's delivery path here, so
      //here is where its queue must stop accepting - not whenever the send loop's thread gets round to noticing it was cancelled.
      _bestEffortStream.DetachFromPeerQueue();
      _cancellationSource.Cancel();
   }

   ///<summary>Waits without blocking a thread for the send loops to stop. Endpoint shutdown bounds the wait.</summary>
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
      FinishInstallation();
      RequestDeliveryStop();
      await AwaitDeliveryStoppedAsync().caf();
      _cancellationSource.Dispose();
      _exactlyOnceStream?.Dispose();
   }
}
