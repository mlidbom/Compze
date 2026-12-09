using Compze.Threading.Tasks;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tessaging._private.SystemCE.ThreadingCE;

namespace Compze.Tessaging._private.Transport.FramedConnections;

///<summary>A framed-connection transport's implementation of <see cref="IEndpointTransportServer"/>: one<br/>
/// <see cref="FramedConnectionServer"/> serving the endpoint's <see cref="TransportRequestHandlerMap"/> — every communication<br/>
/// style's contributed request handlers plus endpoint discovery — to whatever connects through the transport's<br/>
/// <see cref="IConnectionListener"/>.</summary>
class FramedConnectionEndpointTransportServer : IEndpointTransportServer, IAsyncDisposable
{
   readonly FramedConnectionServer _server;
   volatile EndpointAddress? _address;

   internal FramedConnectionEndpointTransportServer(IConnectionListener listener, TransportRequestHandlerMap handlerMap, ITaskRunner taskRunner) =>
      _server = new FramedConnectionServer(listener, handlerMap, taskRunner);

   ///<summary>Null until the server is listening and again once it stops - honoring the endpoint transport server contract (see<br/>
   /// <see cref="IEndpointTransportServer.Address"/>), also for a transport whose address is known before it listens.</summary>
   public EndpointAddress? Address => _address;

   public async Task StartAsync()
   {
      await _server.StartAsync().caf();
      _address = _server.Address;
   }

   public async Task StopAsync()
   {
      _address = null;
      await _server.StopAsync().caf();
   }

   public async ValueTask DisposeAsync() => await _server.DisposeAsync().caf();
}
