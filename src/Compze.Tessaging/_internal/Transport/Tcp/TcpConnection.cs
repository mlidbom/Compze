using System.Net;
using System.Net.Sockets;
using Compze.Tessaging._private.Transport;

namespace Compze.Tessaging._internal.Transport.Tcp;

///<summary>A TCP connection as both of its ends set it up: the client's end connected with a blocking connect, and the byte<br/>
/// stream over a connected socket, with Nagle's algorithm off and TCP keepalive on. The TCP transport's connections are set up<br/>
/// so, and so are those of Compze.Hosting's registry across machines and its server, which is why this is shared with that<br/>
/// library.</summary>
///<remarks>Nagle's algorithm holds a small send back, waiting to combine it with the next one. A frame is one send, and<br/>
/// someone waits for what it carries: the algorithm could only delay frames.</remarks>
///<remarks>Keepalive is what ends a connection whose peer disappeared without closing it: its machine was paused or<br/>
/// turned off, or the network between them was cut. Nothing arrives then, and a read that waits for the peer's next frame<br/>
/// is bounded by no timeout, because an exchange lasts as long as its handler runs. <see cref="VanishedMachineDetection"/><br/>
/// says how soon the operating system then fails the connection, and the read with it.</remarks>
static class TcpConnection
{
   ///<summary>Connects <paramref name="socket"/> to the server listening at <paramref name="serverListensAt"/> with a blocking<br/>
   /// connect, which needs no thread-pool thread, and gives up when nothing answers within <paramref name="patience"/>, usually<br/>
   /// <see cref="VanishedMachineDetection.PatienceForTheConnect"/>. The TCP transport's client connects so, and so do<br/>
   /// Compze.Hosting's registry across machines and the DbPool service's client.</summary>
   ///<remarks>Nothing uses the socket asynchronously, the connect included: on Linux, a socket once used asynchronously makes<br/>
   /// even its synchronous calls wait for a pool thread. Disposing the socket is what ends the connect early, when the patience<br/>
   /// runs out or <paramref name="cancellationToken"/> is cancelled: the way .NET's own <c>HttpConnectionPool</c> ends a<br/>
   /// synchronous connect. The <see cref="PoolFreeTimer"/> keeps the patience. The caller disposes the socket when this throws.</remarks>
   ///<exception cref="TimeoutException">Nothing answered the connect within the patience: the machine is paused, turned off or<br/>
   /// cut off from the network, or a firewall drops the connect.</exception>
   ///<exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was cancelled.</exception>
   ///<exception cref="SocketException">The connect failed otherwise, such as when it was refused.</exception>
   internal static void Connect(Socket socket, EndPoint serverListensAt, TimeSpan patience, CancellationToken cancellationToken)
   {
      using var patienceOrCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
      Exception? endedEarly = null;
      try
      {
         using(PoolFreeTimer.Schedule(patience, patienceOrCancellation.Cancel))
         using(patienceOrCancellation.Token.Register(socket.Dispose))
            socket.Connect(serverListensAt);
      }
      //Disposing the socket under a blocking connect makes it throw one of these two.
      catch(Exception disposedUnderTheConnect) when(disposedUnderTheConnect is SocketException or ObjectDisposedException && patienceOrCancellation.IsCancellationRequested)
      {
         endedEarly = disposedUnderTheConnect;
      }

      //Also when the patience ran out just as the connect succeeded: the socket may have been disposed by then.
      if(!patienceOrCancellation.IsCancellationRequested) return;
      cancellationToken.ThrowIfCancellationRequested();
      throw new TimeoutException($"Nothing answered a connect to {serverListensAt} within {patience.TotalSeconds:0.#} seconds.", endedEarly);
   }

   ///<summary>The connection over <paramref name="connectedSocket"/>, which the returned stream owns: disposing the<br/>
   /// stream closes the socket.</summary>
   internal static Stream StreamOver(Socket connectedSocket)
   {
      try
      {
         connectedSocket.NoDelay = true;
         VanishedMachineDetection.TurnKeepaliveOn(connectedSocket);
         return new NetworkStream(connectedSocket, ownsSocket: true);
      }
      catch //Resource cleanup, not handling: no stream came to own the socket, so nothing else will close it.
      {
         connectedSocket.Dispose();
         throw;
      }
   }
}
