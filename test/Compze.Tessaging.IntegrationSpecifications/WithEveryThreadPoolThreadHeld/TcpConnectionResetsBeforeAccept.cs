using System.Net;
using System.Net.Sockets;

namespace Compze.Tessaging.IntegrationSpecifications.WithEveryThreadPoolThreadHeld;

///<summary>Connections to a TCP server that their client resets while they wait for the server to accept them, as a client<br/>
/// resets a connection it aborts. They wait so only while the server accepts nothing, such as while every thread-pool thread of<br/>
/// its process is held. On Windows, accepting such a connection fails.</summary>
static class TcpConnectionResetsBeforeAccept
{
   ///<summary>Connects to <paramref name="server"/> three times, resetting each connection at once. The accept the server had<br/>
   /// already started takes the first, and the other two wait in its listening socket's queue, reset.</summary>
   internal static void ResetPendingConnections(IPEndPoint server)
   {
      for(var connection = 0; connection < 3; connection++) ConnectAndReset(server);
   }

   static void ConnectAndReset(IPEndPoint server)
   {
      using var socket = new Socket(server.AddressFamily, SocketType.Stream, ProtocolType.Tcp);
      socket.LingerState = new LingerOption(enable: true, seconds: 0); //Closing the socket then resets the connection.
      socket.Connect(server);
   }
}
