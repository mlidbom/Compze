using Compze.Abstractions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Must;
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
using Compze.UnitOfWork;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles
#pragma warning disable CA1724 // Type names should not match namespaces

namespace Compze.Tests.Integration.Tessaging.EndpointLifecycle;

///<summary>An exactly-once endpoint whose tevent store persists orders, each of whose tevents is an exactly-once tevent, whose orders a<br/>
/// strictly local tommand places through the endpoint's <see cref="IIndependentLocalTypermediaNavigator"/>, and whose placed orders a<br/>
/// composed observer observes. Its stop closes it to every unit of work that would begin publishing or sending through it, and waits<br/>
/// for those that began before: nothing commits through it once the stop has begun, and what commits before is observed before the<br/>
/// stop completes, and written before the endpoint gives up its process lock.</summary>
public class Given_an_exactly_once_endpoint_whose_placed_orders_are_observed : UniversalTestBase
{
   readonly TestingEndpointHost _host = MatrixEndpointHost.Create();
   readonly ExactlyOnceEndpoint _endpoint;
   readonly IThreadGate _observerGate = IThreadGate.NewOpen(WaitTimeout.Seconds(30), nameof(_observerGate));
   readonly IThreadGate _orderPlacementGate = IThreadGate.NewOpen(WaitTimeout.Seconds(30), nameof(_orderPlacementGate));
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
      _orderPlacementGate.Open();
      await _host.DisposeAsync();
   }

   static string EndpointDescription => $"Endpoint '{OrdersEndpointDeclaration.Name}' ({OrdersEndpointDeclaration.Id})";

   Task PlaceOrderThroughNavigatorAsync(EntityId orderId) => _navigator.ExecuteAsync(new PlaceOrderTommand(orderId));

   bool IsOrderStored(EntityId orderId) =>
      _endpoint.ServiceLocator.Resolve<IScopeFactory>().ExecuteInIsolatedScope(scope => scope.Resolve<ITaggregateStoreReader>().TryGet<Order>(orderId, out _));

   public class after_it_stops : Given_an_exactly_once_endpoint_whose_placed_orders_are_observed
   {
      readonly EntityId _navigatorOrderId = EntityId.New();
      readonly EntityId _independentOrderId = EntityId.New();
      InvalidOperationException? _navigatorRejection;
      InvalidOperationException? _unitOfWorkRejection;

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         await _endpoint.StopAsync();

         try { await PlaceOrderThroughNavigatorAsync(_navigatorOrderId); }
         catch(InvalidOperationException rejection) { _navigatorRejection = rejection; }

         try { _endpoint.ServiceLocator.Resolve<IScopeFactory>().ExecuteUnitOfWork(unitOfWork => Order.Place(unitOfWork.TaggregateStoreUpdater(), _independentOrderId)); }
         catch(InvalidOperationException rejection) { _unitOfWorkRejection = rejection; }
      }

      [PCT] public void placing_an_order_through_its_local_navigator_is_rejected_naming_the_endpoint() =>
         _navigatorRejection.Must().NotBeNull().Actual.Message.Must().Contain(EndpointDescription);

      [PCT] public void placing_an_order_in_a_unit_of_work_of_its_own_is_rejected_naming_the_endpoint() =>
         _unitOfWorkRejection.Must().NotBeNull().Actual.Message.Must().Contain(EndpointDescription);

      [PCT] public void neither_order_is_stored() =>
         new { NavigatorOrderStored = IsOrderStored(_navigatorOrderId), IndependentOrderStored = IsOrderStored(_independentOrderId) }
           .Must().Satisfy(it => !it.NavigatorOrderStored && !it.IndependentOrderStored);

      [PCT] public void the_observer_observes_neither_order() => _observerGate.Passed.Must().Be(0);
   }

   ///<summary>The stop begins after the unit of work has placed its order, while it is held before it commits, and so after the endpoint's<br/>
   /// router has stopped by the time it commits.</summary>
   public class when_it_stops_while_a_unit_of_work_that_has_placed_an_order_has_not_committed : Given_an_exactly_once_endpoint_whose_placed_orders_are_observed
   {
      readonly EntityId _orderPlaced = EntityId.New();
      bool _stopCompletedDuringUnitOfWork;
      Exception? _unitOfWorkFailure;
      int _observationCountAtStop;

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         _orderPlacementGate.Close();
         var placing = Task.Run(() => PlaceOrderThroughNavigatorAsync(_orderPlaced));
         await _orderPlacementGate.AwaitQueueLengthEqualToAsync(1);

         var stopping = _endpoint.StopAsync();
         var observationCountAtStop = stopping.ContinueWith(_ => _observerGate.Passed, CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
         //Time enough for a stop that didn't wait for the unit of work to complete.
         _stopCompletedDuringUnitOfWork = await stopping.CompletesWithinAsync(TimeSpan.FromMilliseconds(500));
         _orderPlacementGate.Open();

         _unitOfWorkFailure = await GetFailureAsync(placing);
         await stopping;
         _observationCountAtStop = await observationCountAtStop;
      }

      static async Task<Exception?> GetFailureAsync(Task task)
      {
         await Task.WhenAny(task);
         return task.Exception?.InnerException;
      }

      [PCT] public void the_stop_does_not_complete_while_the_unit_of_work_is_held() => _stopCompletedDuringUnitOfWork.Must().BeFalse();

      [PCT] public void the_unit_of_work_commits_without_failing() => _unitOfWorkFailure.Must().BeNull();

      [PCT] public void the_order_is_stored() => IsOrderStored(_orderPlaced).Must().BeTrue();

      [PCT] public void the_observer_has_observed_the_order_when_the_stop_completes() => _observationCountAtStop.Must().Be(1);
   }

   ///<summary>The stop would wait for the unit of work it runs in, which can't end before the stop does.</summary>
   public class when_it_is_stopped_in_a_unit_of_work_that_has_placed_an_order : Given_an_exactly_once_endpoint_whose_placed_orders_are_observed
   {
      readonly EntityId _orderPlaced = EntityId.New();
      bool _stopFaultedSynchronously;
      string _stopFailureMessage = "";

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         _endpoint.ServiceLocator.Resolve<IScopeFactory>().ExecuteUnitOfWork(unitOfWork =>
         {
            Order.Place(unitOfWork.TaggregateStoreUpdater(), _orderPlaced);
            var stopping = _endpoint.StopAsync();
            _stopFaultedSynchronously = stopping.IsFaulted;
            _stopFailureMessage = stopping.Exception?.InnerException?.Message ?? "";
         });
      }

      [PCT] public void the_stop_has_failed_when_it_returns() => _stopFaultedSynchronously.Must().BeTrue();

      [PCT] public void its_failure_says_that_it_could_never_complete_as_it_would_wait_for_the_unit_of_work_it_runs_in() =>
         _stopFailureMessage.Must().Contain($"was called in a unit of work that has published or sent through endpoint '{OrdersEndpointDeclaration.Name}' ({OrdersEndpointDeclaration.Id}), so it could never complete");

      [PCT] public void the_endpoint_goes_on_running() => _endpoint.IsRunning.Must().BeTrue();

      [PCT] public void the_order_the_unit_of_work_placed_is_stored() => IsOrderStored(_orderPlaced).Must().BeTrue();
   }

   ///<summary>The disposal's stop would wait for the unit of work it runs in, which can't end before the disposal does. The endpoint<br/>
   /// owns its container, and disposes none of it under work that still runs.</summary>
   public class when_it_is_disposed_in_a_unit_of_work_that_has_placed_an_order : Given_an_exactly_once_endpoint_whose_placed_orders_are_observed
   {
      readonly EntityId _orderPlaced = EntityId.New();
      bool _disposalFaultedSynchronously;
      string _disposalFailureMessage = "";

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         _endpoint.ServiceLocator.Resolve<IScopeFactory>().ExecuteUnitOfWork(unitOfWork =>
         {
            Order.Place(unitOfWork.TaggregateStoreUpdater(), _orderPlaced);
            var disposing = _endpoint.DisposeAsync().AsTask();
            _disposalFaultedSynchronously = disposing.IsFaulted;
            _disposalFailureMessage = disposing.Exception?.InnerException?.Message ?? "";
         });
      }

      [PCT] public void the_disposal_has_failed_when_it_returns() => _disposalFaultedSynchronously.Must().BeTrue();

      [PCT] public void its_failure_says_that_it_could_never_complete_as_it_would_wait_for_the_unit_of_work_it_runs_in() =>
         _disposalFailureMessage.Must().Contain($"was called in a unit of work that has published or sent through endpoint '{OrdersEndpointDeclaration.Name}' ({OrdersEndpointDeclaration.Id}), so it could never complete");

      [PCT] public void the_endpoint_goes_on_running() => _endpoint.IsRunning.Must().BeTrue();

      [PCT] public void the_order_the_unit_of_work_placed_is_stored() => IsOrderStored(_orderPlaced).Must().BeTrue();
   }

   void Place(PlaceOrderTommand tommand, IUnitOfWorkResolver unitOfWork)
   {
      Order.Place(unitOfWork.TaggregateStoreUpdater(), tommand.OrderId);
      _orderPlacementGate.AwaitPassThrough();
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
         handle.ForTommand<PlaceOrderTommand>(_specification.Place);

      protected override void ObserveTevents(ITeventObservationRegistrar observe) =>
         observe.ForTevent<IOrderTevent.IPlaced>((placed, _) => _specification.Observe(placed));

      protected override void Declare(ExactlyOnceEndpointBuilder endpoint) => endpoint.Registrar.TeventStore(store => store.Taggregate(dependencies => new Order(dependencies)));
   }

   sealed class PlaceOrderTommand(EntityId orderId) : StrictlyLocal.Tommands.StrictlyLocalTommand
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
      //An order maintains no state, so no tevent has an applier.
      static readonly TeventRouting<Order, IOrderTevent> Appliers = DeclareAppliers(it => it.IgnoreUnhandled<IOrderTevent>());

      protected override TeventRouting TeventAppliers => Appliers;

      internal Order(TaggregateDependencies dependencies) : base(dependencies) {}

      internal static void Place(ITaggregateStoreUpdater taggregates, EntityId id) => taggregates.Create<Order>().Publish(new OrderTevent.Placed(id));
   }
}
