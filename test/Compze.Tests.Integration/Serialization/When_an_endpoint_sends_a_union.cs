using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Hosting;
using Compze.Hosting.Configuration;
using Compze.Must;
using Compze.Serialization.Newtonsoft.Wiring;
using Compze.Serialization.SystemTextJson.Wiring;
using Compze.Tessaging;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Sqlite.Wiring;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging.Transport.NamedPipes;
using Compze.Tessaging.Typermedia;
using Compze.Tessaging.Typermedia.Client;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using static Compze.Must.MustActions;

namespace Compze.Tests.Integration.Serialization;

public class When_an_endpoint_sends_a_union : UniversalTestBase
{
   readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("compze-union-endpoint-");
   readonly TaskCompletionSource<Destination> _received = new(TaskCreationOptions.RunContinuationsAsynchronously);
   readonly IEndpointHost _host;
   readonly ExactlyOnceEndpoint _endpoint;

   public When_an_endpoint_sends_a_union()
   {
      _host = EndpointHost.Production.Create(() => DIContainer.Microsoft.CreateTestingContainerBuilder(),
                                            new Environment(new FileInfo(Path.Combine(_folder.FullName, "deliveries.sqlite"))));
      _endpoint = _host.RegisterEndpoint(new Dispatch(_received));
   }

   protected override Task InitializeAsyncInternal() => _host.StartAsync();

   [PCTSerializer] public async Task the_inbox_handles_a_tommand_only_after_its_destination_can_be_stored()
   {
      var sender = _endpoint.ServiceLocator.Resolve<IIndependentTommandSender>();
      var refused = await InvokingAsync(() => sender.SendAsync(new RouteDelivery(default))).Must().ThrowAsync<Exception>();
      refused.Which.Message.Must().Contain("ShipTo");
      await sender.SendAsync(new RouteDelivery(new StreetAddress("High Street")));
      var handled = await _received.Task.WaitAsync(TimeSpan.FromSeconds(30));
      ((StreetAddress)handled.Value).Street.Must().Be("High Street");
   }

   [PCTSerializer] public async Task the_remote_client_and_endpoint_exchange_both_cases_in_a_tuery_and_its_result()
   {
      var builder = DIContainer.Microsoft.CreateTestingContainerBuilder();
      builder.Registrar.JSonAppConfigFileConfigurationParameterProvider();
      await using var client = TypermediaClient.Build(builder, configure =>
      {
         if(PCTSerializerAttribute.Serializer == Serializer.Newtonsoft) configure.SystemTextJsonSerializer();
         else configure.NewtonsoftSerializer();
         configure.ConfigureTransport(registrar => registrar.NamedPipeEndpointTransportClient())
                  .DeclareRequiredTypeMappings(registrar => registrar.RequireIntegrationTestTypeMappings());
      });
      await client.ConnectAsync(_endpoint.Address!);
      var toAddress = await client.Navigator.GetAsync(new ConfirmRoute(new StreetAddress("Market Road")));
      ((StreetAddress)toAddress.ShipTo.Value).Street.Must().Be("Market Road");
      var toDepot = await client.Navigator.GetAsync(new ConfirmRoute(new CollectAtDepot()));
      toDepot.ShipTo.Value.Must().BeExactType<CollectAtDepot>();
   }

   sealed class Environment(FileInfo database) : IEndpointEnvironment
   {
      readonly FileInfo _database = database;
      public void Configure(EndpointBuilder endpointBuilder)
      {
         endpointBuilder.TransportProtocol(registrar => registrar.NamedPipeEndpointTransport());
         if(PCTSerializerAttribute.Serializer == Serializer.Newtonsoft) endpointBuilder.NewtonsoftSerializer();
         else endpointBuilder.SystemTextJsonSerializer();
      }

      public void ConfigureDomainDatabase(ExactlyOnceEndpointBuilder endpointBuilder) => endpointBuilder.SqliteDomainDatabase(_database);
   }

   sealed class Dispatch(TaskCompletionSource<Destination> received) : ExactlyOnceEndpointDeclaration<Dispatch>, IEndpointIdentity
   {
      readonly TaskCompletionSource<Destination> _received = received;
      public static string Name => "Dispatch";
      public static EndpointId Id { get; } = new(Guid.Parse("a08ed064-b8a4-4f69-be71-a7ef13178879"));
      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireIntegrationTestTypeMappings();
      protected override void RegisterDeferredTommandHandlers(IDeferredTommandHandlerRegistrar handle) =>
         handle.ForTommand((RouteDelivery delivery, IUnitOfWorkResolver _) =>
         {
            _received.TrySetResult(delivery.ShipTo);
            return Task.CompletedTask;
         });
      protected override void RegisterTueryHandlers(ITueryHandlerRegistrar handle) =>
         handle.ForTuery((ConfirmRoute route) => new ConfirmedRoute(route.ShipTo));
   }

   internal sealed class RouteDelivery(Destination destination) : Remotable.ExactlyOnce.Tommand
   {
      public Destination ShipTo { get; } = destination;
   }

   internal sealed class ConfirmRoute(Destination destination) : Remotable.NonTransactional.Tueries.Tuery<ConfirmedRoute>
   {
      public Destination ShipTo { get; } = destination;
   }

   internal sealed class ConfirmedRoute(Destination destination)
   {
      public Destination ShipTo { get; } = destination;
   }

   protected override async Task DisposeAsyncInternal()
   {
      await _host.DisposeAsync();
      _folder.Delete(recursive: true);
   }
}
