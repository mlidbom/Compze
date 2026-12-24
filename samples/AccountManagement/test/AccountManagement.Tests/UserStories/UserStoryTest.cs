using Compze.Tessaging.Typermedia.Client;
using AccountManagement.UserStories.Scenarios;
using Compze.Threading.Tasks;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tessaging.Tests.Infrastructure.Matrix;
using Compze.Tests.Common.Matrix;
using Compze.Tests.Infrastructure;

namespace AccountManagement.UserStories;

public abstract class UserStoryTest : UniversalTestBase
{
   TestingEndpointHost Host { get; }
   readonly ExactlyOnceEndpoint _endpoint;
   TypermediaClient _client = null!;
   internal AccountScenarioApi Scenario => new(_client.Navigator);

   protected UserStoryTest()
   {
      Host = MatrixStoreEndpointHost.Create();
      _endpoint = Host.RegisterEndpoint(new AccountManagementDomainEndpointDeclaration());
      Host.RegisterEndpoint(new AccountManagementStatisticsEndpointDeclaration());
   }

   protected override async Task InitializeAsyncInternal()
   {
      await Host.StartAsync().caf();
      //Wait for mutual discovery before each user story so the domain endpoint knows the statistics
      //endpoint's subscriptions when it publishes the first account tevent.
      await Host.AwaitEndpointsHaveDiscoveredEachOtherAsync().caf();
      _client = await MatrixTypermediaClient.ConnectToAsync(_endpoint.Address!, registrar => registrar.RequireAccountManagementTypeMappings()).caf();
   }

   protected override async Task DisposeAsyncInternal()
   {
      await _client.DisposeAsync().caf();
      await Host.DisposeAsync().caf();
   }
}
