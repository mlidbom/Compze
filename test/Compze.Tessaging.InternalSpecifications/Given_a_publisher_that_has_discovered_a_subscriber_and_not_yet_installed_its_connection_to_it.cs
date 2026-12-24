using System.Collections.Concurrent;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tessaging.Peers;
using Compze.Tessaging.Peers._private;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging._private.Routing;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading;
using Compze.Threading.Tasks;
using Compze.Threading.Testing;
using Compze.UnitOfWork;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.InternalSpecifications;

///<summary>An exactly-once publisher has discovered a subscriber and recorded it as a peer, so that what it publishes fans out to the<br/>
/// subscriber, and has not yet installed its connection to the subscriber, whose delivery stream delivers that. A testing host's<br/>
/// wait for rest must wait for the install, and for the delivery after it: in a CI run it didn't, and the host stopped its endpoints<br/>
/// before the subscriber had any of the three tevents published meanwhile.</summary>
///<remarks>An internal specification because the install follows the recording at once, with nothing a consumer can hold in<br/>
/// between. The specification holds the publisher's router, from before it records the subscriber, until it lets the install go on:<br/>
/// the install takes the router's monitor, and the hold has taken it first.</remarks>
public class Given_a_publisher_that_has_discovered_a_subscriber_and_not_yet_installed_its_connection_to_it : UniversalTestBase
{
   static readonly TimeSpan TestTimeout = TimeSpan.FromSeconds(15);

   ///<summary>How long the specification gives the endpoints to reach zero tessages in flight while the install is held. They mustn't, however long<br/>
   /// they are given.</summary>
   static readonly TimeSpan InFlightWaitTimeout = TimeSpan.FromMilliseconds(250);

   readonly IThreadGate _connectionInstallation = IThreadGate.NewClosed(WaitTimeout.Seconds(30), "PublisherConnectionInstallation");
   readonly ConcurrentQueue<TessageId> _subscriberHandling = new();
   readonly TestingEndpointHost _host;
   readonly ExactlyOnceEndpoint _publisher;
   readonly ExactlyOnceEndpoint _subscriber;
   Task _publisherRouterHold = Task.CompletedTask;

   protected Given_a_publisher_that_has_discovered_a_subscriber_and_not_yet_installed_its_connection_to_it()
   {
      _host = MatrixEndpointHost.Create();
      _publisher = _host.RegisterEndpoint(new Publisher(this));
      _subscriber = _host.RegisterEndpoint(new Subscriber(this));
   }

   protected override async Task InitializeAsyncInternal()
   {
      await _publisher.StartAsync();
      await _subscriber.StartAsync();
      await _host.AwaitEndpointsHaveDiscoveredEachOtherAsync();
   }

   protected override async Task DisposeAsyncInternal()
   {
      _connectionInstallation.Open();
      await _publisherRouterHold.WaitAsync(TestTimeout);
      await _host.DisposeAsync();
   }

   public class after_it_publishes_a_tevent_the_subscriber_handles : Given_a_publisher_that_has_discovered_a_subscriber_and_not_yet_installed_its_connection_to_it
   {
      readonly OrderedTevent _tevent = new();
      bool _noTessagesInFlightDuringInstallation;
      IReadOnlyList<TessageId> _handledWhenNoTessagesInFlight = [];

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         await _publisher.ServiceLocator.Resolve<IScopeFactory>().ExecuteUnitOfWorkAsync(it => it.Resolve<IUnitOfWorkTeventPublisher>().PublishAsync(_tevent));
         var noTessagesInFlight = _host.AwaitNoTessagesInFlightAsync(TestTimeout);
         try { _noTessagesInFlightDuringInstallation = await noTessagesInFlight.CompletesWithinAsync(InFlightWaitTimeout); }
         finally { _connectionInstallation.Open(); }
         await noTessagesInFlight;
         _handledWhenNoTessagesInFlight = [.._subscriberHandling];
      }

      [PCT] public void the_endpoints_still_have_tessages_in_flight_while_installation_is_blocked() => _noTessagesInFlightDuringInstallation.Must().BeFalse();
      [PCT] public void the_subscriber_has_handled_the_tevent_once_no_tessages_are_in_flight() => _handledWhenNoTessagesInFlight.Must().SequenceEqual([_tevent.Id]);
   }

   ///<summary>Holds the publisher's router from its first contact with the subscriber, before it records the subscriber, until<br/>
   /// <see cref="Given_a_publisher_that_has_discovered_a_subscriber_and_not_yet_installed_its_connection_to_it._connectionInstallation"/> opens: a wait for a condition of the router's connections, whose condition the router evaluates<br/>
   /// holding its monitor, waits at the gate.</summary>
   sealed class PublisherRouterInstallationGate : IPeerLifecycleObserver
   {
      readonly Given_a_publisher_that_has_discovered_a_subscriber_and_not_yet_installed_its_connection_to_it _specification;
      internal PublisherRouterInstallationGate(Given_a_publisher_that_has_discovered_a_subscriber_and_not_yet_installed_its_connection_to_it specification) => _specification = specification;

      public async Task PeerDiscoveredAsync(KnownPeer peer, CancellationToken cancellationToken)
      {
         if(peer.Id != Subscriber.Id) return;
         var router = _specification._publisher.ServiceLocator.Resolve<ITessagingRouter>();
         _specification._publisherRouterHold = Task.RunOnDedicatedThreadAsync(() => router.TryAwaitRoutingCondition(() =>
         {
            _specification._connectionInstallation.AwaitPassThrough();
            return true;
         }, WaitTimeout.Seconds(30)));
         await _specification._connectionInstallation.AwaitQueueLengthEqualToAsync(1, cancellationToken);
      }

      public Task<bool> PeerAdvertisementReplacedAsync(KnownPeer previous, KnownPeer current, CancellationToken cancellationToken) => Task.FromResult(false);

      public Task AdvertisementInEffectAsync(KnownPeer peer, CancellationToken cancellationToken) => Task.CompletedTask;
   }

   class Publisher : ExactlyOnceEndpointDeclaration<Publisher>, IEndpointIdentity
   {
      public static string Name => "PublisherMeetingASubscriber";
      public static EndpointId Id => new(Guid.Parse("5C7A90E2-3B14-4D6F-9E21-08B4F6D3A1C7"));

      readonly Given_a_publisher_that_has_discovered_a_subscriber_and_not_yet_installed_its_connection_to_it _specification;
      internal Publisher(Given_a_publisher_that_has_discovered_a_subscriber_and_not_yet_installed_its_connection_to_it specification) => _specification = specification;

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar
         .RequireTessagingInternalSpecificationTypeMappings()
         .Register(Singleton.ForSet<IPeerLifecycleObserver>().CreatedBy(() => new PublisherRouterInstallationGate(_specification)));
   }

   class Subscriber : ExactlyOnceEndpointDeclaration<Subscriber>, IEndpointIdentity
   {
      public static string Name => "SubscriberThePublisherMeets";
      public static EndpointId Id => new(Guid.Parse("A41E6F08-9C25-4B7D-8D3E-6F9027C5B4E1"));

      readonly Given_a_publisher_that_has_discovered_a_subscriber_and_not_yet_installed_its_connection_to_it _specification;
      internal Subscriber(Given_a_publisher_that_has_discovered_a_subscriber_and_not_yet_installed_its_connection_to_it specification) => _specification = specification;

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingInternalSpecificationTypeMappings();

      protected override void RegisterExactlyOnceTeventHandlers(IExactlyOnceTeventHandlerRegistrar handle) => handle
         .ForTevent((IOrderedTevent.Published tevent, IUnitOfWorkResolver scope) =>
            scope.OnCommittedSuccessfully(() => _specification._subscriberHandling.Enqueue(tevent.Id)));
   }
}
