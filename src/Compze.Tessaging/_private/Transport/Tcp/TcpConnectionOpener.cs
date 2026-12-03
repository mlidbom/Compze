using System.Net.Sockets;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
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
/// network, or a firewall drops the connect. A TCP connect holds no thread while it waits, but the operating system<br/>
/// waits far longer than the transport should before it gives up on one that nothing answers.</remarks>
sealed class TcpConnectionOpener : IConnectionOpener
{
   public async Task<Stream> OpenConnectionAsync(EndpointAddress address, CancellationToken cancellationToken) =>
#pragma warning disable CA2000 // The socket is owned from here on by the stream StreamOver returns, which closes it when disposed, and StreamOver closes it itself if it fails: an ownership the analyzer cannot follow into NetworkStream.
      TcpConnection.StreamOver(await SocketConnectedToAsync(address, cancellationToken).caf());
#pragma warning restore CA2000

   static async Task<Socket> SocketConnectedToAsync(EndpointAddress address, CancellationToken cancellationToken)
   {
      var serverListensAt = TcpAddress.IPEndPointFrom(address);
      var socket = new Socket(serverListensAt.AddressFamily, SocketType.Stream, ProtocolType.Tcp);
      try
      {
         using var patienceOrCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
         patienceOrCancellation.CancelAfter(VanishedMachineDetection.PatienceForTheConnect);
         await socket.ConnectAsync(serverListensAt, patienceOrCancellation.Token).caf();
         return socket;
      }
      catch(OperationCanceledException) when(!cancellationToken.IsCancellationRequested) //Our own patience ended the connect, not the caller.
      {
         socket.Dispose();
         throw new NoServerAtTheAddressException($"Nothing answered at {address} within {VanishedMachineDetection.PatienceForTheConnect.TotalSeconds:0} seconds.");
      }
      catch(SocketException exception) when(exception.SocketErrorCode == SocketError.ConnectionRefused)
      {
         socket.Dispose();
         throw new NoServerAtTheAddressException($"Nothing listens at {address}: the connection was refused.", exception);
      }
      catch //Resource cleanup, not handling: the socket never connected, so it is handed to nobody and nothing else will close it.
      {
         socket.Dispose();
         throw;
      }
   }
}
