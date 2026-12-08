using Compze.DependencyInjection.Microsoft;
using Compze.Must;
using Compze.Serialization.SystemTextJson.Wiring;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tessaging.Transport.NamedPipes;
using Compze.Tessaging.Typermedia.Client;
using Compze.xUnitBDD;
using static Compze.Tests.Integration.Hosting.Given_two_best_effort_endpoints_conversing_in_typermedia;

namespace Compze.Tests.Integration.Hosting;

public class When_a_testing_host_serves_a_pure_client_without_a_database
{
   [XF] public async Task the_client_connects_over_named_pipes_and_receives_the_endpoints_answer()
   {
      var builder = new MicrosoftContainerBuilder();
      builder.Registrar.SystemTextJsonTessagingSerializer().SystemTextJsonTypermediaSerializer();
      await using var host = TestingEndpointHost.Create(builder, registrar => registrar.NamedPipeEndpointTransport());
      var endpoint = host.RegisterEndpoint(new AnsweringEndpointDeclaration());
      await host.StartAsync();

      await using var client = TypermediaClient.Build(new MicrosoftContainerBuilder(), configure =>
      {
         configure.ConfigureTransport(registrar => registrar.NamedPipeEndpointTransportClient());
         configure.SystemTextJsonSerializer();
         configure.DeclareRequiredTypeMappings(registrar => registrar.RequireIntegrationTestTypeMappings());
      });
      await client.ConnectAsync(endpoint.Address!);
      (await client.Navigator.GetAsync(new GetTheAnswerTuery())).AnsweredBy.Must().Be(AnsweringEndpointDeclaration.Name);
   }

   ///<summary>The host was given no binding of its endpoints' databases, so it leaves the binding to the environment an endpoint is<br/>
   /// registered in: its own binds none.</summary>
   [XF] public async Task adding_an_exactly_once_endpoint_that_nothing_binds_a_database_of_fails_naming_the_missing_declaration()
   {
      var builder = new MicrosoftContainerBuilder();
      builder.Registrar.SystemTextJsonTessagingSerializer().SystemTextJsonTypermediaSerializer();
      await using var host = TestingEndpointHost.Create(builder, registrar => registrar.NamedPipeEndpointTransport());
      Action addEndpoint = () => host.RegisterEndpoint(new DurableEndpointDeclaration());
      addEndpoint.Must().Throw<InvalidOperationException>().Which.Message.Must().Contain("The endpoint declares no domain database");
   }

   sealed class DurableEndpointDeclaration : ExactlyOnceEndpointDeclaration<DurableEndpointDeclaration>, IEndpointIdentity
   {
      public static string Name => "DurableEndpoint";
      public static EndpointId Id { get; } = EndpointId.New();
   }
}
