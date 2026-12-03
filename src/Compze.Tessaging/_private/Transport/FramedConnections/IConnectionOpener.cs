using Compze.Tessaging.Endpoints.Discovery;

namespace Compze.Tessaging._private.Transport.FramedConnections;

///<summary>How a framed-connection transport's client reaches a server: opens a connection, a duplex byte stream, to the<br/>
/// server listening at an <see cref="EndpointAddress"/>. Each framed-connection transport supplies its own. What travels<br/>
/// over the connection once it is open is the same for all of them (<see cref="ExchangeFraming"/>).</summary>
///<remarks>The server's side of the same connection comes from the transport's <see cref="IConnectionListener"/>.</remarks>
interface IConnectionOpener
{
   ///<summary>Opens a connection to the server listening at <paramref name="address"/>, which must be an address of this<br/>
   /// transport. The caller owns the stream it gets, and disposes it.</summary>
   ///<remarks>Throws a <see cref="NoServerAtTheAddressException"/> when it finds that no server is at the address. Any<br/>
   /// other failure says only that this attempt opened no connection, and so does an<br/>
   /// <see cref="OperationCanceledException"/> once <paramref name="cancellationToken"/> is cancelled.</remarks>
   Task<Stream> OpenConnectionAsync(EndpointAddress address, CancellationToken cancellationToken);
}
