using Compze.Hosting.SameMachine;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Typermedia.Client;

namespace AccountManagement.UI.MVC._private;

///<summary>The composition <see cref="Startup"/> builds, run for as long as the application runs: its start starts the<br/>
/// endpoints before the application serves requests; its stop disposes everything once the application has stopped serving them.</summary>
sealed class HostedComposition : IHostedService
{
   readonly InterprocessEndpointRegistry _endpointRegistry;
   readonly IEndpointHost _host;
   readonly TypermediaClient _client;

   internal HostedComposition(InterprocessEndpointRegistry endpointRegistry, IEndpointHost host, TypermediaClient client)
   {
      _endpointRegistry = endpointRegistry;
      _host = host;
      _client = client;
   }

   ///<summary>Starts the endpoints. <paramref name="cancellationToken"/> is cancelled when the application is shut down while it<br/>
   /// starts: the host then stops every endpoint it had started.</summary>
   public async Task StartAsync(CancellationToken cancellationToken) => await _host.StartAsync(cancellationToken).ConfigureAwait(false);

   ///<summary>Disposes the client, then the host's endpoints, each driving its own retract, stop-sending, stop-listening phases. The<br/>
   /// registry closes last, since the client finds endpoints through it until it is disposed, and the endpoints retract their<br/>
   /// addresses from it as they stop.</summary>
   public async Task StopAsync(CancellationToken cancellationToken)
   {
      await _client.DisposeAsync().ConfigureAwait(false);
      await _host.DisposeAsync().ConfigureAwait(false);
      _endpointRegistry.Dispose();
   }
}
