using AccountManagement.Domain.Registration;
using AccountManagement.UserStories.Scenarios;
using Compze.Must;
using Compze.Tests.Infrastructure.Endpoints;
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
      await using var client = MatrixTypermediaClient.Build(endpoint.Address!, registrar => registrar.RequireAccountManagementTypeMappings());
      new AccountScenarioApi(client.Navigator).Register.Execute().Result.Status.Must().Be(RegistrationAttemptStatus.Successful);
      await host.DisposeAsync().caf();
   }
}
