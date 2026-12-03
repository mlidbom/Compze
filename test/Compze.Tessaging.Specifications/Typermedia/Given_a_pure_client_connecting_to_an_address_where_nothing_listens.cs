using Compze.DependencyInjection.Abstractions;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.BestEffort;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tessaging.Typermedia;
using Compze.Tessaging.Typermedia.Client;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using static Compze.Must.MustActions;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.Typermedia;

///<summary>What a pure client (<see cref="TypermediaClient"/>) is told when nothing listens at the address it connects to:<br/>
/// a <see cref="TessageNotExecutedException"/>, whatever the transport. Nothing was sent, so nothing can have executed.</summary>
public class Given_a_pure_client_connecting_to_an_address_where_nothing_listens : UniversalTestBase
{
   readonly TestingEndpointHost _host = CurrentTestsEndpointHost.Create();
   readonly BestEffortEndpoint _endpoint;
   EndpointAddress _addressWhereNothingListens = null!;

   public Given_a_pure_client_connecting_to_an_address_where_nothing_listens() => _endpoint = _host.RegisterEndpoint(new EndpointThatStopsDeclaration());

   protected override async Task InitializeAsyncInternal()
   {
      await _host.StartAsync();
      var addressTheEndpointListenedAt = _endpoint.Address!;
      await _endpoint.StopAsync();
      _addressWhereNothingListens = WithAPortNoServerIsEverGiven(addressTheEndpointListenedAt);
   }

   protected override async Task DisposeAsyncInternal() => await _host.DisposeAsync();

   [PCT] public async Task connecting_throws_TessageNotExecutedException() =>
      await InvokingAsync(() => CurrentTestsTypermediaClient.ConnectToAsync(_addressWhereNothingListens, registrar => registrar.RequireTessagingSpecificationTypeMappings()))
           .Must().ThrowAsync<TessageNotExecutedException>();

   ///<summary>The address with its port, if the transport's addresses have one, replaced by a port outside the range the<br/>
   /// operating system picks servers' ports from, so that nothing listens there now or later.</summary>
   ///<remarks>The port the endpoint listened at is free once it has stopped, and the operating system may give it to<br/>
   /// another test's server at any moment. A connect to it would then reach that server. A named pipe's address is never<br/>
   /// anyone else's.</remarks>
   static EndpointAddress WithAPortNoServerIsEverGiven(EndpointAddress address) =>
      address.Uri.Port == -1
         ? address
         : new EndpointAddress(new UriBuilder(address.Uri) { Port = 1 }.Uri);

   class EndpointThatStopsDeclaration : BestEffortEndpointDeclaration<EndpointThatStopsDeclaration>, IEndpointIdentity
   {
      public static string Name => "EndpointThatStops";
      public static EndpointId Id => new(Guid.Parse("b7b1e9a2-6f0c-4d57-9a43-2c8e5d1f7a60"));

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingSpecificationTypeMappings();

      protected override void RegisterTueryHandlers(ITueryHandlerRegistrar handle) => handle
         .ForTuery((GreetingTuery tuery) => new Greeting { Message = $"Hello {tuery.Name}!" });
   }
}
