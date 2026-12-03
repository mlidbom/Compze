using Compze.Hosting.SameMachine;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Typermedia.Client;

namespace AccountManagement.UI.MVC;

///<summary>The composition <see cref="Startup"/> builds, run for as long as the application runs: its start starts the<br/>
/// endpoints and connects the frontend's client to the domain endpoint, before the application serves requests; its stop<br/>
/// runs the mirror once the application has stopped serving them.</summary>
sealed class HostedComposition : IHostedService
{
   readonly InterprocessEndpointRegistry _endpointRegistry;
   readonly IEndpointHost _host;
   readonly ExactlyOnceEndpoint _domainEndpoint;
   readonly TypermediaClient _client;

   internal HostedComposition(InterprocessEndpointRegistry endpointRegistry, IEndpointHost host, ExactlyOnceEndpoint domainEndpoint, TypermediaClient client)
   {
      _endpointRegistry = endpointRegistry;
      _host = host;
      _domainEndpoint = domainEndpoint;
      _client = client;
   }

   ///<summary>Starts the endpoints, then connects the client. <paramref name="cancellationToken"/> is cancelled when the<br/>
   /// application is shut down while it starts: the host then stops every endpoint it had started.</summary>
   public async Task StartAsync(CancellationToken cancellationToken)
   {
      await _host.StartAsync(cancellationToken).ConfigureAwait(false);
      await _client.ConnectAsync(_domainEndpoint.Address!, cancellationToken).ConfigureAwait(false);
   }

   ///<summary>The client disconnects, the host disposes its endpoints - each driving its own retract, stop-sending,<br/>
   /// stop-listening phases - and the registry closes after the retractions.</summary>
   public async Task StopAsync(CancellationToken cancellationToken)
   {
      await _client.DisposeAsync().ConfigureAwait(false);
      await _host.DisposeAsync().ConfigureAwait(false);
      _endpointRegistry.Dispose();
   }
}
