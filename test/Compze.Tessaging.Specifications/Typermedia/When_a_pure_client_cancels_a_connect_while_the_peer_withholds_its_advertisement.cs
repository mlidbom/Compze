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

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.Typermedia;

///<summary>A pure client (<see cref="TypermediaClient"/>) whose caller gives up a connect while the peer it connects to<br/>
/// withholds its advertisement, as an endpoint that hangs does.</summary>
public abstract class When_a_pure_client_cancels_a_connect_while_the_peer_withholds_its_advertisement : UniversalTestBase
{
   static readonly TimeSpan ConnectTimeout = TimeSpan.FromSeconds(15);

   readonly TestingEndpointHost _host = CurrentTestsEndpointHost.Create();
   private protected BestEffortEndpoint Endpoint { get; }
   private protected TypermediaClient Client { get; } = CurrentTestsTypermediaClient.Build(registrar => registrar.RequireTessagingSpecificationTypeMappings());
   private protected Task CancelledConnect { get; private set; } = Task.CompletedTask;

   protected When_a_pure_client_cancels_a_connect_while_the_peer_withholds_its_advertisement() => Endpoint = _host.RegisterEndpoint(new GreetingEndpoint());

   ///<summary>Starts the client's connect to <paramref name="peer"/>, which <paramref name="cancellation"/> cancels: a task that ends as<br/>
   /// the connect does.</summary>
   private protected abstract Task StartConnection(EndpointAddress peer, CancellationToken cancellation);

   protected override async Task InitializeAsyncInternal()
   {
      await _host.StartAsync();
      using var timeout = new CancellationTokenSource(ConnectTimeout);
      await using var peer = PeerWithholdingItsAnswer.ListeningOnTheCurrentTestsTransport();
      using var cancellation = new CancellationTokenSource();
      CancelledConnect = StartConnection(peer.Address, cancellation.Token);
      await peer.AwaitARequestAsync(timeout.Token);
      await cancellation.CancelAsync();
      //The specifications assert on the connect's status, which shows a connect still waiting as well as one that ended.
      try { await CancelledConnect.WaitAsync(timeout.Token); }
      catch(OperationCanceledException) {}
   }

   protected override async Task DisposeAsyncInternal()
   {
      await Client.DisposeAsync();
      await _host.DisposeAsync();
   }

   public class through_ConnectAsync : When_a_pure_client_cancels_a_connect_while_the_peer_withholds_its_advertisement
   {
      private protected override Task StartConnection(EndpointAddress peer, CancellationToken cancellation) => Client.ConnectAsync(peer, cancellation);

      [PCT] public void the_connect_ends_cancelled_while_the_peer_still_withholds_its_advertisement() => CancelledConnect.Status.Must().Be(TaskStatus.Canceled);

      [PCT] public async Task the_client_then_connects_to_an_endpoint_and_navigates_it()
      {
         await Client.ConnectAsync(Endpoint.Address!);
         (await Client.Navigator.GetAsync(new GreetingTuery { Name = "Ada" })).Message.Must().Be("Hello Ada!");
      }
   }

   public class through_the_synchronous_Connect : When_a_pure_client_cancels_a_connect_while_the_peer_withholds_its_advertisement
   {
      ///<summary>The synchronous connect waits on a thread of its own, so that the specification can cancel it meanwhile.</summary>
      private protected override Task StartConnection(EndpointAddress peer, CancellationToken cancellation) =>
         Task.Factory.StartNew(() => Client.Connect(peer, cancellation), cancellation, TaskCreationOptions.LongRunning, TaskScheduler.Default);

      [PCT] public void the_connect_ends_cancelled_while_the_peer_still_withholds_its_advertisement() => CancelledConnect.Status.Must().Be(TaskStatus.Canceled);

      [PCT] public void the_client_then_connects_to_an_endpoint_and_navigates_it()
      {
         Client.Connect(Endpoint.Address!);
         Client.Navigator.Get(new GreetingTuery { Name = "Ada" }).Message.Must().Be("Hello Ada!");
      }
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
