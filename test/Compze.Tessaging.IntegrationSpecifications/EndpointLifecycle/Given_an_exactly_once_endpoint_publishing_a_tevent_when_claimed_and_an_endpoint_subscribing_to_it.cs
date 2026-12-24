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
using Compze.Tessaging.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading;
using Compze.Threading.Testing;
using Compze.UnitOfWork;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.IntegrationSpecifications.EndpointLifecycle;

///<summary>Two exactly-once endpoints discover each other. The publisher emits a <see cref="PublishedWhenClaimed"/><br/>
/// on each startup through <see cref="ExactlyOnceEndpointBuilder.OnClaimed"/>. Both endpoints retain their<br/>
/// identities and domain databases across restarts.</summary>
public abstract class Given_an_exactly_once_endpoint_publishing_a_tevent_when_claimed_and_an_endpoint_subscribing_to_it : UniversalTestBase
{
   IDependencyInjectionContainer _root = null!;
   TestingEndpointHost _host = null!;
   int _publisherStartCount;

   ///<summary>The start of the publisher that each tevent the subscriber handled names, in the order it handled them.</summary>
   protected ConcurrentQueue<int> ObservedPublisherStarts { get; } = new();

   ///<summary>The gate the subscriber's handler passes through, as it handles each tevent.</summary>
   protected IThreadGate SubscriberHandlingGate { get; } = IThreadGate.NewOpen(WaitTimeout.Seconds(30), "the subscriber's handling of the tevents published when claimed");

   protected override async Task InitializeAsyncInternal()
   {
      _root = TestEnv.DIContainer.CreateTestingContainerBuilder()
                     ._mutate(it => it.Registrar.RegisterMatrixDbPoolIfNeeded())
                     .Build();
      await StartHostAsync();
      await _host.AwaitEndpointsHaveDiscoveredEachOtherAsync();
      await _host.DisposeAsync();
   }

   protected override async Task DisposeAsyncInternal()
   {
      await _host.DisposeAsync();
      await _root.DisposeAsync();
   }

   ///<summary>Starts a new host with both endpoints: the publisher's work when claimed publishes the tevent of its next start.</summary>
   protected async Task StartHostAsync()
   {
      _host = MatrixEndpointHost.Create(_root);
      _host.RegisterEndpoint(new Publisher(++_publisherStartCount));
      _host.RegisterEndpoint(new Subscriber(this));
      await _host.StartAsync();
   }

   ///<summary>Disposes the host after the first observation. Disposal waits until no tessages remain in flight.</summary>
   protected async Task AwaitSubscriberHandlingAndDisposeHostAsync()
   {
      await SubscriberHandlingGate.AwaitAsync(it => it.Passed >= 1);
      await _host.DisposeAsync();
   }

   public class when_a_host_starts_them_again : Given_an_exactly_once_endpoint_publishing_a_tevent_when_claimed_and_an_endpoint_subscribing_to_it
   {
      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         await StartHostAsync();
         await AwaitSubscriberHandlingAndDisposeHostAsync();
      }

      [PCT] public void the_subscriber_handles_the_tevent_the_publisher_published_when_claimed_in_its_second_start_once() =>
         ObservedPublisherStarts.Must().Satisfy(it => it.Count(start => start == 2) == 1);

      [PCT] public void the_subscriber_never_handles_the_tevent_published_on_the_first_claim_before_the_publisher_discovered_it() =>
         ObservedPublisherStarts.Must().Satisfy(it => !it.Contains(1));
   }

   class Publisher : ExactlyOnceEndpointDeclaration<Publisher>, IEndpointIdentity
   {
      readonly int _start;

      internal Publisher(int start) => _start = start;

      public static string Name => "WhenClaimedPublisher";
      public static EndpointId Id => new(Guid.Parse("6D2F8B41-0C7E-4A93-B5D1-E84A27C9F360"));

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireIntegrationSpecificationTypeMappings();

      protected override void Declare(ExactlyOnceEndpointBuilder endpoint) =>
         endpoint.OnClaimed((resolver, cancellationToken) =>
                     resolver.Resolve<IScopeFactory>().ExecuteUnitOfWorkAsync(unitOfWork => unitOfWork.Resolve<IUnitOfWorkTeventPublisher>().PublishAsync(new PublishedWhenClaimed(_start), cancellationToken)));
   }

   class Subscriber : ExactlyOnceEndpointDeclaration<Subscriber>, IEndpointIdentity
   {
      readonly Given_an_exactly_once_endpoint_publishing_a_tevent_when_claimed_and_an_endpoint_subscribing_to_it _specification;

      internal Subscriber(Given_an_exactly_once_endpoint_publishing_a_tevent_when_claimed_and_an_endpoint_subscribing_to_it specification) => _specification = specification;

      public static string Name => "WhenClaimedSubscriber";
      public static EndpointId Id => new(Guid.Parse("A41C6E93-7B28-4F05-9D3A-2E6B81F7C054"));

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireIntegrationSpecificationTypeMappings();

      protected override void RegisterExactlyOnceTeventHandlers(IExactlyOnceTeventHandlerRegistrar handle) => handle
         .ForTevent(async (IPublisherStartTevent.Claimed tevent) =>
          {
             _specification.ObservedPublisherStarts.Enqueue(tevent.Start);
             await _specification.SubscriberHandlingGate.AwaitPassThroughAsync();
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
