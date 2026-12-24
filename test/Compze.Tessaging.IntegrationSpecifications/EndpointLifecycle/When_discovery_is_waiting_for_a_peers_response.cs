using Compze.Internals.Testing;
using Compze.Must;
using static Compze.Must.MustActions;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.BestEffort;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Tessaging.IntegrationSpecifications.Hosting;
using Compze.Tessaging.Tests.Infrastructure.Hosting;
using Compze.Tessaging.Tests.Infrastructure.Matrix;

namespace Compze.Tessaging.IntegrationSpecifications.EndpointLifecycle;

public class When_discovery_is_waiting_for_a_peers_response
{
   sealed class Discoverer : BestEffortEndpointDeclaration<Discoverer>, IEndpointIdentity
   {
      public static string Name => nameof(Discoverer);
      public static EndpointId Id { get; } = new(Guid.Parse("364ba120-9026-450a-a403-07bd0a1a31ec"));
   }

   [PCT] public Task stopping_the_endpoint_completes_while_the_peer_still_withholds_its_response() =>
      StopDuringDiscoveryAsync(duringStartup: false);

   [PCT] public Task a_forced_stop_during_initial_discovery_ends_startup_while_the_peer_still_withholds_its_response() =>
      StopDuringDiscoveryAsync(duringStartup: true);

   static async Task StopDuringDiscoveryAsync(bool duringStartup)
   {
      using var registry = new TemporaryEndpointRegistry();
      await using var endpoint = new Discoverer().Build(TestEnv.DIContainer.CreateTestingContainerBuilder(),
                                                         MatrixBestEffortEnvironment.WithDiscovery(registry.Registry));
      if(!duringStartup) await endpoint.StartAsync();
      using var stopCancellation = new CancellationTokenSource(TimeSpan.FromSeconds(15));
      await using var peer = NonRespondingPeer.StartListeningOnMatrixTransport();
      registry.Registry.AnnounceEndpointAddress(new EndpointId(Guid.NewGuid()), peer.Address);
      var starting = duringStartup ? endpoint.StartAsync() : null;
      await peer.AwaitRequestAsync(stopCancellation.Token);

      await endpoint.StopAsync(new CancellationToken(canceled: duringStartup)).WaitAsync(stopCancellation.Token);
      if(starting != null) await InvokingAsync(() => starting).Must().ThrowAsync<OperationCanceledException>();
      endpoint.Stopped.IsCompletedSuccessfully.Must().BeTrue();
   }
}
