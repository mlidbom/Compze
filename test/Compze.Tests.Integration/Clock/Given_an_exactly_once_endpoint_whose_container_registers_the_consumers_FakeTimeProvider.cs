using Compze.Abstractions;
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
using Compze.Teventive;
using Compze.Teventive.Taggregates.BaseClasses;
using Compze.Teventive.Taggregates.Tevents;
using Compze.Teventive.TaggregateStores;
using Compze.Teventive.TeventStore.Wiring;
using Compze.Tests.Common;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Underscore;
using Microsoft.Extensions.Time.Testing;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.Clock;

///<summary>A consumer registers its <see cref="FakeTimeProvider"/> in an exactly-once endpoint's container, and its own code reads the<br/>
/// time from the container too. Moving that one clock moves the time for the consumer's code and Compze's alike: a taggregate's<br/>
/// tevents are stamped with it, and a tevent the consumer schedules comes due by it.</summary>
public class Given_an_exactly_once_endpoint_whose_container_registers_the_consumers_FakeTimeProvider : UniversalTestBase
{
   static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);
   static readonly DateTimeOffset Start = new(2031, 1, 1, 0, 0, 0, TimeSpan.Zero);
   static readonly TimeSpan Term = TimeSpan.FromDays(30);
   readonly FakeTimeProvider _clock = new(Start);
   readonly IDependencyInjectionContainer _root = TestEnv.DIContainer.CreateTestingContainerBuilder()
      ._mutate(it => it.Registrar.CurrentTestsDbPoolWithOneConnectionPerDatabase()).Build();
   readonly EntityId _subscriptionId = EntityId.New();
   readonly TaskCompletionSource _expired = new(TaskCreationOptions.RunContinuationsAsynchronously);
   TestingEndpointHost _host = null!;
   IScopeFactory _scopes = null!;

   protected override async Task InitializeAsyncInternal()
   {
      _host = CurrentTestsEndpointHost.Create(_root);
      _scopes = _host.RegisterEndpoint(new Subscriptions(this)).ServiceLocator.Resolve<IScopeFactory>();
      await _host.StartAsync();
   }

   protected override async Task DisposeAsyncInternal()
   {
      try { await _host.DisposeAsync(); }
      finally { await _root.DisposeAsync(); }
   }

   Subscription TheSubscription() => _scopes.ExecuteUnitOfWork(scope => scope.TaggregateStoreUpdater().GetForUpdate<Subscription>(_subscriptionId));

   public class after_a_unit_of_work_starts_a_subscription_and_schedules_the_end_of_its_term_by_the_containers_clock : Given_an_exactly_once_endpoint_whose_container_registers_the_consumers_FakeTimeProvider
   {
      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         await _scopes.ExecuteUnitOfWorkAsync(async scope =>
         {
            scope.TaggregateStoreUpdater().Create<Subscription>().Start(_subscriptionId);
            var endOfTheTerm = scope.Resolve<TimeProvider>().GetUtcNow() + Term;
            await scope.Resolve<IUnitOfWorkTeventPublisher>().PublishAtAsync(new SubscriptionTermTevent.Ended(_subscriptionId), endOfTheTerm);
         });
      }

      [PCT] public void the_subscription_started_at_the_time_of_the_consumers_clock() => TheSubscription().StartedAt.Must().Be(Start);

      [PCT] public void the_subscription_has_not_expired() => TheSubscription().ExpiredAt.Must().BeNull();

      public class and_the_consumer_moves_its_clock_to_the_end_of_the_term : after_a_unit_of_work_starts_a_subscription_and_schedules_the_end_of_its_term_by_the_containers_clock
      {
         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            _clock.SetUtcNow(Start + Term);
            await _expired.Task.WaitAsync(Patience);
         }

         [PCT] public void the_scheduled_end_of_the_term_came_due_and_expired_the_subscription_at_the_moved_time() =>
            TheSubscription().ExpiredAt.Must().Be(Start + Term);
      }
   }

   void Receive(ISubscriptionTermTevent.IEnded ended, IUnitOfWorkResolver scope)
   {
      scope.TaggregateStoreUpdater().GetForUpdate<Subscription>(ended.Subscription).Expire();
      scope.OnCommittedSuccessfully(() => _expired.TrySetResult());
   }

   sealed class Subscriptions(Given_an_exactly_once_endpoint_whose_container_registers_the_consumers_FakeTimeProvider scenario) : ExactlyOnceEndpointDeclaration<Subscriptions>, IEndpointIdentity
   {
      readonly Given_an_exactly_once_endpoint_whose_container_registers_the_consumers_FakeTimeProvider _scenario = scenario;
      public static string Name => "Subscriptions";
      public static EndpointId Id { get; } = new(Guid.Parse("27111eda-4cad-4e09-bc2f-3c1ddd865d28"));

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireIntegrationTestTypeMappings();

      protected override void Declare(ExactlyOnceEndpointBuilder endpoint)
      {
         endpoint.Registrar.Register(Singleton.For<TimeProvider>().Instance(_scenario._clock));
         endpoint.Registrar.TeventStore(store => store.Taggregate(dependencies => new Subscription(dependencies)));
      }

      protected override void RegisterExactlyOnceTeventHandlers(IExactlyOnceTeventHandlerRegistrar handle) =>
         handle.ForTevent<ISubscriptionTermTevent.IEnded>(_scenario.Receive);
   }

   public interface ISubscriptionTermTevent : IExactlyOnceTevent
   {
      EntityId Subscription { get; }

      public interface IEnded : ISubscriptionTermTevent;
   }

   public abstract class SubscriptionTermTevent(EntityId subscription) : ISubscriptionTermTevent
   {
      public TessageId Id { get; } = TessageId.New();
      public EntityId Subscription { get; } = subscription;

      public sealed class Ended(EntityId subscription) : SubscriptionTermTevent(subscription), ISubscriptionTermTevent.IEnded;
   }

   public interface ISubscriptionTevent : ITaggregateTeventWithIdentity
   {
      public interface IStarted : ISubscriptionTevent, ITaggregateCreatedTevent;
      public interface IExpired : ISubscriptionTevent;
   }

   public interface ISubscriptionTevent<out TTevent> : ITaggregateTevent<TTevent> where TTevent : ISubscriptionTevent;

   public class SubscriptionTevent : TaggregateTeventWithIdentity, ISubscriptionTevent
   {
      SubscriptionTevent() {}
      SubscriptionTevent(EntityId subscriptionId) : base(subscriptionId) {}

      public sealed class Started(EntityId subscriptionId) : SubscriptionTevent(subscriptionId), ISubscriptionTevent.IStarted;
      public sealed class Expired() : SubscriptionTevent, ISubscriptionTevent.IExpired;
   }

   public class SubscriptionTevent<TTevent>(TTevent tevent) : TaggregateTevent<TTevent>(tevent), ISubscriptionTevent<TTevent> where TTevent : ISubscriptionTevent;

   public sealed class Subscription : Taggregate<Subscription, ISubscriptionTevent, SubscriptionTevent, ISubscriptionTevent<ISubscriptionTevent>, SubscriptionTevent<SubscriptionTevent>>
   {
      static readonly TeventRouting<Subscription, ISubscriptionTevent> Appliers = DeclareAppliers(it => it
        .For<ISubscriptionTevent.IStarted>(static (subscription, started) => subscription.StartedAt = started.UtcTimeStamp)
        .For<ISubscriptionTevent.IExpired>(static (subscription, expired) => subscription.ExpiredAt = expired.UtcTimeStamp));

      protected override TeventRouting TeventAppliers => Appliers;

      internal Subscription(TaggregateDependencies dependencies) : base(dependencies) {}

      ///<summary>When the subscription started: the time stamp of the tevent that started it.</summary>
      public DateTimeOffset StartedAt { get; private set; }

      ///<summary>When the subscription expired, the time stamp of the tevent that expired it, or null while it hasn't.</summary>
      public DateTimeOffset? ExpiredAt { get; private set; }

      internal void Start(EntityId id) => Publish(new SubscriptionTevent.Started(id));

      internal void Expire() => Publish(new SubscriptionTevent.Expired());
   }
}
