using Compze.Tessaging.Endpoints;
using Compze.Tessaging._internal.TessagesInFlight;
using Compze.Tessaging._private.Transport;
using Compze.Threading;

namespace Compze.Tessaging._private.TessagesInFlight;

class NullOpTessagesInFlightTracker : ITessagesInFlightTracker
{
   public Task AwaitNoTessagesInFlightAsync(WaitTimeout? timeoutOverride) => Task.CompletedTask;
   public void ExactlyOnceBacklogLoadStarted() {}
   public void ExactlyOnceBacklogLoadFinished() {}
   public void ConnectionInstallationStarted(EndpointId peerId) {}
   public void ConnectionInstallationFinished(EndpointId peerId) {}
   public void OutboxNumberingDue() {}
   public void OutboxNumberingRan() {}
   public void QueuedForBestEffortDelivery(TransportTessage.Outgoing transportTessage, EndpointId remoteEndpointId) {}
   public void QueuedForExactlyOnceDelivery(TransportTessage.Outgoing transportTessage, EndpointId receiverId, TessageHolderStep deliveryStreamStep) {}
   public void ExactlyOnceDeliveryCompleted(TransportTessage.Outgoing transportTessage, EndpointId receiverId) {}
   public void EnqueuedForHandling(TransportTessage.Incoming tessage, EndpointId handlingEndpointId, TessageHolderStep? handlingStep) {}
   public void HandlingEnded(TransportTessage.Incoming tessage, EndpointId handlingEndpointId, Exception? exception) {}
   public void HandlingAttemptFailed(TransportTessage.Incoming tessage, EndpointId handlingEndpointId, Exception exception) {}
   public void BestEffortDeliveryEnded(TransportTessage.Outgoing transportTessage, EndpointId remoteEndpointId) {}
   public void TeventObservationQueued(Type wrapperTeventType) {}
   public void TeventObservationDispatched(Type wrapperTeventType) {}
}
