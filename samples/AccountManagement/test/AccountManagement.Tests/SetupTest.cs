using Compze.Tests.Infrastructure.Matrix;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.XUnit;

namespace AccountManagement;

public class SetupTest : UniversalTestBase
{
   [PCT] public async Task TestSetup()
   {
      var host = CurrentTestsEndpointHost.Create();
      var endpoint = host.RegisterEndpoint(new AccountManagementDomainEndpointDeclaration());
      host.RegisterEndpoint(new AccountManagementStatisticsEndpointDeclaration());
      await host.StartAsync().caf();
      await using var client = await CurrentTestsTypermediaClient.ConnectToAsync(endpoint.Address!, registrar => registrar.RequireAccountManagementTypeMappings()).caf();
      await host.DisposeAsync().caf();
   }
}
