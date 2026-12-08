using Compze.Abstractions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Must;
using Compze.Tessaging;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging.Typermedia;
using Compze.Teventive;
using Compze.Teventive.Taggregates.BaseClasses;
using Compze.Teventive.Taggregates.Tevents;
using Compze.Teventive.TaggregateStores;
using Compze.Teventive.TeventStore.Wiring;
using Compze.Tests.Common;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading;
using Compze.Threading.Testing;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles
#pragma warning disable CA1724 // Type names should not match namespaces

namespace Compze.Tests.Integration.Tessaging.EndpointLifecycle;

///<summary>REPRODUCTION, to be rewritten once the fix is decided: an exactly-once endpoint whose tevent store keeps orders, whose<br/>
/// placing a strictly local tommand does, through the endpoint's <see cref="IIndependentLocalTypermediaNavigator"/>, and whose<br/>
/// orders' tevents a composed observer observes.</summary>
public class Given_an_exactly_once_endpoint_whose_placed_orders_are_observed : UniversalTestBase
{
   readonly TestingEndpointHost _host = CurrentTestsEndpointHost.Create();
   readonly ExactlyOnceEndpoint _endpoint;
   readonly IThreadGate _observerGate = IThreadGate.NewOpen(WaitTimeout.Seconds(30), nameof(_observerGate));
   IIndependentLocalTypermediaNavigator _navigator = null!;

   public Given_an_exactly_once_endpoint_whose_placed_orders_are_observed() => _endpoint = _host.RegisterEndpoint(new OrdersEndpointDeclaration(this));

   protected override async Task InitializeAsyncInternal()
   {
      await _host.StartAsync();
      _navigator = _endpoint.ServiceLocator.Resolve<IIndependentLocalTypermediaNavigator>();
   }

   protected override async Task DisposeAsyncInternal()
   {
      _observerGate.Open();
      await _host.DisposeAsync();
   }

   Task PlaceAnOrderAsync() => _navigator.ExecuteAsync(new PlaceAnOrder(EntityId.New()));

   public class after_it_stops : Given_an_exactly_once_endpoint_whose_placed_orders_are_observed
   {
      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         await _endpoint.StopAsync();
      }

      public class and_an_order_is_placed_through_its_local_navigator : after_it_stops
      {
         Exception? _failure;

         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            try { await PlaceAnOrderAsync(); }
            catch(Exception failure) { _failure = failure; }
            await Task.Delay(TimeSpan.FromMilliseconds(500));
         }

         [PCT] public void placing_it_fails() => _failure.Must().NotBeNull();

         [PCT] public void the_observer_observes_nothing() => _observerGate.Passed.Must().Be(0);
      }

      public class and_the_host_is_disposed_while_the_observer_observes_one_order_placed_since_and_another_waits : after_it_stops
      {
         Exception? _whatTheDisposalThrew;

         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            _observerGate.Close();
            await PlaceAnOrderIgnoringTheFailureAfterItsCommitAsync();
            await _observerGate.AwaitQueueLengthEqualToAsync(1);
            await PlaceAnOrderIgnoringTheFailureAfterItsCommitAsync();

            var disposal = _host.DisposeWithoutWaitingForEndpointsToBeAtRestAsync();
            while(!TheEndpointsContainerIsDisposed()) await Task.Delay(TimeSpan.FromMilliseconds(5));
            _observerGate.Open();
            try { await disposal; }
            catch(Exception failure) { _whatTheDisposalThrew = failure; }
         }

         async Task PlaceAnOrderIgnoringTheFailureAfterItsCommitAsync()
         {
            try { await PlaceAnOrderAsync(); }
            catch(Compze.Contracts.Exceptions.StateAssertionFailedException failure) when(failure.Message.Contains("router is stopped", StringComparison.Ordinal)) {}
         }

         bool TheEndpointsContainerIsDisposed()
         {
            try
            {
               _endpoint.ServiceLocator.Resolve<IIndependentLocalTypermediaNavigator>();
               return false;
            }
            catch(ObjectDisposedException) { return true; }
         }

         [PCT] public void the_disposal_throws_nothing() => _whatTheDisposalThrew.Must().BeNull();
      }
   }

   void Observe(IOrderTevent.IPlaced _) => _observerGate.AwaitPassThrough();

   class OrdersEndpointDeclaration : ExactlyOnceEndpointDeclaration<OrdersEndpointDeclaration>, IEndpointIdentity
   {
      readonly Given_an_exactly_once_endpoint_whose_placed_orders_are_observed _specification;
      internal OrdersEndpointDeclaration(Given_an_exactly_once_endpoint_whose_placed_orders_are_observed specification) => _specification = specification;

      public static string Name => "ObservedOrders";
      public static EndpointId Id { get; } = new(Guid.Parse("E4B7A2C1-58D3-4F6E-9A01-3C7D2B8E5F94"));

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireIntegrationTestTypeMappings();

      protected override void RegisterTypermediaTommandHandlers(ITypermediaTommandHandlerRegistrar handle) =>
         handle.ForTommand((PlaceAnOrder tommand, IUnitOfWorkResolver unitOfWork) => Order.Place(unitOfWork.TaggregateStoreUpdater(), tommand.OrderId));

      protected override void ObserveTevents(ITeventObservationRegistrar observe) =>
         observe.ForTevent<IOrderTevent.IPlaced>((placed, _) => _specification.Observe(placed));

      protected override void Declare(ExactlyOnceEndpointBuilder endpoint) => endpoint.Registrar.TeventStore(store => store.Taggregate(dependencies => new Order(dependencies)));
   }

   sealed class PlaceAnOrder(EntityId orderId) : StrictlyLocal.Tommands.StrictlyLocalTommand
   {
      internal EntityId OrderId { get; } = orderId;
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

      internal static void Place(ITaggregateStoreUpdater taggregates, EntityId id) => taggregates.Create<Order>().Publish(new OrderTevent.Placed(id));
   }
}
