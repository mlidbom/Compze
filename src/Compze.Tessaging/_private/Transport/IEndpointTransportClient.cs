using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tessaging._internal.Transport;

namespace Compze.Tessaging._private.Transport;

///<summary>The client side of the endpoint transport: sends one <see cref="TransportRequest"/> to the transport server<br/>
/// (<see cref="IEndpointTransportServer"/>) of the endpoint at an <see cref="EndpointAddress"/> and returns the response payload.<br/>
/// Every conversation with a remote endpoint — tessaging, typermedia, endpoint discovery — travels through this one client;<br/>
/// the protocol difference between named pipes, TCP and HTTP lives entirely in its implementations.</summary>
///<remarks>A failed exchange surfaces as <see cref="PeerExchangeFailedException"/>. Discovery and delivery handle it here.<br/>
/// The navigator and explicit client expose its caller exception.</remarks>
interface IEndpointTransportClient
{
   Task<string> SendAsync(TransportRequest request, EndpointAddress address, CancellationToken cancellationToken = default);

   ///<summary>Sends <paramref name="request"/> as <see cref="SendAsync"/> does, and waits on the calling thread for the response,<br/>
   /// with calls that need no thread-pool thread: what a synchronous remote call sends through.</summary>
   string Send(TransportRequest request, EndpointAddress address, CancellationToken cancellationToken = default);
}
