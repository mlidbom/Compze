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

///<summary>An exactly-once endpoint whose tevent store keeps orders, each of whose tevents is an exactly-once tevent, whose orders a<br/>
/// strictly local tommand places through the endpoint's <see cref="IIndependentLocalTypermediaNavigator"/>, and whose placed orders a<br/>
/// composed observer observes. Its stop closes it to every unit of work that would begin publishing or sending through it, and waits<br/>
/// for those that began before: nothing commits through it once the stop has begun, and what commits before is observed before the<br/>
/// stop completes, and written before the endpoint gives up its process lock.</summary>
public class Given_an_exactly_once_endpoint_whose_placed_orders_are_observed : UniversalTestBase
{
   readonly TestingEndpointHost _host = CurrentTestsEndpointHost.Create();
   readonly ExactlyOnceEndpoint _endpoint;
   readonly IThreadGate _observerGate = IThreadGate.NewOpen(WaitTimeout.Seconds(30), nameof(_observerGate));
   readonly IThreadGate _gateAfterPlacingAnOrder = IThreadGate.NewOpen(WaitTimeout.Seconds(30), nameof(_gateAfterPlacingAnOrder));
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
      _gateAfterPlacingAnOrder.Open();
      await _host.DisposeAsync();
   }

   static string TheEndpointNamed => $"Endpoint '{OrdersEndpointDeclaration.Name}' ({OrdersEndpointDeclaration.Id})";

   Task PlaceAnOrderThroughTheNavigatorAsync(EntityId orderId) => _navigator.ExecuteAsync(new PlaceAnOrder(orderId));

   bool TheOrderIsStored(EntityId orderId) =>
      _endpoint.ServiceLocator.Resolve<IScopeFactory>().ExecuteInIsolatedScope(scope => scope.Resolve<ITaggregateStoreReader>().TryGet<Order>(orderId, out _));

   public class after_it_stops : Given_an_exactly_once_endpoint_whose_placed_orders_are_observed
   {
      readonly EntityId _orderPlacedThroughTheNavigator = EntityId.New();
      readonly EntityId _orderPlacedInAUnitOfWorkOfItsOwn = EntityId.New();
      InvalidOperationException? _refusalOfTheNavigatorsTommand;
      InvalidOperationException? _refusalOfTheUnitOfWorkOfItsOwn;

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         await _endpoint.StopAsync();

         try { await PlaceAnOrderThroughTheNavigatorAsync(_orderPlacedThroughTheNavigator); }
         catch(InvalidOperationException refusal) { _refusalOfTheNavigatorsTommand = refusal; }

         try { _endpoint.ServiceLocator.Resolve<IScopeFactory>().ExecuteUnitOfWork(unitOfWork => Order.Place(unitOfWork.TaggregateStoreUpdater(), _orderPlacedInAUnitOfWorkOfItsOwn)); }
         catch(InvalidOperationException refusal) { _refusalOfTheUnitOfWorkOfItsOwn = refusal; }
      }

      [PCT] public void placing_an_order_through_its_local_navigator_is_refused_naming_the_endpoint() =>
         _refusalOfTheNavigatorsTommand.Must().NotBeNull().Actual.Message.Must().Contain(TheEndpointNamed);

      [PCT] public void placing_an_order_in_a_unit_of_work_of_its_own_is_refused_naming_the_endpoint() =>
         _refusalOfTheUnitOfWorkOfItsOwn.Must().NotBeNull().Actual.Message.Must().Contain(TheEndpointNamed);

      [PCT] public void neither_order_is_stored() =>
         new { ThroughTheNavigator = TheOrderIsStored(_orderPlacedThroughTheNavigator), InAUnitOfWorkOfItsOwn = TheOrderIsStored(_orderPlacedInAUnitOfWorkOfItsOwn) }
           .Must().Satisfy(it => !it.ThroughTheNavigator && !it.InAUnitOfWorkOfItsOwn);

      [PCT] public void the_observer_observes_neither_order() => _observerGate.Passed.Must().Be(0);
   }

   ///<summary>The stop begins after the unit of work has placed its order, while it is held before it commits, and so after the endpoint's<br/>
   /// router has stopped by the time it commits.</summary>
   public class when_it_stops_while_a_unit_of_work_that_has_placed_an_order_has_not_committed : Given_an_exactly_once_endpoint_whose_placed_orders_are_observed
   {
      readonly EntityId _orderPlaced = EntityId.New();
      bool _theStopCompletedWhileTheUnitOfWorkWasHeld;
      Exception? _failureOfTheUnitOfWork;
      int _observedWhenTheStopCompleted;

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         _gateAfterPlacingAnOrder.Close();
         var placing = Task.Run(() => PlaceAnOrderThroughTheNavigatorAsync(_orderPlaced));
         await _gateAfterPlacingAnOrder.AwaitQueueLengthEqualToAsync(1);

         var stopping = _endpoint.StopAsync();
         var observedWhenTheStopCompleted = stopping.ContinueWith(_ => _observerGate.Passed, CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
         //Time enough for a stop that didn't wait for the unit of work to complete.
         _theStopCompletedWhileTheUnitOfWorkWasHeld = await stopping.CompletesWithinAsync(TimeSpan.FromMilliseconds(500));
         _gateAfterPlacingAnOrder.Open();

         _failureOfTheUnitOfWork = await FailureOf(placing);
         await stopping;
         _observedWhenTheStopCompleted = await observedWhenTheStopCompleted;
      }

      static async Task<Exception?> FailureOf(Task task)
      {
         await Task.WhenAny(task);
         return task.Exception?.InnerException;
      }

      [PCT] public void the_stop_does_not_complete_while_the_unit_of_work_is_held() => _theStopCompletedWhileTheUnitOfWorkWasHeld.Must().BeFalse();

      [PCT] public void the_unit_of_work_commits_without_failing() => _failureOfTheUnitOfWork.Must().BeNull();

      [PCT] public void the_order_is_stored() => TheOrderIsStored(_orderPlaced).Must().BeTrue();

      [PCT] public void the_observer_has_observed_the_order_when_the_stop_completes() => _observedWhenTheStopCompleted.Must().Be(1);
   }

   ///<summary>The stop would wait for the unit of work it runs in, which can't end before the stop does.</summary>
   public class when_it_is_stopped_in_a_unit_of_work_that_has_placed_an_order : Given_an_exactly_once_endpoint_whose_placed_orders_are_observed
   {
      readonly EntityId _orderPlaced = EntityId.New();
      bool _theStopHadFailedWhenItReturned;
      string _theStopsFailure = "";

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         _endpoint.ServiceLocator.Resolve<IScopeFactory>().ExecuteUnitOfWork(unitOfWork =>
         {
            Order.Place(unitOfWork.TaggregateStoreUpdater(), _orderPlaced);
            var stopping = _endpoint.StopAsync();
            _theStopHadFailedWhenItReturned = stopping.IsFaulted;
            _theStopsFailure = stopping.Exception?.InnerException?.Message ?? "";
         });
      }

      [PCT] public void the_stop_has_failed_when_it_returns() => _theStopHadFailedWhenItReturned.Must().BeTrue();

      [PCT] public void its_failure_says_that_it_could_never_complete_as_it_would_wait_for_the_unit_of_work_it_runs_in() =>
         _theStopsFailure.Must().Contain($"was called in a unit of work that has published or sent through endpoint '{OrdersEndpointDeclaration.Name}' ({OrdersEndpointDeclaration.Id}), so it could never complete");

      [PCT] public void the_endpoint_goes_on_running() => _endpoint.IsRunning.Must().BeTrue();

      [PCT] public void the_order_the_unit_of_work_placed_is_stored() => TheOrderIsStored(_orderPlaced).Must().BeTrue();
   }

   ///<summary>The disposal's stop would wait for the unit of work it runs in, which can't end before the disposal does. The endpoint<br/>
   /// owns its container, and disposes none of it under work that still runs.</summary>
   public class when_it_is_disposed_in_a_unit_of_work_that_has_placed_an_order : Given_an_exactly_once_endpoint_whose_placed_orders_are_observed
   {
      readonly EntityId _orderPlaced = EntityId.New();
      bool _theDisposalHadFailedWhenItReturned;
      string _theDisposalsFailure = "";

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         _endpoint.ServiceLocator.Resolve<IScopeFactory>().ExecuteUnitOfWork(unitOfWork =>
         {
            Order.Place(unitOfWork.TaggregateStoreUpdater(), _orderPlaced);
            var disposing = _endpoint.DisposeAsync().AsTask();
            _theDisposalHadFailedWhenItReturned = disposing.IsFaulted;
            _theDisposalsFailure = disposing.Exception?.InnerException?.Message ?? "";
         });
      }

      [PCT] public void the_disposal_has_failed_when_it_returns() => _theDisposalHadFailedWhenItReturned.Must().BeTrue();

      [PCT] public void its_failure_says_that_it_could_never_complete_as_it_would_wait_for_the_unit_of_work_it_runs_in() =>
         _theDisposalsFailure.Must().Contain($"was called in a unit of work that has published or sent through endpoint '{OrdersEndpointDeclaration.Name}' ({OrdersEndpointDeclaration.Id}), so it could never complete");

      [PCT] public void the_endpoint_goes_on_running() => _endpoint.IsRunning.Must().BeTrue();

      [PCT] public void the_order_the_unit_of_work_placed_is_stored() => TheOrderIsStored(_orderPlaced).Must().BeTrue();
   }

   void Place(PlaceAnOrder tommand, IUnitOfWorkResolver unitOfWork)
   {
      Order.Place(unitOfWork.TaggregateStoreUpdater(), tommand.OrderId);
      _gateAfterPlacingAnOrder.AwaitPassThrough();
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
         handle.ForTommand<PlaceAnOrder>(_specification.Place);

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
