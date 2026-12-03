using Compze.Tessaging._internal.Transport;

namespace Compze.Tessaging._private.Transport;

///<summary>Executes an admitted transport request on the calling thread, as <see cref="TransportRequestHandler"/> does asynchronously:<br/>
/// for a synchronous call to a type the endpoint serves itself, through its loopback.</summary>
delegate string SynchronousTransportRequestHandler(TransportRequest request, RemoteCallLifetime? call, CancellationToken endpointForcedStop);
