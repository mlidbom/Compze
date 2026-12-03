using Compze.Contracts;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tessaging.Typermedia;
using Compze.Threading;
using Compze.Tessaging._internal.Transport;

namespace Compze.Tessaging._private.Transport.FramedConnections;

///<summary>A framed-connection transport's implementation of <see cref="IEndpointTransportClient"/>: multiplexes exchanges<br/>
/// to each peer address over a shared duplex connection, opened through the transport's <see cref="IConnectionOpener"/>.<br/>
/// Synchronous and asynchronous senders share that connection (<see cref="ClientConnection"/>).<br/>
/// A new connection retains this client's identity so work still executing on the retired connection counts towards<br/>
/// the same receiver window, and has a higher number than every connection before it, so that the receiver serves it<br/>
/// in place of the one it replaces.</summary>
class FramedConnectionEndpointTransportClient : IEndpointTransportClient, IAsyncDisposable
{
   readonly IConnectionOpener _opener;
   readonly IMonitor _monitor = IMonitor.New();
   readonly Guid _clientInstanceId = Guid.NewGuid();
   readonly Dictionary<EndpointAddress, ClientConnection> _connections = new();
   ulong _connectionsOpened;
   bool _disposed;

   internal FramedConnectionEndpointTransportClient(IConnectionOpener opener) => _opener = opener;

   public async Task<string> SendAsync(TransportRequest request, EndpointAddress address, CancellationToken cancellationToken = default)
   {
      cancellationToken.ThrowIfCancellationRequested();
      var connection = ConnectionTo(address);
      var response = await connection.ExchangeAsync(request, cancellationToken).caf();
      if(response == null && ReplacementFor(connection, address, cancellationToken) is {} replacement)
      {
         connection = replacement;
         response = await replacement.ExchangeAsync(request, cancellationToken).caf();
      }
      return ResultOf(response, connection, request, address, cancellationToken);
   }

   public string Send(TransportRequest request, EndpointAddress address, CancellationToken cancellationToken = default)
   {
      cancellationToken.ThrowIfCancellationRequested();
      var connection = ConnectionTo(address);
      var response = connection.ExchangeOnThisThread(request, cancellationToken);
      if(response == null && ReplacementFor(connection, address, cancellationToken) is {} replacement)
      {
         connection = replacement;
         response = replacement.ExchangeOnThisThread(request, cancellationToken);
      }
      return ResultOf(response, connection, request, address, cancellationToken);
   }

   ClientConnection ConnectionTo(EndpointAddress address) => _monitor.Locked(() => ConnectionFor(address));

   ///<summary>A new connection to <paramref name="address"/> for a request that <paramref name="connection"/> certainly never<br/>
   /// wrote, or null when a new one could not work where <paramref name="connection"/> ended.</summary>
   ClientConnection? ReplacementFor(ClientConnection connection, EndpointAddress address, CancellationToken cancellationToken)
   {
      if(!connection.CanReconnect) return null;
      cancellationToken.ThrowIfCancellationRequested();
      return _monitor.Locked(() => ConnectionFor(address, connection));
   }

   ///<summary>The result <paramref name="response"/> carries, or, when there is none because <paramref name="connection"/> never<br/>
   /// wrote the request, the failure before sending.</summary>
   static string ResultOf(TransportResponse? response, ClientConnection connection, TransportRequest request, EndpointAddress address, CancellationToken cancellationToken)
   {
      if(response != null) return response.ResultFor(request, address.ToString());
      cancellationToken.ThrowIfCancellationRequested();
      throw connection.BeforeSendingFailure();
   }

   ClientConnection ConnectionFor(EndpointAddress address, ClientConnection? retiredConnection = null)
   {
      if(_disposed) throw PeerExchangeFailedException.BeforeSending($"Cannot send to {address} after the transport client was disposed.");
      if(_connections.TryGetValue(address, out var existing) && existing != retiredConnection) return existing;
      var connection = new ClientConnection(_opener, address, new ExchangeFraming.ClientIntroduction(_clientInstanceId, ++_connectionsOpened), retired => _monitor.Locked(() =>
      {
         if(_connections.GetValueOrDefault(address) == retired) _connections.Remove(address);
      }));
      _connections[address] = connection;
      connection.Start();
      return connection;
   }

   public async ValueTask DisposeAsync()
   {
      var connections = _monitor.Locked(() =>
      {
         _disposed = true;
         var retiring = _connections.Values.ToArray();
         _connections.Clear();
         return retiring;
      });
      await Task.WhenAll(connections.Select(connection => connection.DisposeAsync().AsTask())).caf();
   }
}
