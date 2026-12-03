using System.Net.Sockets;
using Compze.Tessaging._private.Transport;

namespace Compze.Tessaging._internal.Transport.Tcp;

///<summary>A TCP connection as both of its ends set it up: the byte stream over a connected socket, with Nagle's<br/>
/// algorithm off and TCP keepalive on. The TCP transport's connections are set up so, and so are the connections of<br/>
/// Compze.Hosting's registry server, which is why this is shared with that library.</summary>
///<remarks>Nagle's algorithm holds a small send back, waiting to combine it with the next one. A frame is one send, and<br/>
/// someone waits for what it carries: the algorithm could only delay frames.</remarks>
///<remarks>Keepalive is what ends a connection whose peer disappeared without closing it: its machine was paused or<br/>
/// turned off, or the network between them was cut. Nothing arrives then, and a read that waits for the peer's next frame<br/>
/// is bounded by no timeout, because an exchange lasts as long as its handler runs. <see cref="VanishedMachineDetection"/><br/>
/// says how soon the operating system then fails the connection, and the read with it.</remarks>
static class TcpConnection
{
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
