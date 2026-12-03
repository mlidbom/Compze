using Compze.DependencyInjection.Abstractions;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.BestEffort;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tessaging.Typermedia;
using Compze.Tessaging.Typermedia.Client;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.Typermedia;

///<summary>A pure client (<see cref="TypermediaClient"/>) whose caller gives up a connect while the peer it connects to<br/>
/// withholds its advertisement, as an endpoint that hangs does.</summary>
public class When_a_pure_client_cancels_a_connect_while_the_peer_withholds_its_advertisement : UniversalTestBase
{
   static readonly TimeSpan Patience = TimeSpan.FromSeconds(15);

   readonly TestingEndpointHost _host = CurrentTestsEndpointHost.Create();
   readonly BestEffortEndpoint _endpoint;
   readonly TypermediaClient _client = CurrentTestsTypermediaClient.Build(registrar => registrar.RequireTessagingSpecificationTypeMappings());
   Task _cancelledConnect = Task.CompletedTask;

   public When_a_pure_client_cancels_a_connect_while_the_peer_withholds_its_advertisement() => _endpoint = _host.RegisterEndpoint(new GreetingEndpoint());

   protected override async Task InitializeAsyncInternal()
   {
      await _host.StartAsync();
      using var patience = new CancellationTokenSource(Patience);
      await using var peer = PeerWithholdingItsAnswer.ListeningOnTheCurrentTestsTransport();
      using var cancellation = new CancellationTokenSource();
      _cancelledConnect = _client.ConnectAsync(peer.Address, cancellation.Token);
      await peer.AwaitARequestAsync(patience.Token);
      await cancellation.CancelAsync();
      //The specifications assert on the connect's status, which shows a connect still waiting as well as one that ended.
      try { await _cancelledConnect.WaitAsync(patience.Token); }
      catch(OperationCanceledException) {}
   }

   protected override async Task DisposeAsyncInternal()
   {
      await _client.DisposeAsync();
      await _host.DisposeAsync();
   }

   [PCT] public void the_connect_ends_cancelled_while_the_peer_still_withholds_its_advertisement() => _cancelledConnect.Status.Must().Be(TaskStatus.Canceled);

   [PCT] public async Task the_client_then_connects_to_an_endpoint_and_navigates_it()
   {
      await _client.ConnectAsync(_endpoint.Address!);
      (await _client.Navigator.GetAsync(new GreetingTuery { Name = "Ada" })).Message.Must().Be("Hello Ada!");
   }

   class GreetingEndpoint : BestEffortEndpointDeclaration<GreetingEndpoint>, IEndpointIdentity
   {
      public static string Name => nameof(GreetingEndpoint);
      public static EndpointId Id => new(Guid.Parse("8F1C2D3E-4A5B-4C6D-9E7F-0A1B2C3D4E5F"));

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingSpecificationTypeMappings();

      protected override void RegisterTueryHandlers(ITueryHandlerRegistrar handle) => handle
         .ForTuery((GreetingTuery tuery) => new Greeting { Message = $"Hello {tuery.Name}!" });
   }
}
