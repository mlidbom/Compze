using System.Net.Sockets;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tessaging._private.Transport.FramedConnections;
using Compze.Tessaging._private.Transport.Tcp;

namespace Compze.Tessaging.InternalSpecifications.FramedConnections;

///<summary>Wraps the first connection accepted by <see cref="TcpConnectionListener"/> in a<br/>
/// <see cref="CloseOnReadTcpConnection"/> and passes subsequent connections through unchanged.<br/>
/// The specification is the only client, so its first connection is always the one that closes on read.</summary>
sealed class FirstConnectionCloseOnReadListener : IConnectionListener
{
   readonly TcpConnectionListener _tcpListener;
   readonly TaskCompletionSource<CloseOnReadTcpConnection> _firstConnection = new(TaskCreationOptions.RunContinuationsAsynchronously);

   internal FirstConnectionCloseOnReadListener(TcpConnectionListener tcpListener) => _tcpListener = tcpListener;

   ///<summary>Completes when the listener passes the first connection to the server.</summary>
   internal Task<CloseOnReadTcpConnection> FirstConnection => _firstConnection.Task;

   public EndpointAddress Address => _tcpListener.Address;

   public void StartListening(Action<Stream> serveConnection) => _tcpListener.StartListening(connection => serveConnection(WrapFirstConnection(connection)));

   public Task StopListeningAsync() => _tcpListener.StopListeningAsync();

   public ValueTask DisposeAsync() => _tcpListener.DisposeAsync();

   Stream WrapFirstConnection(Stream connection)
   {
      if(_firstConnection.Task.IsCompleted) return connection;
      var first = new CloseOnReadTcpConnection((NetworkStream)connection);
      _firstConnection.SetResult(first);
      return first;
   }
}
