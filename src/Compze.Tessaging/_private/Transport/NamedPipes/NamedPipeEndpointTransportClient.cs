using Compze.Contracts;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tessaging.Typermedia;
using Compze.Threading;
using Compze.Tessaging._internal.Transport;

namespace Compze.Tessaging._private.Transport.NamedPipes;

///<summary>Multiplexes exchanges to each peer address over a shared duplex connection. A new connection retains this<br/>
/// client's identity so work still executing on the retired pipe counts towards the same receiver window.</summary>
class NamedPipeEndpointTransportClient : IEndpointTransportClient, IAsyncDisposable
{
   readonly IMonitor _monitor = IMonitor.New();
   readonly Guid _clientInstanceId = Guid.NewGuid();
   readonly Dictionary<EndpointAddress, NamedPipeClientConnection> _connections = new();
   bool _disposed;

   public async Task<string> SendAsync(TransportRequest request, EndpointAddress address, CancellationToken cancellationToken = default)
   {
      cancellationToken.ThrowIfCancellationRequested();
      var connection = _monitor.Locked(() => ConnectionFor(address));
      var response = await connection.ExchangeAsync(request, cancellationToken).caf();
      return response.ResultFor(request, address.ToString());
   }

   NamedPipeClientConnection ConnectionFor(EndpointAddress address)
   {
      Contract.State.Assert(!_disposed, () => "The named-pipe transport client has been disposed.");
      if(_connections.TryGetValue(address, out var existing)) return existing;
      var connection = new NamedPipeClientConnection(address, _clientInstanceId, retired => _monitor.Locked(() =>
      {
         if(_connections.GetValueOrDefault(address) == retired) _connections.Remove(address);
      }));
      _connections.Add(address, connection);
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
