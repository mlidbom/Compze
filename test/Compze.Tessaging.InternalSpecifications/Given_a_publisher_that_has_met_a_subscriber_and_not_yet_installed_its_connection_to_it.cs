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

///<summary>An exactly-once publisher has met a subscriber and recorded it as a peer, so that what it publishes fans out to the<br/>
/// subscriber, and has not yet installed its connection to the subscriber, whose delivery stream delivers that. A testing host's<br/>
/// wait for rest must wait for the install, and for the delivery after it: in a CI run it didn't, and the host stopped its endpoints<br/>
/// before the subscriber had any of the three tevents published meanwhile.</summary>
///<remarks>An internal specification because the install follows the recording at once, with nothing a consumer can hold in<br/>
/// between. The specification holds the publisher's router, from before it records the subscriber, until it lets the install go on:<br/>
/// the install takes the router's monitor, and the hold has taken it first.</remarks>
public class Given_a_publisher_that_has_met_a_subscriber_and_not_yet_installed_its_connection_to_it : UniversalTestBase
{
   static readonly TimeSpan Patience = TimeSpan.FromSeconds(15);

   ///<summary>How long the specification gives the endpoints to come to rest while the install is held. They mustn't, however long<br/>
   /// they are given.</summary>
   static readonly TimeSpan TimeGivenToComeToRestWhileTheInstallIsHeld = TimeSpan.FromMilliseconds(250);

   readonly IThreadGate _theInstall = IThreadGate.NewClosed(WaitTimeout.Seconds(30), "TheInstallOfThePublishersConnectionToTheSubscriber");
   readonly ConcurrentQueue<TessageId> _handledByTheSubscriber = new();
   readonly TestingEndpointHost _host;
   readonly ExactlyOnceEndpoint _publisher;
   readonly ExactlyOnceEndpoint _subscriber;
   Task _holdOfThePublishersRouter = Task.CompletedTask;

   protected Given_a_publisher_that_has_met_a_subscriber_and_not_yet_installed_its_connection_to_it()
   {
      _host = CurrentTestsEndpointHost.Create();
      _publisher = _host.RegisterEndpoint(new Publisher(this));
      _subscriber = _host.RegisterEndpoint(new Subscriber(this));
   }

   protected override async Task InitializeAsyncInternal()
   {
      await _publisher.StartAsync();
      await _subscriber.StartAsync();
      await _host.AwaitEndpointsHaveMetEachOtherAsync();
   }

   protected override async Task DisposeAsyncInternal()
   {
      _theInstall.Open();
      await _holdOfThePublishersRouter.WaitAsync(Patience);
      await _host.DisposeAsync();
   }

   public class after_it_publishes_a_tevent_the_subscriber_handles : Given_a_publisher_that_has_met_a_subscriber_and_not_yet_installed_its_connection_to_it
   {
      readonly MyExactlyOnceTeventPublishedInOrder _tevent = new();
      bool _theEndpointsCameToRestWhileTheInstallWasHeld;
      IReadOnlyList<TessageId> _handledByTheSubscriberOnceTheEndpointsAreAtRest = [];

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         await _publisher.ServiceLocator.Resolve<IScopeFactory>().ExecuteUnitOfWorkAsync(it => it.Resolve<IUnitOfWorkTeventPublisher>().PublishAsync(_tevent));
         var atRest = _host.AwaitEndpointsAtRestAsync(Patience);
         try { _theEndpointsCameToRestWhileTheInstallWasHeld = await atRest.CompletesWithinAsync(TimeGivenToComeToRestWhileTheInstallIsHeld); }
         finally { _theInstall.Open(); }
         await atRest;
         _handledByTheSubscriberOnceTheEndpointsAreAtRest = [.._handledByTheSubscriber];
      }

      [PCT] public void the_endpoints_are_not_at_rest_while_the_install_is_held() => _theEndpointsCameToRestWhileTheInstallWasHeld.Must().BeFalse();
      [PCT] public void the_subscriber_has_handled_the_tevent_once_they_are() => _handledByTheSubscriberOnceTheEndpointsAreAtRest.Must().SequenceEqual([_tevent.Id]);
   }

   ///<summary>Holds the publisher's router from its first contact with the subscriber, before it records the subscriber, until<br/>
   /// <see cref="_theInstall"/> opens: a wait for a condition of the router's connections, whose condition the router evaluates<br/>
   /// holding its monitor, waits at the gate.</summary>
   sealed class HoldOfThePublishersRouterUntilTheInstall : IPeerLifecycleObserver
   {
      readonly Given_a_publisher_that_has_met_a_subscriber_and_not_yet_installed_its_connection_to_it _specification;
      internal HoldOfThePublishersRouterUntilTheInstall(Given_a_publisher_that_has_met_a_subscriber_and_not_yet_installed_its_connection_to_it specification) => _specification = specification;

      public async Task PeerMetForTheFirstTimeAsync(RememberedPeer peer, CancellationToken cancellationToken)
      {
         if(peer.Id != Subscriber.Id) return;
         var router = _specification._publisher.ServiceLocator.Resolve<ITessagingRouter>();
         _specification._holdOfThePublishersRouter = Task.RunOnDedicatedThreadAsync(() => router.TryAwaitConnectionsOrPeerMemorySatisfying(() =>
         {
            _specification._theInstall.AwaitPassThrough();
            return true;
         }, WaitTimeout.Seconds(30)));
         await _specification._theInstall.AwaitQueueLengthEqualToAsync(1, cancellationToken);
      }

      public Task<bool> PeerAdvertisementReplacedAsync(RememberedPeer previous, RememberedPeer current, CancellationToken cancellationToken) => Task.FromResult(false);
   }

   class Publisher : ExactlyOnceEndpointDeclaration<Publisher>, IEndpointIdentity
   {
      public static string Name => "PublisherMeetingASubscriber";
      public static EndpointId Id => new(Guid.Parse("5C7A90E2-3B14-4D6F-9E21-08B4F6D3A1C7"));

      readonly Given_a_publisher_that_has_met_a_subscriber_and_not_yet_installed_its_connection_to_it _specification;
      internal Publisher(Given_a_publisher_that_has_met_a_subscriber_and_not_yet_installed_its_connection_to_it specification) => _specification = specification;

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar
         .RequireTessagingInternalSpecificationTypeMappings()
         .Register(Singleton.ForSet<IPeerLifecycleObserver>().CreatedBy(() => new HoldOfThePublishersRouterUntilTheInstall(_specification)));
   }

   class Subscriber : ExactlyOnceEndpointDeclaration<Subscriber>, IEndpointIdentity
   {
      public static string Name => "SubscriberThePublisherMeets";
      public static EndpointId Id => new(Guid.Parse("A41E6F08-9C25-4B7D-8D3E-6F9027C5B4E1"));

      readonly Given_a_publisher_that_has_met_a_subscriber_and_not_yet_installed_its_connection_to_it _specification;
      internal Subscriber(Given_a_publisher_that_has_met_a_subscriber_and_not_yet_installed_its_connection_to_it specification) => _specification = specification;

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingInternalSpecificationTypeMappings();

      protected override void RegisterExactlyOnceTeventHandlers(IExactlyOnceTeventHandlerRegistrar handle) => handle
         .ForTevent((IMyExactlyOnceTeventPublishedInOrder.Published tevent, IUnitOfWorkResolver scope) =>
            scope.OnCommittedSuccessfully(() => _specification._handledByTheSubscriber.Enqueue(tevent.Id)));
   }
}
