using System.Net.Sockets;

namespace Compze.DbPool.ServiceClient._private;

///<summary>A connection to the DbPool service, for one request and its answer, which disposing aborts: it leaves no trace of the connection<br/>
/// on either machine.</summary>
///<remarks>A connection closed in the usual way waits out its close for two minutes on Windows, one on Linux, keeping the client port it used.<br/>
/// A connection for each request, at some 130 requests a second from one machine, then uses up its ports for the service, and its connects<br/>
/// fail. The client disposes a connection only once it has read the answer, or has given up on it, so aborting it loses nothing. A<br/>
/// <see cref="NetworkStream"/> that owned the socket would shut it down as it is disposed, which closes it in the usual way, so the stream<br/>
/// here owns no socket.</remarks>
sealed class ConnectionToTheService : IDisposable, IAsyncDisposable
{
   readonly Socket _socket;

   internal ConnectionToTheService(Socket socket)
   {
      _socket = socket;
      _socket.LingerState = new LingerOption(enable: true, seconds: 0);
      Stream = new NetworkStream(socket, ownsSocket: false);
   }

   ///<summary>What the request is written to and its answer read from.</summary>
   internal NetworkStream Stream { get; }

   ///<summary>Aborts the connection.</summary>
   public void Dispose()
   {
      Stream.Dispose();
      _socket.Dispose();
   }

   ///<summary><see cref="Dispose"/>, which doesn't wait.</summary>
   public ValueTask DisposeAsync()
   {
      Dispose();
      return ValueTask.CompletedTask;
   }
}
