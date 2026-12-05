using System.Net;
using System.Net.Sockets;
using Compze.Internals.Logging;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Tessaging._private.Transport;
using Compze.Tessaging._private.Transport.Tcp;

namespace Compze.Tessaging._internal.Transport.Tcp;

///<summary>A TCP connection as both of its ends set it up: the client's end connected with a blocking connect, the server's end<br/>
/// accepted past connections reset before they were accepted, and the byte stream over a connected socket, with Nagle's<br/>
/// algorithm off and TCP keepalive on. The TCP transport's connections are set up<br/>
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
   ///<summary>Returns a blocking socket connected to <paramref name="serverListensAt"/>, which the caller owns. Connecting<br/>
   /// needs no thread-pool thread and gives up when nothing answers within <paramref name="patience"/>, usually<br/>
   /// <see cref="VanishedMachineDetection.PatienceForTheConnect"/>. The TCP transport's client connects so, and so does<br/>
   /// Compze.Hosting's registry across machines.</summary>
   ///<remarks>For a host name, <see cref="TcpConnectByName"/> overlaps blocking connects so one unanswered address cannot<br/>
   /// keep another from answering. The one <see cref="PoolFreeTimer"/> includes name resolution and all the attempts.</remarks>
   ///<exception cref="TimeoutException">Nothing answered the connect within the patience: the machine is paused, turned off or<br/>
   /// cut off from the network, or a firewall drops the connect.</exception>
   ///<exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was cancelled.</exception>
   ///<exception cref="SocketException">The connect failed otherwise, such as when it was refused.</exception>
   internal static Socket Connect(EndPoint serverListensAt, TimeSpan patience, CancellationToken cancellationToken)
   {
      using var patienceOrCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
      using var timer = PoolFreeTimer.Schedule(patience, patienceOrCancellation.Cancel);
      try
      {
         patienceOrCancellation.Token.ThrowIfCancellationRequested();
         if(serverListensAt is DnsEndPoint host) return TcpConnectByName.Connect(host, patienceOrCancellation.Token);
         return ConnectToAddress(serverListensAt, patienceOrCancellation.Token);
      }
      catch(Exception endedEarly) when(endedEarly is SocketException or ObjectDisposedException or OperationCanceledException && patienceOrCancellation.IsCancellationRequested)
      {
         cancellationToken.ThrowIfCancellationRequested();
         throw new TimeoutException($"Nothing answered a connect to {serverListensAt} within {patience.TotalSeconds:0.#} seconds.", endedEarly);
      }
   }

   static Socket ConnectToAddress(EndPoint address, CancellationToken cancellationToken)
   {
      var socket = new Socket(address.AddressFamily, SocketType.Stream, ProtocolType.Tcp);
      try
      {
         using(cancellationToken.Register(socket.Dispose)) socket.Connect(address);
         cancellationToken.ThrowIfCancellationRequested(); //Cancellation may have closed the socket just as it connected.
         return socket;
      }
      catch
      {
         socket.Dispose();
         throw;
      }
   }

   ///<summary>Accepts the next connection a client makes to <paramref name="listeningSocket"/>, and returns its socket, which the<br/>
   /// caller owns. Skips each connection that its client reset while it waited to be accepted, logging it. The TCP transport's<br/>
   /// server accepts so, and so does Compze.Hosting's registry server.</summary>
   ///<remarks>On Windows, accepting a connection that its client reset while it waited in the listening socket's queue fails with<br/>
   /// <see cref="SocketError.ConnectionReset"/> (10054). The failure is that connection's alone: the next accept takes the next<br/>
   /// connection. A client resets a connection when it aborts it rather than closing it. Connections wait in the queue whenever<br/>
   /// the server accepts none for a while, such as while every thread of its process's thread pool is busy. A server that stopped<br/>
   /// accepting on that failure would serve no one from then on.</remarks>
   internal static async Task<Socket> AcceptSkippingResetConnectionsAsync(Socket listeningSocket, CancellationToken cancellationToken)
   {
      while(true)
      {
         try
         {
            return await listeningSocket.AcceptAsync(cancellationToken).caf();
         }
         catch(SocketException reset) when(reset.SocketErrorCode == SocketError.ConnectionReset)
         {
            CompzeLogger.For(typeof(TcpConnection)).Warning(reset, $"A client reset its connection to {listeningSocket.LocalEndPoint} before the connection was accepted. Accepting the next one.");
         }
      }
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
