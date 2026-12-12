using System.Net.Sockets;

namespace Compze.Tessaging._private.Transport.FramedConnections;

///<summary>Tells the <see cref="IOException"/>s with which a read or a write on a served connection fails because the connection<br/>
/// itself ended, which is no failure of the server's: the server closed the connection (<see cref="ConnectionClosedByTheServerException"/>),<br/>
/// as it does when a newer connection of the same client supersedes it; the client closed its end; or the client's process, its<br/>
/// machine or the network to it went away. Any other <see cref="IOException"/> is a failure the server doesn't expect.</summary>
///<remarks>Each code of the client's end is one that a run of the specifications showed on Windows, or one the operating system<br/>
/// documents for a connection that is dead, which no bug of the server's can cause. The named-pipe transport on Linux fails the<br/>
/// way a socket does: .NET throws an <see cref="IOException"/> wrapping the <see cref="SocketException"/>.</remarks>
static class ConnectionEnded
{
   ///<summary>ERROR_BROKEN_PIPE (109): the pipe's client is gone. Seen reading and writing.</summary>
   const int TheClientOfThePipeIsGone = unchecked((int)0x8007006D);

   ///<summary>ERROR_NO_DATA (232), "The pipe is being closed": the pipe's client closed its end. Seen writing.</summary>
   const int TheClientClosedThePipe = unchecked((int)0x800700E8);

   ///<summary>Whether <paramref name="failure"/> is one with which a read or a write fails because the connection ended.</summary>
   internal static bool Explains(IOException failure) =>
      failure is ConnectionClosedByTheServerException
      || failure is EndOfStreamException //The client closed its end: the read found no more bytes. Seen.
      || failure.HResult is TheClientOfThePipeIsGone or TheClientClosedThePipe
      || failure.InnerException is SocketException socket && SaysTheClientsEndIsGone(socket.SocketErrorCode);

   static bool SaysTheClientsEndIsGone(SocketError error) => error is
      SocketError.ConnectionReset     //The client's process ended, or reset the connection. Seen.
      or SocketError.ConnectionAborted //The client's operating system, or this one, gave the connection up. Documented.
      or SocketError.TimedOut         //Keepalive got no answer: the client's machine or the network to it vanished. Documented.
      or SocketError.NetworkReset     //Windows' keepalive gave the connection up. Documented.
      or SocketError.Shutdown;        //EPIPE on Linux: the client is gone, over a socket or a named pipe. Documented.
}
