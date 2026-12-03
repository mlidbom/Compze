using Compze.Contracts;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tessaging.Typermedia;
using Compze.Threading;
using Compze.Tessaging._internal.Transport;

namespace Compze.Tessaging._private.Transport.FramedConnections;

///<summary>A framed-connection transport's implementation of <see cref="IEndpointTransportClient"/>: multiplexes exchanges<br/>
/// to each peer address over a shared duplex connection, opened through the transport's <see cref="IConnectionOpener"/>.<br/>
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
      var connection = _monitor.Locked(() => ConnectionFor(address));
      var response = await connection.ExchangeAsync(request, cancellationToken).caf();
      if(response == null && connection.CanReconnect)
      {
         cancellationToken.ThrowIfCancellationRequested();
         connection = _monitor.Locked(() => ConnectionFor(address, connection));
         response = await connection.ExchangeAsync(request, cancellationToken).caf();
      }
      if(response == null)
      {
         cancellationToken.ThrowIfCancellationRequested();
         throw connection.BeforeSendingFailure();
      }
      return response.ResultFor(request, address.ToString());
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
