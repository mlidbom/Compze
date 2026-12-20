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
   public void QueuedForBestEffortDelivery(TransportTessage.OutGoing transportTessage, EndpointId remoteEndpointId) {}
   public void QueuedForExactlyOnceDelivery(TransportTessage.OutGoing transportTessage, EndpointId receiverId, TessageHolderStep deliveryStreamStep) {}
   public void ExactlyOnceDeliveryCompleted(TransportTessage.OutGoing transportTessage, EndpointId receiverId) {}
   public void EnqueuedForHandling(TransportTessage.InComing tessage, EndpointId handlingEndpointId, TessageHolderStep? handlingStep) {}
   public void HandlingEnded(TransportTessage.InComing tessage, EndpointId handlingEndpointId, Exception? exception) {}
   public void HandlingAttemptFailed(TransportTessage.InComing tessage, EndpointId handlingEndpointId, Exception exception) {}
   public void BestEffortDeliveryEnded(TransportTessage.OutGoing transportTessage, EndpointId remoteEndpointId) {}
   public void TeventObservationQueued(Type wrapperTeventType) {}
   public void TeventObservationDispatched(Type wrapperTeventType) {}
}
