using System.Net.Sockets;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tessaging._internal.Transport;
using Compze.Tessaging._internal.Transport.Tcp;
using Compze.Tessaging._private.Transport.FramedConnections;

namespace Compze.Tessaging._private.Transport.Tcp;

///<summary>The TCP transport's <see cref="IConnectionOpener"/>: connects a socket to the server listening at a<br/>
/// <see cref="TcpAddress"/>, and sets the connection up as <see cref="TcpConnection"/> describes.</summary>
///<remarks>It finds that no server is at the address, and throws a <see cref="NoServerAtTheAddressException"/>, in two<br/>
/// ways. The connect is refused: the machine is there, and says that nothing listens at the port. Or nothing answers<br/>
/// the connect within <see cref="VanishedMachineDetection.PatienceForTheConnect"/>: the machine is paused, turned off or cut off from the<br/>
/// network, or a firewall drops the connect. The operating system would wait far longer than the transport should before<br/>
/// it gives up on a connect that nothing answers.</remarks>
///<remarks>The connect is a blocking one, so that nothing ever uses the socket asynchronously (see <see cref="IConnectionOpener"/>).<br/>
/// Disposing the socket is what ends it early, when the patience runs out or the caller cancels: the way .NET's own<br/>
/// <c>HttpConnectionPool</c> ends a synchronous connect. The <see cref="PoolFreeTimer"/> keeps the patience.</remarks>
sealed class TcpConnectionOpener : IConnectionOpener
{
   public Stream OpenConnection(EndpointAddress address, CancellationToken cancellationToken) =>
#pragma warning disable CA2000 // The socket is owned from here on by the stream StreamOver returns, which closes it when disposed, and StreamOver closes it itself if it fails: an ownership the analyzer cannot follow into NetworkStream.
      TcpConnection.StreamOver(SocketConnectedTo(address, cancellationToken));
#pragma warning restore CA2000

   static Socket SocketConnectedTo(EndpointAddress address, CancellationToken cancellationToken)
   {
      var serverListensAt = TcpAddress.IPEndPointFrom(address);
      var socket = new Socket(serverListensAt.AddressFamily, SocketType.Stream, ProtocolType.Tcp);
      using var patienceOrCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
      try
      {
         using(PoolFreeTimer.Schedule(VanishedMachineDetection.PatienceForTheConnect, patienceOrCancellation.Cancel))
         using(patienceOrCancellation.Token.Register(socket.Dispose))
            socket.Connect(serverListensAt);
         return socket;
      }
      catch(SocketException exception) when(exception.SocketErrorCode == SocketError.ConnectionRefused)
      {
         socket.Dispose();
         throw new NoServerAtTheAddressException($"Nothing listens at {address}: the connection was refused.", exception);
      }
      //Disposing the socket under a blocking connect makes it throw one of these two.
      catch(Exception endedEarly) when(endedEarly is SocketException or ObjectDisposedException && patienceOrCancellation.IsCancellationRequested)
      {
         socket.Dispose();
         cancellationToken.ThrowIfCancellationRequested();
         throw new NoServerAtTheAddressException($"Nothing answered at {address} within {VanishedMachineDetection.PatienceForTheConnect.TotalSeconds:0} seconds.", endedEarly);
      }
      catch //Resource cleanup, not handling: the socket never connected, so it is handed to nobody and nothing else will close it.
      {
         socket.Dispose();
         throw;
      }
   }
}
