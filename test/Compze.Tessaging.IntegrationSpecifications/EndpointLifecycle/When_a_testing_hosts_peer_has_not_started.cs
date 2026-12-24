using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.BestEffort;
using Compze.Tessaging.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.XUnit;
using static Compze.Must.MustActions;

namespace Compze.Tessaging.IntegrationSpecifications.EndpointLifecycle;

public class When_a_testing_hosts_peer_has_not_started : UniversalTestBase
{
   [PCT] public async Task cancelling_the_discovery_wait_leaves_the_endpoints_free_to_discover_each_other()
   {
      await using var host = MatrixEndpointHost.Create();
      var listening = host.RegisterEndpoint(new ListeningEndpoint());
      var absent = host.RegisterEndpoint(new AbsentPeer());
      await listening.StartAsync();
      using var cancellation = new CancellationTokenSource();
      var discovery = host.AwaitEndpointsHaveDiscoveredEachOtherAsync(cancellation.Token);
      discovery.IsCompleted.Must().BeFalse();
      await cancellation.CancelAsync();
      await InvokingAsync(() => discovery.WaitAsync(TimeSpan.FromSeconds(5))).Must().ThrowAsync<OperationCanceledException>();

      await absent.StartAsync();
      await host.AwaitEndpointsHaveDiscoveredEachOtherAsync();
   }

   sealed class ListeningEndpoint : BestEffortEndpointDeclaration<ListeningEndpoint>, IEndpointIdentity
   {
      public static string Name => nameof(ListeningEndpoint);
      public static EndpointId Id => new(Guid.Parse("9583df45-2f76-4bfc-a385-76e48ab80180"));
   }

   sealed class AbsentPeer : BestEffortEndpointDeclaration<AbsentPeer>, IEndpointIdentity
   {
      public static string Name => nameof(AbsentPeer);
      public static EndpointId Id => new(Guid.Parse("4aba9db2-b643-44f2-adeb-f574188b10d3"));
   }
}
