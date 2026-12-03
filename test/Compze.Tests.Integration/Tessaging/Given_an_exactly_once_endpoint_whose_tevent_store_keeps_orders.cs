using Compze.Abstractions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Must;
using Compze.Tessaging;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tessaging.TessageTypes;
using Compze.Teventive;
using Compze.Teventive.Taggregates.BaseClasses;
using Compze.Teventive.Taggregates.Tevents;
using Compze.Teventive.TeventStore.Wiring;
using Compze.Tests.Common;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.Threading;
using Compze.Tests.Infrastructure.XUnit;
using Compze.xUnitMatrix;
using Xunit;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles
#pragma warning disable CA1724 // Type names should not match namespaces

namespace Compze.Tests.Integration.Tessaging;

///<summary>An exactly-once endpoint whose tevent store keeps orders, each of whose tevents is an exactly-once tevent: a taggregate<br/>
/// publishes its tevents synchronously, and publishing an exactly-once tevent writes it to the outbox, inside the unit of work's<br/>
/// transaction. A synchronous unit of work that places an order runs while every thread-pool thread is held<br/>
/// (<see cref="EveryThreadPoolThreadHeld"/>): a call that finishes needs no pool thread.</summary>
public class Given_an_exactly_once_endpoint_whose_tevent_store_keeps_orders : UniversalTestBase
{
   readonly TestingEndpointHost _host = CurrentTestsEndpointHost.Create();
   readonly ExactlyOnceEndpoint _endpoint;

   protected Given_an_exactly_once_endpoint_whose_tevent_store_keeps_orders() => _endpoint = _host.RegisterEndpoint(new OrdersEndpointDeclaration());

   protected override async Task InitializeAsyncInternal() => await _host.StartAsync();

   protected override async Task DisposeAsyncInternal() => await _host.DisposeAsync();

   [Collection(nameof(SpecificationsHoldingEveryThreadPoolThread))]
   public class while_every_thread_pool_thread_is_held : Given_an_exactly_once_endpoint_whose_tevent_store_keeps_orders
   {
      [Skip<SqlLayer>([SqlLayer.MsSql, SqlLayer.MySql, SqlLayer.PgSql], "Stalls: TaggregateUnitOfWork.Dispatch waits for the asynchronous publish of the exactly-once tevent, which writes the outbox asynchronously. Topic 1072e44eed7d471b9258b1dda96f180d.")]
      [PCT] public void a_synchronous_unit_of_work_places_an_order_publishing_its_exactly_once_tevent() =>
         EveryThreadPoolThreadHeld.Run(() => _endpoint.ServiceLocator.Resolve<IScopeFactory>().ExecuteUnitOfWork(unitOfWork =>
         {
            var order = Order.Place(EntityId.New());
            unitOfWork.TaggregateStoreUpdater().Add(order);
            return order.Version;
         })).Must().Be(1);
   }

   class OrdersEndpointDeclaration : ExactlyOnceEndpointDeclaration<OrdersEndpointDeclaration>, IEndpointIdentity
   {
      public static string Name => "Orders";
      public static EndpointId Id { get; } = new(Guid.Parse("0E4F6B2A-7C13-4D58-9A26-B83F1C5D7E90"));

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireIntegrationTestTypeMappings();

      protected override void Declare(ExactlyOnceEndpointBuilder endpoint) => endpoint.Registrar.TeventStore(store => store.Taggregate<Order>());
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

      Order() {}

      internal static Order Place(EntityId id)
      {
         var order = new Order();
         order.Publish(new OrderTevent.Placed(id));
         return order;
      }
   }
}
