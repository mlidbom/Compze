using Compze.Tessaging.Endpoints;
using Compze.Tessaging._internal.TessagesInFlight;
using Compze.Tessaging._private.Transport;
using Compze.Threading;

namespace Compze.Tessaging._private.TessagesInFlight;

class NullOpTessagesInFlightTracker : ITessagesInFlightTracker
{
   public Task AwaitNoTessagesInFlightAsync(WaitTimeout? timeoutOverride) => Task.CompletedTask;
   public void BeganLoadingExactlyOnceBacklog() {}
   public void FinishedLoadingExactlyOnceBacklog() {}
   public void BeganInstallingAConnectionTo(EndpointId peerId) {}
   public void FinishedInstallingAConnectionTo(EndpointId peerId) {}
   public void OutboxNumberingDue() {}
   public void OutboxNumberingRan() {}
   public void QueuedForBestEffortDelivery(TransportTessage.OutGoing transportTessage, EndpointId remoteEndpointId) {}
   public void QueuedForExactlyOnceDelivery(TransportTessage.OutGoing transportTessage, EndpointId receiverId, TessageHolderStep deliveryStreamsStep) {}
   public void ExactlyOnceDeliveryCompleted(TransportTessage.OutGoing transportTessage, EndpointId receiverId) {}
   public void EnqueuedForHandling(TransportTessage.InComing tessage, EndpointId handlingEndpointId, TessageHolderStep? handlingsStep) {}
   public void DoneWith(TransportTessage.InComing tessage, EndpointId handlingEndpointId, Exception? exception) {}
   public void FailedTry(TransportTessage.InComing tessage, EndpointId handlingEndpointId, Exception exception) {}
   public void BestEffortDeliveryEnded(TransportTessage.OutGoing transportTessage, EndpointId remoteEndpointId) {}
   public void TeventObservationQueued(Type wrapperTeventType) {}
   public void TeventObservationDispatched(Type wrapperTeventType) {}
}
