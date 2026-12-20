using System.Collections.Concurrent;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.TessageTypes;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading;
using Compze.Threading.Testing;
using Compze.UnitOfWork;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.Tessaging.EndpointLifecycle;

///<summary>Two exactly-once endpoints, which a host starts on fresh domain databases, and which meet: a publisher, whose work when claimed<br/>
/// (<see cref="ExactlyOnceEndpointBuilder.WhenClaimed"/>) publishes, in a unit of work, a <see cref="PublishedWhenClaimed"/> naming the<br/>
/// start it was published in; and a subscriber, which handles it. Each endpoint keeps its identity, and so its domain database, through every<br/>
/// host that starts it.</summary>
public abstract class Given_an_exactly_once_endpoint_publishing_a_tevent_when_claimed_and_an_endpoint_subscribing_to_it : UniversalTestBase
{
   IDependencyInjectionContainer _root = null!;
   TestingEndpointHost _host = null!;
   int _startsOfThePublisher;

   ///<summary>The start of the publisher that each tevent the subscriber handled names, in the order it handled them.</summary>
   protected ConcurrentQueue<int> StartsNamedByTheTeventsTheSubscriberHandled { get; } = new();

   ///<summary>The gate the subscriber's handler passes through, as it handles each tevent.</summary>
   protected IThreadGate TheSubscribersHandling { get; } = IThreadGate.NewOpen(WaitTimeout.Seconds(30), "the subscriber's handling of the tevents published when claimed");

   protected override async Task InitializeAsyncInternal()
   {
      _root = TestEnv.DIContainer.CreateTestingContainerBuilder()
                     ._mutate(it => it.Registrar.CurrentTestsDbPoolIfNotCloneContainer())
                     .Build();
      await StartTheHostAsync();
      await _host.AwaitEndpointsHaveDiscoveredEachOtherAsync();
      await _host.DisposeAsync();
   }

   protected override async Task DisposeAsyncInternal()
   {
      await _host.DisposeAsync();
      await _root.DisposeAsync();
   }

   ///<summary>Starts a new host with both endpoints: the publisher's work when claimed publishes the tevent of its next start.</summary>
   protected async Task StartTheHostAsync()
   {
      _host = CurrentTestsEndpointHost.Create(_root);
      _host.RegisterEndpoint(new Publisher(++_startsOfThePublisher));
      _host.RegisterEndpoint(new Subscriber(this));
      await _host.StartAsync();
   }

   ///<summary>The host is disposed once the subscriber has handled a tevent, which waits until both endpoints are at rest: until the<br/>
   /// subscriber has handled every tevent delivered to it.</summary>
   protected async Task DisposeTheHostOnceTheSubscriberHasHandledATeventAsync()
   {
      await TheSubscribersHandling.AwaitAsync(it => it.Passed >= 1);
      await _host.DisposeAsync();
   }

   public class when_a_host_starts_them_again : Given_an_exactly_once_endpoint_publishing_a_tevent_when_claimed_and_an_endpoint_subscribing_to_it
   {
      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         await StartTheHostAsync();
         await DisposeTheHostOnceTheSubscriberHasHandledATeventAsync();
      }

      [PCT] public void the_subscriber_handles_the_tevent_the_publisher_published_when_claimed_in_its_second_start_once() =>
         StartsNamedByTheTeventsTheSubscriberHandled.Must().Satisfy(it => it.Count(start => start == 2) == 1);

      [PCT] public void the_subscriber_never_handles_the_tevent_the_publisher_published_when_claimed_in_its_first_start_before_they_had_met() =>
         StartsNamedByTheTeventsTheSubscriberHandled.Must().Satisfy(it => !it.Contains(1));
   }

   class Publisher : ExactlyOnceEndpointDeclaration<Publisher>, IEndpointIdentity
   {
      readonly int _start;

      internal Publisher(int start) => _start = start;

      public static string Name => "WhenClaimedPublisher";
      public static EndpointId Id => new(Guid.Parse("6D2F8B41-0C7E-4A93-B5D1-E84A27C9F360"));

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireIntegrationTestTypeMappings();

      protected override void Declare(ExactlyOnceEndpointBuilder endpoint) =>
         endpoint.WhenClaimed((resolver, cancellationToken) =>
                     resolver.Resolve<IScopeFactory>().ExecuteUnitOfWorkAsync(unitOfWork => unitOfWork.Resolve<IUnitOfWorkTeventPublisher>().PublishAsync(new PublishedWhenClaimed(_start), cancellationToken)));
   }

   class Subscriber : ExactlyOnceEndpointDeclaration<Subscriber>, IEndpointIdentity
   {
      readonly Given_an_exactly_once_endpoint_publishing_a_tevent_when_claimed_and_an_endpoint_subscribing_to_it _specification;

      internal Subscriber(Given_an_exactly_once_endpoint_publishing_a_tevent_when_claimed_and_an_endpoint_subscribing_to_it specification) => _specification = specification;

      public static string Name => "WhenClaimedSubscriber";
      public static EndpointId Id => new(Guid.Parse("A41C6E93-7B28-4F05-9D3A-2E6B81F7C054"));

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireIntegrationTestTypeMappings();

      protected override void RegisterExactlyOnceTeventHandlers(IExactlyOnceTeventHandlerRegistrar handle) => handle
         .ForTevent(async (IPublisherStartTevent.Claimed tevent) =>
          {
             _specification.StartsNamedByTheTeventsTheSubscriberHandled.Enqueue(tevent.Start);
             await _specification.TheSubscribersHandling.AwaitPassThroughAsync();
          });
   }
}

///<summary>A start of the publisher, which the tevent names by its number.</summary>
public interface IPublisherStartTevent : IExactlyOnceTevent
{
   int Start { get; }

   ///<summary>The publisher's endpoint was claimed in the start: its work when claimed published this.</summary>
   interface Claimed : IPublisherStartTevent;
}

///<inheritdoc cref="IPublisherStartTevent.Claimed"/>
public class PublishedWhenClaimed(int start) : IPublisherStartTevent.Claimed
{
   public TessageId Id { get; private set; } = TessageId.New();
   public int Start { get; private set; } = start;
}
