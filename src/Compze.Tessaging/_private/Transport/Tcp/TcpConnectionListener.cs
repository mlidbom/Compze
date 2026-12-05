using System.Net;
using System.Net.Sockets;
using Compze.Contracts;
using Compze.Threading.Tasks;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tessaging._internal.Transport.Tcp;
using Compze.Tessaging._private.SystemCE.ThreadingCE;
using Compze.Tessaging._private.Transport.FramedConnections;

namespace Compze.Tessaging._private.Transport.Tcp;

///<summary>The TCP transport's <see cref="IConnectionListener"/>: listens on one IP address of this machine, at a port the<br/>
/// operating system picks when listening starts, and sets every connection it accepts up as <see cref="TcpConnection"/><br/>
/// describes.</summary>
///<remarks>One accept loop is enough: connections that arrive while it hands one off wait in the listening socket's own<br/>
/// queue, where a named pipe needs a listening instance per connection.</remarks>
///<remarks>The accept loop runs as a task of the endpoint's <see cref="ITaskRunner"/>, so a failure that ends it other than the<br/>
/// stop is the endpoint's fatal failure (<see cref="FatalFailures"/>): an endpoint that accepts no connection is broken, and<br/>
/// stops at once, with that failure, rather than serve no one unnoticed.</remarks>
sealed class TcpConnectionListener : IConnectionListener
{
   readonly IPAddress _listenOn;
   readonly ITaskRunner _taskRunner;
   readonly CancellationTokenSource _cancellationSource = new();
   Socket? _listeningSocket;
   EndpointAddress? _address;
   Task? _acceptLoop;

   internal TcpConnectionListener(IPAddress listenOn, ITaskRunner taskRunner)
   {
      _listenOn = listenOn;
      _taskRunner = taskRunner;
   }

   ///<summary>Known once listening has started: the port is the operating system's choice at that moment.</summary>
   public EndpointAddress Address => _address._assert().NotNull();

   public void StartListening(Action<Stream> serveConnection)
   {
      State.Assert(_listeningSocket is null);
      _listeningSocket = new Socket(_listenOn.AddressFamily, SocketType.Stream, ProtocolType.Tcp);
      //Port 0 asks the operating system for a free port, so every server start listens at a fresh address.
      _listeningSocket.Bind(new IPEndPoint(_listenOn, port: 0));
      _listeningSocket.Listen();
      _address = TcpAddress.CreateAddressOfServerListeningAt((IPEndPoint)_listeningSocket.LocalEndPoint._assert().NotNull());
      _acceptLoop = _taskRunner.RunAsync($"Accepting connections at {_address.Uri}", () => AcceptLoopAsync(serveConnection));
   }

   public async Task StopListeningAsync()
   {
      if(_acceptLoop is not {} acceptLoop) return;
      _acceptLoop = null;
      await _cancellationSource.CancelAsync().caf();
      //Closing the listening socket interrupts an accept the token has not yet reached, so the loop unwinds on the cancellation.
      ListeningSocket.Dispose();
      await acceptLoop.caf();
   }

   public async ValueTask DisposeAsync()
   {
      await StopListeningAsync().caf();
      //Also closes a socket that was created but never came to listen, because binding it or listening on it failed.
      _listeningSocket?.Dispose();
      _cancellationSource.Dispose();
   }

   Socket ListeningSocket => _listeningSocket._assert().NotNull();

   async Task AcceptLoopAsync(Action<Stream> serveConnection)
   {
      while(!_cancellationSource.IsCancellationRequested)
      {
         var connection = await AcceptConnectionOrNullWhenStoppingAsync().caf();
         if(connection is null) return;
         serveConnection(connection);
      }
   }

   ///<summary>Waits for a client to connect, and returns the connection, which the caller owns. Null when the listener<br/>
   /// stopped while it waited. A connection that its client reset while it waited to be accepted is skipped.</summary>
   async Task<Stream?> AcceptConnectionOrNullWhenStoppingAsync()
   {
      Socket connectedSocket;
      try
      {
         connectedSocket = await TcpConnection.AcceptSkippingResetConnectionsAsync(ListeningSocket, _cancellationSource.Token).caf();
      }
#pragma warning disable CA1031 //The filter makes this narrow: only while stopping — the canceled accept / closed listening socket is the shutdown signal itself, not a failure.
      catch(Exception) when(_cancellationSource.IsCancellationRequested)
#pragma warning restore CA1031
      {
         return null;
      }

      return TcpConnection.StreamOver(connectedSocket);
   }
}
