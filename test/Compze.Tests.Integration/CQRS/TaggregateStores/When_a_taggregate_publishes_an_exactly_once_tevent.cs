using Compze.Teventive.TaggregateStores;
using Compze.Abstractions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.TessageTypes;
using Compze.Teventive;
using Compze.Teventive.Taggregates.BaseClasses;
using Compze.Teventive.Taggregates.Tevents;
using Compze.Teventive.TeventStore.Wiring;
using Compze.Tests.Common;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using static Compze.Must.MustActions;
using Compze.UnitOfWork;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles
#pragma warning disable CA1724 // Type names should not match namespaces

namespace Compze.Tests.Integration.CQRS.TaggregateStores;

///<summary>An exactly-once endpoint whose tevent store keeps orders, each of whose tevents is an exactly-once tevent, with a participation<br/>
/// handler of them. A taggregate publishes its tevents synchronously, as it raises them, so the publish runs only participation handlers<br/>
/// registered in their synchronous form, and writes the tevent's outbox rows with synchronous commands.</summary>
public abstract class When_a_taggregate_publishes_an_exactly_once_tevent : UniversalTestBase
{
   readonly TestingEndpointHost _host = CurrentTestsEndpointHost.Create();
   readonly ExactlyOnceEndpoint _endpoint;
   protected int HandlerRuns { get; private set; }

   protected When_a_taggregate_publishes_an_exactly_once_tevent() => _endpoint = _host.RegisterEndpoint(new OrdersEndpointDeclaration(this));

   protected override async Task InitializeAsyncInternal() => await _host.StartAsync();

   protected override async Task DisposeAsyncInternal() => await _host.DisposeAsync();

   ///<summary>Registers the participation handler of the orders' tevents.</summary>
   protected abstract void RegisterTheParticipationHandler(IExactlyOnceTeventHandlerRegistrar handle);

   protected void PlaceAnOrder() =>
      _endpoint.ServiceLocator.Resolve<IScopeFactory>().ExecuteUnitOfWork(unitOfWork => Order.Place(unitOfWork.TaggregateStoreUpdater(), EntityId.New()));

   public class with_a_participation_handler_registered_in_its_synchronous_form : When_a_taggregate_publishes_an_exactly_once_tevent
   {
      protected override void RegisterTheParticipationHandler(IExactlyOnceTeventHandlerRegistrar handle) =>
         handle.ForTevent((IOrderTevent.IPlaced _) => HandlerRuns++);

      [PCT] public void scheduling_the_orders_tevent_is_refused_before_any_handler_runs()
      {
#pragma warning disable CompzeTeventive0007 // The specification publishes the order's tevent from outside the order on purpose: that is what it specifies the publisher refuses.
         Invoking(() => _endpoint.ServiceLocator.Resolve<IScopeFactory>().ExecuteUnitOfWork(scope =>
            scope.Resolve<IUnitOfWorkTeventPublisher>().PublishAt(new OrderTevent.Placed(EntityId.New()), DateTime.UtcNow)))
#pragma warning restore CompzeTeventive0007
            .Must().Throw<ArgumentException>().Which.Message.Must().Contain("taggregate tevent");
         HandlerRuns.Must().Be(0);
      }

      public class after_a_unit_of_work_places_an_order : with_a_participation_handler_registered_in_its_synchronous_form
      {
         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            PlaceAnOrder();
         }

         [PCT] public void the_handler_has_run_once() => HandlerRuns.Must().Be(1);
      }
   }

   public class with_a_synchronous_participation_handler_getting_the_order_for_update : When_a_taggregate_publishes_an_exactly_once_tevent
   {
      protected override void RegisterTheParticipationHandler(IExactlyOnceTeventHandlerRegistrar handle) =>
         handle.ForTevent((IOrderTevent.IPlaced placed, IUnitOfWorkResolver unitOfWork) =>
         {
            var updater = unitOfWork.TaggregateStoreUpdater();
            var id = placed.TaggregateId;
            Invoking(() => { _ = updater.GetForUpdateAsync<Order>(id); }).Must().Throw<InvalidOperationException>()
               .Which.Message.Must().Contain("GetForUpdate or TryGetForUpdate");
            Invoking(() => { _ = updater.TryGetForUpdateAsync<Order>(id); }).Must().Throw<InvalidOperationException>()
               .Which.Message.Must().Contain("GetForUpdate or TryGetForUpdate");
            updater.GetForUpdate<Order>(id).Id.Must().Be(id);
            HandlerRuns++;
         });

      [PCT] public void both_asynchronous_gets_are_refused_at_the_call_and_the_synchronous_get_returns_the_order()
      {
         PlaceAnOrder();
         HandlerRuns.Must().Be(1);
      }
   }

   public class with_a_participation_handler_registered_in_its_asynchronous_form : When_a_taggregate_publishes_an_exactly_once_tevent
   {
      protected override void RegisterTheParticipationHandler(IExactlyOnceTeventHandlerRegistrar handle) =>
         handle.ForTevent(async (IOrderTevent.IPlaced _) =>
         {
            HandlerRuns++;
            await Task.Yield();
         });

      [PCT] public void placing_an_order_fails_naming_the_handlers_subscription_and_saying_a_taggregates_handlers_are_registered_in_their_synchronous_form() =>
         Invoking(PlaceAnOrder).Must().Throw<InvalidOperationException>().Which.Message
                               .Must().Satisfy(it => it.Contains(nameof(IOrderTevent.IPlaced), StringComparison.Ordinal)
                                                  && it.Contains("A taggregate publishes its tevents synchronously", StringComparison.Ordinal));

      public class after_placing_an_order_fails : with_a_participation_handler_registered_in_its_asynchronous_form
      {
         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            Invoking(PlaceAnOrder).Must().Throw<InvalidOperationException>();
         }

         [PCT] public void the_handler_has_not_run() => HandlerRuns.Must().Be(0);
      }
   }

   class OrdersEndpointDeclaration : ExactlyOnceEndpointDeclaration<OrdersEndpointDeclaration>, IEndpointIdentity
   {
      readonly When_a_taggregate_publishes_an_exactly_once_tevent _specification;
      internal OrdersEndpointDeclaration(When_a_taggregate_publishes_an_exactly_once_tevent specification) => _specification = specification;

      public static string Name => "OrdersPublishing";
      public static EndpointId Id { get; } = new(Guid.Parse("6B1E2C94-3F07-4A5D-B8C2-91D4E7A03F56"));

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireIntegrationTestTypeMappings();

      protected override void RegisterExactlyOnceTeventHandlers(IExactlyOnceTeventHandlerRegistrar handle) => _specification.RegisterTheParticipationHandler(handle);

      protected override void Declare(ExactlyOnceEndpointBuilder endpoint) => endpoint.Registrar.TeventStore(store => store.Taggregate(dependencies => new Order(dependencies)));
   }

   public interface IOrderTevent : ITaggregateTeventWithIdentity, IExactlyOnceTevent
   {
      public interface IPlaced : IOrderTevent, ITaggregateCreatedTevent;
   }

   public interface IOrderTevent<out TTevent> : ITaggregateTevent<TTevent> where TTevent : IOrderTevent;

   public class OrderTevent : TaggregateTeventWithIdentity, IOrderTevent
   {
      OrderTevent(EntityId orderId) : base(orderId) {}

      public class Placed(EntityId orderId) : OrderTevent(orderId), IOrderTevent.IPlaced;
   }

   public class OrderTevent<TTevent>(TTevent tevent) : TaggregateTevent<TTevent>(tevent), IOrderTevent<TTevent> where TTevent : IOrderTevent;

   public sealed class Order : Taggregate<Order, IOrderTevent, OrderTevent, IOrderTevent<IOrderTevent>, OrderTevent<OrderTevent>>
   {
      //An order keeps no state, so no tevent has an applier.
      static readonly TeventRouting<Order, IOrderTevent> Appliers = DeclareAppliers(it => it.IgnoreUnhandled<IOrderTevent>());

      protected override TeventRouting TeventAppliers => Appliers;

      internal Order(TaggregateDependencies dependencies) : base(dependencies) {}

      internal static Order Place(ITaggregateStoreUpdater taggregates, EntityId id)
      {
         var order = taggregates.Create<Order>();
         order.Publish(new OrderTevent.Placed(id));
         return order;
      }
   }
}
