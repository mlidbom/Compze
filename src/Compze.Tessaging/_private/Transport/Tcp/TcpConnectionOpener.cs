using System.Net.Sockets;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tessaging._internal.Transport;
using Compze.Tessaging._internal.Transport.Tcp;
using Compze.Tessaging._private.Transport.FramedConnections;

namespace Compze.Tessaging._private.Transport.Tcp;

///<summary>The TCP transport's <see cref="IConnectionOpener"/>: connects a socket to the server listening at a<br/>
/// <see cref="TcpAddress"/>, and sets the connection up as <see cref="TcpConnection"/> describes.</summary>
///<remarks>Throws <see cref="NoServerAtAddressException"/> if the TCP connection is refused or the server<br/>
/// fails to respond within <see cref="VanishedMachineDetection.ConnectionTimeout"/>.</remarks>
///<remarks>The connect is a blocking one, so that nothing ever uses the socket asynchronously (see <see cref="IConnectionOpener"/>):<br/>
/// <see cref="TcpConnection.Connect"/>.</remarks>
sealed class TcpConnectionOpener : IConnectionOpener
{
   public Stream OpenConnection(EndpointAddress address, CancellationToken cancellationToken) =>
#pragma warning disable CA2000 // The socket is owned from here on by the stream TcpConnection.CreateNetworkStream returns, which closes it when disposed, and TcpConnection.CreateNetworkStream closes it itself if it fails: an ownership the analyzer cannot follow into NetworkStream.
      TcpConnection.CreateNetworkStream(ConnectSocket(address, cancellationToken));
#pragma warning restore CA2000

   static Socket ConnectSocket(EndpointAddress address, CancellationToken cancellationToken)
   {
      //todo: On a Windows machine with Hyper-V, about one connect or bind in 16,000 fails with SocketError.NoBufferSpaceAvailable although
      //   ports are free, because of a defect in Windows' port tracker, and a second attempt succeeds. Consider one retry on exactly
      //   that error, here and where the server binds its port. Seen on 2026-12-10, in a connection to a DbPool service.
      try
      {
         return TcpConnection.Connect(TcpAddress.GetEndPoint(address), VanishedMachineDetection.ConnectionTimeout, cancellationToken);
      }
      catch(SocketException exception) when(exception.SocketErrorCode == SocketError.ConnectionRefused)
      {
         throw new NoServerAtAddressException($"Nothing listens at {address}: the connection was refused.", exception);
      }
      catch(TimeoutException timeout)
      {
         throw new NoServerAtAddressException($"Nothing responded at {address} within {VanishedMachineDetection.ConnectionTimeout.TotalSeconds:0} seconds.", timeout);
      }
   }
}
