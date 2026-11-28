using Compze.Tessaging.Endpoints;
using Compze.Tessaging._internal.TessagesInFlight;
using Compze.Tessaging._private.Transport;
using Compze.Threading;

namespace Compze.Tessaging._private.TessagesInFlight;

class NullOpTessagesInFlightTracker : ITessagesInFlightTracker
{
   public IReadOnlyList<Exception> GetExceptions() => [];
   public void SendingTessageOnTransport(TransportTessage.OutGoing transportTessage, EndpointId remoteEndpointId) {}
   public Task AwaitNoTessagesInFlightAsync(WaitTimeout? timeoutOverride) => Task.CompletedTask;
   public void DoneWith(TransportTessage.InComing tessage, EndpointId handlingEndpointId, Exception? exception) {}
   public void AdmittedTessageSentToItself(TransportTessage.InComing tessage, EndpointId endpointId) {}
   public void FailedTry(TransportTessage.InComing tessage, EndpointId handlingEndpointId, Exception exception) {}
   public void Retried(TransportTessage.InComing tessage, EndpointId handlingEndpointId) {}
   public void DroppedBeforeDelivery(TransportTessage.OutGoing transportTessage, EndpointId remoteEndpointId) {}
   public void TeventObservationQueued(Type wrapperTeventType) {}
   public void TeventObservationDispatched(Type wrapperTeventType) {}
}
