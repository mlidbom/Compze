using System.Net.Sockets;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tessaging._private.Transport.FramedConnections;
using Compze.Tessaging._private.Transport.Tcp;

namespace Compze.Tessaging.InternalSpecifications.FramedConnections;

///<summary>The TCP transport's own listener, <see cref="TcpConnectionListener"/>, which hands the first connection it accepts<br/>
/// over as a <see cref="CloseOnReadTcpConnection"/>, and every later one as it is.</summary>
///<remarks>An endpoint alone in its host has no client but the specification's, so the first connection is the specification's<br/>
/// first. The TCP listener accepts connections one at a time, so they are handed over one at a time.</remarks>
sealed class FirstConnectionCloseOnReadListener : IConnectionListener
{
   readonly TcpConnectionListener _tcpListener;
   readonly TaskCompletionSource<CloseOnReadTcpConnection> _firstConnection = new(TaskCreationOptions.RunContinuationsAsynchronously);

   internal FirstConnectionCloseOnReadListener(TcpConnectionListener tcpListener) => _tcpListener = tcpListener;

   ///<summary>Completes once the listener has handed its first connection over.</summary>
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
