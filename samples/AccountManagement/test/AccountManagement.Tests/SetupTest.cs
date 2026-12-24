using Compze.Tessaging.Tests.Infrastructure.Matrix;
using Compze.Tests.Common.Matrix;
using Compze.Threading.Tasks;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.XUnit;

namespace AccountManagement;

public class SetupTest : UniversalTestBase
{
   [PCT] public async Task TestSetup()
   {
      var host = MatrixStoreEndpointHost.Create();
      var endpoint = host.RegisterEndpoint(new AccountManagementDomainEndpointDeclaration());
      host.RegisterEndpoint(new AccountManagementStatisticsEndpointDeclaration());
      await host.StartAsync().caf();
      await using var client = await MatrixTypermediaClient.ConnectToAsync(endpoint.Address!, registrar => registrar.RequireAccountManagementTypeMappings()).caf();
      await host.DisposeAsync().caf();
   }
}
