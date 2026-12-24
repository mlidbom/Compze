using Compze.Teventive.TaggregateStores;
using Compze.Abstractions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tessaging.TessageTypes;
using Compze.Tests.Common.Matrix;
using Compze.Teventive;
using Compze.Teventive.Taggregates.BaseClasses;
using Compze.Teventive.Taggregates.Tevents;
using Compze.Teventive.TeventStore.Wiring;
using Compze.Tests.Common;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Threading;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading.Testing;
using Xunit;
using Compze.UnitOfWork;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles
#pragma warning disable CA1724 // Type names should not match namespaces

namespace Compze.Tests.Integration.WithAnExhaustedThreadPool;

///<summary>An exactly-once endpoint whose tevent store persists orders, each of whose tevents is an exactly-once tevent: a taggregate<br/>
/// publishes its tevents synchronously, and publishing an exactly-once tevent writes it to the outbox, inside the unit of work's<br/>
/// transaction. A synchronous unit of work that places an order runs while the thread pool is exhausted<br/>
/// (<see cref="ExhaustedThreadPool"/>): a call that finishes needs no pool thread.</summary>
[Collection(nameof(ThreadPoolExhaustingSpecifications))]
public class The_publishing_of_a_taggregates_exactly_once_tevents : UniversalTestBase
{
   readonly TestingEndpointHost _host = MatrixStoreEndpointHost.Create();
   readonly ExactlyOnceEndpoint _endpoint;

   public The_publishing_of_a_taggregates_exactly_once_tevents() => _endpoint = _host.RegisterEndpoint(new OrdersEndpointDeclaration());

   protected override async Task InitializeAsyncInternal() => await _host.StartAsync();

   protected override async Task DisposeAsyncInternal() => await _host.DisposeAsync();

   [PCT] public void a_synchronous_unit_of_work_places_an_order_publishing_its_exactly_once_tevent() =>
      ExhaustedThreadPool.RunWithTimeoutDump(() => _endpoint.ServiceLocator.Resolve<IScopeFactory>().ExecuteUnitOfWork(unitOfWork =>
      {
         var order = Order.Place(unitOfWork.TaggregateStoreUpdater(), EntityId.New());
         return order.Version;
      })).Must().Be(1);

   class OrdersEndpointDeclaration : ExactlyOnceEndpointDeclaration<OrdersEndpointDeclaration>, IEndpointIdentity
   {
      public static string Name => "Orders";
      public static EndpointId Id { get; } = new(Guid.Parse("0E4F6B2A-7C13-4D58-9A26-B83F1C5D7E90"));

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireIntegrationTestTypeMappings();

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
      //An order maintains no state, so no tevent has an applier.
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
