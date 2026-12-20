using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Hosting;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.BestEffort;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tessaging.Specifications.Typermedia;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.Typermedia;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading;
using Compze.Threading.Testing;
using static Compze.Tessaging.Specifications.BestEffort.DeliveryRelay;

namespace Compze.Tessaging.Specifications.BestEffort;

public partial class Given_a_best_effort_publication
{
   [PCT] public async Task the_publishers_testing_host_has_no_tessages_in_flight_and_disposes_after_delivery_to_a_production_host()
   {
      using var discovery = new ControlledEndpointDiscovery();
      await using var receiving = EndpointHost.Production.Create(() => TestEnv.DIContainer.CreateTestingContainerBuilder(), new DiscoveryEnvironment());
      var subscriber = new OrdinarySubscriber();
      var receiver = receiving.RegisterEndpoint(subscriber);
      await receiving.StartAsync();

      await using var relay = await DeliveryRelay.StartAsync(receiver.Address!);
      await using var sending = CurrentTestsEndpointHost.Create();
      var sender = await StartPublisherAsync(sending, discovery, new ControlledEndpointDiscovery.Peer(receiver, typeof(AddTuery), relay.Address));
      var publisher = sender.ServiceLocator.Resolve<IIndependentTeventPublisher>();
      var acknowledgement = relay.Interrupt(Exchange.BestEffortTevent, At.Reply);
      await publisher.PublishAsync(new CountedPublication { Number = 1 });
      await acknowledgement.Arrived;
      var wait = sending.AwaitNoTessagesInFlightAsync();
      try { wait.IsCompleted.Must().BeFalse(); }
      finally { acknowledgement.Forward(); }
      await wait;
      (await subscriber.NextAsync()).Must().Be(1);
   }

   [PCT] public Task a_second_testing_host_counts_the_tevent_while_handling_it_and_both_hosts_finish_with_no_tessages_in_flight() =>
      PublishBetweenTestingHostsAsync(retireConnectionWhileHandling: false);

   [PCT] public Task retiring_the_connection_ends_delivery_while_the_other_host_still_counts_handling() =>
      PublishBetweenTestingHostsAsync(retireConnectionWhileHandling: true);

   static async Task PublishBetweenTestingHostsAsync(bool retireConnectionWhileHandling)
   {
      using var discovery = new ControlledEndpointDiscovery();
      await using var receiving = CurrentTestsEndpointHost.Create();
      var subscriber = new HeldSubscriber();
      var receiver = receiving.RegisterEndpoint(subscriber);
      await receiving.StartAsync();

      await using var sending = CurrentTestsEndpointHost.Create();
      var sender = await StartPublisherAsync(sending, discovery, new ControlledEndpointDiscovery.Peer(receiver, typeof(AddTuery)));
      await sender.ServiceLocator.Resolve<IIndependentTeventPublisher>().PublishAsync(new CountedPublication());
      if(retireConnectionWhileHandling)
      {
         await subscriber.AwaitHandlingStartedAsync();
         await discovery.DiscoverAsync(sender);
         await sending.AwaitNoTessagesInFlightAsync();
      }
      await subscriber.AssertHostWaitsForHandlingAsync(receiving);
      await sending.AwaitNoTessagesInFlightAsync();
   }

   [PCT] public async Task a_testing_host_waits_for_its_own_subscriber_to_handle_the_tevent()
   {
      await using var host = CurrentTestsEndpointHost.Create();
      var sender = host.RegisterEndpoint(new Publisher());
      var subscriber = new HeldSubscriber();
      host.RegisterEndpoint(subscriber);
      await host.StartAsync();
      await host.AwaitEndpointsHaveDiscoveredEachOtherAsync();
      await sender.ServiceLocator.Resolve<IIndependentTeventPublisher>().PublishAsync(new CountedPublication());
      await subscriber.AssertHostWaitsForHandlingAsync(host);
   }

   static async Task<BestEffortEndpoint> StartPublisherAsync(TestingEndpointHost host, ControlledEndpointDiscovery discovery, ControlledEndpointDiscovery.Peer subscriber)
   {
      var sender = host.RegisterEndpoint(new Publisher(), new ControlledDiscoveryEnvironment(host.EnvironmentWithoutEndpointRegistry, discovery));
      await host.StartAsync();
      await discovery.DiscoverAsync(sender, subscriber);
      return sender;
   }

   sealed class ControlledDiscoveryEnvironment(IEndpointEnvironment environment, ControlledEndpointDiscovery discovery) : IEndpointEnvironment
   {
      readonly IEndpointEnvironment _environment = environment;
      readonly ControlledEndpointDiscovery _discovery = discovery;

      public void Configure(EndpointBuilder endpointBuilder)
      {
         _environment.Configure(endpointBuilder);
         endpointBuilder.DiscoverEndpointsThrough(_discovery.Registry);
      }

      public void ConfigureDomainDatabase(ExactlyOnceEndpointBuilder endpointBuilder) => _environment.ConfigureDomainDatabase(endpointBuilder);
   }

   sealed class HeldSubscriber : BestEffortEndpointDeclaration<HeldSubscriber>, IEndpointIdentity
   {
      readonly IThreadGate _handler = IThreadGate.NewClosed(WaitTimeout.Seconds(30), "HandlingThePublication");
      public static string Name => nameof(HeldSubscriber);
      public static EndpointId Id { get; } = new(Guid.Parse("f8f4ea65-33ac-4d26-8f00-1cccef8f970f"));
      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingSpecificationTypeMappings();
      protected override void RegisterTueryHandlers(ITueryHandlerRegistrar handle) => handle.ForTuery((AddTuery it) => new NumberResource { Value = it.Left + it.Right });
      protected override void RegisterBestEffortTeventHandlers(IBestEffortTeventHandlerRegistrar handle) =>
         handle.ForTevent((ICountTevent.Published _) => _handler.AwaitPassThroughAsync());

      internal Task AwaitHandlingStartedAsync() => _handler.AwaitQueueLengthEqualToAsync(1);

      internal async Task AssertHostWaitsForHandlingAsync(TestingEndpointHost host)
      {
         await AwaitHandlingStartedAsync();
         var wait = host.AwaitNoTessagesInFlightAsync();
         try { wait.IsCompleted.Must().BeFalse(); }
         finally { _handler.Open(); }
         await wait;
         _handler.Passed.Must().Be(1);
      }
   }
}
