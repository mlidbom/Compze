using Compze.Tessaging._internal.Transport;

namespace Compze.Tessaging._private.Transport;

///<summary>Executes an admitted transport request. A typermedia <paramref name="call"/> follows its caller's
/// lifetime. <paramref name="endpointForcedStop"/> belongs to the receiver and survives the sender disconnecting.</summary>
delegate Task<string> TransportRequestHandler(TransportRequest request, RemoteCallLifetime? call, CancellationToken endpointForcedStop);
