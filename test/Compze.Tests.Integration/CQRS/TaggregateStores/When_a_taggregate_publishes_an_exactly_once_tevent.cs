using Compze.Teventive.TaggregateStores;
using Compze.Abstractions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tessaging.TessageBus;
using Compze.Teventive.TeventStore.Wiring;
using Compze.Tests.Common;
using Compze.Tests.Integration.CQRS.TaggregateStores.Orders;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using static Compze.Must.MustActions;
using Compze.UnitOfWork;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles
#pragma warning disable CA1724 // Type names should not match namespaces

namespace Compze.Tests.Integration.CQRS.TaggregateStores;

///<summary>An exactly-once endpoint whose tevent store persists orders, each of whose tevents is an exactly-once tevent, with a participation<br/>
/// handler of them. A taggregate publishes its tevents synchronously, as it raises them, so the publish runs only participation handlers<br/>
/// registered in their synchronous form, and writes the tevent's outbox rows with synchronous commands.</summary>
public abstract class When_a_taggregate_publishes_an_exactly_once_tevent : UniversalTestBase
{
   readonly TestingEndpointHost _host = MatrixEndpointHost.Create();
   readonly ExactlyOnceEndpoint _endpoint;
   protected int HandlerRuns { get; private set; }

   protected When_a_taggregate_publishes_an_exactly_once_tevent() => _endpoint = _host.RegisterEndpoint(new OrdersEndpointDeclaration(this));

   protected override async Task InitializeAsyncInternal() => await _host.StartAsync();

   protected override async Task DisposeAsyncInternal() => await _host.DisposeAsync();

   ///<summary>Registers the participation handler of the orders' tevents.</summary>
   protected abstract void RegisterParticipationHandler(IExactlyOnceTeventHandlerRegistrar handle);

   protected void PlaceOrder() => PlaceOrder(EntityId.New());

   protected void PlaceOrder(EntityId orderId) =>
      _endpoint.ServiceLocator.Resolve<IScopeFactory>().ExecuteUnitOfWork(unitOfWork => Order.Place(unitOfWork.TaggregateStoreUpdater(), orderId));

   public class with_a_participation_handler_registered_in_its_synchronous_form : When_a_taggregate_publishes_an_exactly_once_tevent
   {
      protected override void RegisterParticipationHandler(IExactlyOnceTeventHandlerRegistrar handle) =>
         handle.ForTevent((IOrderTevent.IPlaced _) => HandlerRuns++);

      public class after_a_unit_of_work_places_an_order : with_a_participation_handler_registered_in_its_synchronous_form
      {
         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            PlaceOrder();
         }

         [PCT] public void the_handler_has_run_once() => HandlerRuns.Must().Be(1);
      }

      public class after_the_endpoint_stops_and_a_unit_of_work_attempts_to_place_an_order : with_a_participation_handler_registered_in_its_synchronous_form
      {
         readonly EntityId _orderId = EntityId.New();
         InvalidOperationException _rejection = null!;

         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            await _endpoint.StopAsync();
            _rejection = Invoking(() => PlaceOrder(_orderId)).Must().Throw<InvalidOperationException>().Which;
         }

         [PCT] public void the_attempt_is_rejected_naming_the_endpoint() => _rejection.Message.Must().Contain($"Endpoint '{OrdersEndpointDeclaration.Name}' ({OrdersEndpointDeclaration.Id})");

         [PCT] public void the_order_is_not_stored() =>
            _endpoint.ServiceLocator.Resolve<IScopeFactory>().ExecuteInIsolatedScope(scope => scope.Resolve<ITaggregateStoreReader>().TryGet<Order>(_orderId, out _)).Must().BeFalse();
      }
   }

   public class with_a_synchronous_participation_handler_getting_the_order_for_update : When_a_taggregate_publishes_an_exactly_once_tevent
   {
      protected override void RegisterParticipationHandler(IExactlyOnceTeventHandlerRegistrar handle) =>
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

      [PCT] public void both_asynchronous_gets_are_rejected_at_the_call_and_the_synchronous_get_returns_the_order()
      {
         PlaceOrder();
         HandlerRuns.Must().Be(1);
      }
   }

   public class with_a_participation_handler_registered_in_its_asynchronous_form : When_a_taggregate_publishes_an_exactly_once_tevent
   {
      protected override void RegisterParticipationHandler(IExactlyOnceTeventHandlerRegistrar handle) =>
         handle.ForTevent(async (IOrderTevent.IPlaced _) =>
         {
            HandlerRuns++;
            await Task.Yield();
         });

      [PCT] public void placing_an_order_fails_naming_the_handlers_subscription_and_saying_a_taggregates_handlers_are_registered_in_their_synchronous_form() =>
         Invoking(PlaceOrder).Must().Throw<InvalidOperationException>().Which.Message
                               .Must().Satisfy(it => it.Contains(nameof(IOrderTevent.IPlaced), StringComparison.Ordinal)
                                                  && it.Contains("A taggregate publishes its tevents synchronously", StringComparison.Ordinal));

      public class after_placing_an_order_fails : with_a_participation_handler_registered_in_its_asynchronous_form
      {
         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            Invoking(PlaceOrder).Must().Throw<InvalidOperationException>();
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

      protected override void RegisterExactlyOnceTeventHandlers(IExactlyOnceTeventHandlerRegistrar handle) => _specification.RegisterParticipationHandler(handle);

      protected override void Declare(ExactlyOnceEndpointBuilder endpoint) => endpoint.Registrar.TeventStore(store => store.Taggregate(dependencies => new Order(dependencies)));
   }
}
