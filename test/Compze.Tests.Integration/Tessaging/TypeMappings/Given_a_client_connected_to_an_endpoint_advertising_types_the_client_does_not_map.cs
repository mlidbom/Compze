using Compze.DependencyInjection.Abstractions;
using Compze.Hosting;
using Compze.Hosting.Testing;
using Compze.Hosting.Testing.Wiring;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.BestEffort;
using Compze.Tessaging.Hosting.Testing.Typermedia;
using Compze.Tessaging.Typermedia;
using Compze.Tests.Common;
using Compze.Tests.Common.Tessaging.Given_a_backend_endpoint_with_a_tommand_tevent_and_tuery_handler;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Tests.Integration.Hosting;

// ReSharper disable InconsistentNaming for testing
#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.Tessaging.TypeMappings;

///<summary>An external client application connects to an endpoint whose advertisement names types the client doesn't map,<br/>
/// such as the endpoint's own internal tuery. The client gives those no route, and navigates the endpoint's typermedia that<br/>
/// it does map.</summary>
public class Given_a_client_connected_to_an_endpoint_advertising_types_the_client_does_not_map : UniversalTestBase
{
   readonly IEndpointHost _host;
   readonly BestEffortEndpoint _endpoint;
   TypermediaTestClient _client = null!;

   public Given_a_client_connected_to_an_endpoint_advertising_types_the_client_does_not_map()
   {
      _host = EndpointHost.Production.Create(() => TestEnv.DIContainer.CreateTestingContainerBuilder(), CurrentTestsBestEffortEnvironment.DeclaringNoTopology());
      _endpoint = _host.RegisterEndpoint(new EndpointServingATueryTheClientDoesNotMap());
   }

   protected override async Task InitializeAsyncInternal()
   {
      await _host.StartAsync();
      _client = await TypermediaTestClient.ConnectToAsync(_endpoint.Address!, registrar => registrar.RequireCommonTestTypeMappings());
   }

   protected override async Task DisposeAsyncInternal()
   {
      await _client.DisposeAsync();
      await _host.DisposeAsync();
   }

   [PCT] public void the_client_gets_the_result_of_a_tuery_it_maps() => _client.Navigator.Get(new MyTuery()).Must().NotBeNull();

   class EndpointServingATueryTheClientDoesNotMap : BestEffortEndpointDeclaration<EndpointServingATueryTheClientDoesNotMap>, IEndpointIdentity
   {
      public static string Name => "EndpointServingATueryTheClientDoesNotMap";
      public static EndpointId Id { get; } = new(Guid.Parse("A83C5F07-4E2B-4D61-9B7A-C1E06D3F8B92"));

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireIntegrationTestTypeMappings();

      protected override void RegisterTueryHandlers(ITueryHandlerRegistrar handle) => handle
        .ForTuery((MyTuery _) => new MyTueryResult())
        .ForTuery((TueryOfTheIntegrationTests _) => "the integration tests' tuery");
   }
}
