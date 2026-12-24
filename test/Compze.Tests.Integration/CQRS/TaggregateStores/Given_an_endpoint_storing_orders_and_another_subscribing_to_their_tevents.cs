using System.Transactions;
using Compze.Abstractions;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.TransactionsBX.Testing;
using Compze.Must;
using Compze.Tessaging;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging.Tests.Infrastructure.Matrix;
using Compze.Tessaging.Typermedia;
using Compze.Tessaging.Typermedia.Client;
using Compze.Tests.Common.Matrix;
using Compze.Teventive.TeventStore.Typermedia;
using Compze.Tests.Common;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Tests.Integration.CQRS.TaggregateStores.Orders;
using Compze.Threading;
using Compze.Threading.Testing;
using static Compze.Must.MustActions;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.CQRS.TaggregateStores;

///<summary>What a taggregate publishes reaches the subscribers of its tevents and of its wrapper, at the endpoint that stores it and at others.<br/>
/// The tevents' delivery itself is specified without a taggregate, in Tessaging's own specifications.</summary>
public abstract class Given_an_endpoint_storing_orders_and_another_subscribing_to_their_tevents : UniversalTestBase
{
   readonly TestingEndpointHost _host = MatrixStoreEndpointHost.Create();
   readonly ExactlyOnceEndpoint _orders;
   TypermediaClient _client = null!;

   protected IThreadGate PlacingHandler { get; } = NewGate("the handler of the tommand that places an order");
   protected IThreadGate OwnHandler { get; } = NewGate("the storing endpoint's handler of the order's tevents");
   protected IThreadGate OwnObserver { get; } = NewGate("the storing endpoint's observer of the order's tevents");
   protected IThreadGate SubscribersHandler { get; } = NewGate("the subscribing endpoint's handler of the order's tevents");
   protected IThreadGate SubscribersWrapperHandler { get; } = NewGate("the subscribing endpoint's handler of the order's wrapper");
   protected IThreadGate SubscribersObserver { get; } = NewGate("the subscribing endpoint's observer of the order's tevents");

   static IThreadGate NewGate(string name) => IThreadGate.NewOpen(WaitTimeout.Seconds(30), name);

   protected Given_an_endpoint_storing_orders_and_another_subscribing_to_their_tevents()
   {
      _orders = _host.RegisterEndpoint(new OrdersEndpointDeclaration(this));
      _host.RegisterEndpoint(new InvoicingEndpointDeclaration(this));
   }

   protected override async Task InitializeAsyncInternal()
   {
      await _host.StartAsync();
      await _host.AwaitEndpointsHaveDiscoveredEachOtherAsync();
      _client = await MatrixTypermediaClient.ConnectToAsync(_orders.Address!, registrar => registrar.RequireIntegrationTestTypeMappings());
   }

   protected override async Task DisposeAsyncInternal()
   {
      await _client.DisposeAsync();
      await _host.DisposeAsync();
   }

   protected Task PostPlaceOrderTommandAsync() => _client.Navigator.PostAsync(PlaceOrderTommand.Create());

   public class after_a_client_posts_a_tommand_that_places_an_order : Given_an_endpoint_storing_orders_and_another_subscribing_to_their_tevents
   {
      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         await PostPlaceOrderTommandAsync();
      }

      [PCT] public void the_storing_endpoints_own_handler_has_received_the_orders_tevent() => OwnHandler.Passed.Must().Be(1);

      [PCT] public async Task the_storing_endpoints_own_observer_observes_the_orders_tevent() => await OwnObserver.AwaitPassedThroughCountEqualToAsync(1);

      [PCT] public async Task the_subscribing_endpoints_handler_receives_the_orders_tevent_once()
      {
         await SubscribersHandler.AwaitPassedThroughCountEqualToAsync(1);
         (await SubscribersHandler.TryAwaitPassedThroughCountEqualToAsync(2, WaitTimeout.Seconds(1))).Must().BeFalse();
      }

      [PCT] public async Task the_subscribing_endpoints_handler_of_the_orders_wrapper_receives_the_tevent_wrapped_as_the_order_published_it() =>
         await SubscribersWrapperHandler.AwaitPassedThroughCountEqualToAsync(1);

      [PCT] public async Task the_subscribing_endpoints_observer_observes_the_orders_tevent() => await SubscribersObserver.AwaitPassedThroughCountEqualToAsync(1);
   }

   public class after_the_transaction_of_a_tommand_that_places_an_order_fails_to_commit : Given_an_endpoint_storing_orders_and_another_subscribing_to_their_tevents
   {
      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         PlacingHandler.SetPostPassThroughAction(_ => Transaction.Current!.FailOnPrepare(new Exception("The specification fails the commit.")));
         await InvokingAsync(PostPlaceOrderTommandAsync).Must().ThrowAsync<TessageOutcomeUnknownException>();
      }

      [PCT] public void the_storing_endpoints_own_handler_took_part_in_the_transaction() => OwnHandler.Passed.Must().Be(1);

      [PCT] public void the_storing_endpoints_own_observer_observes_nothing() => OwnObserver.Passed.Must().Be(0);

      [PCT] public async Task the_subscribing_endpoints_handler_receives_nothing() =>
         (await SubscribersHandler.TryAwaitPassedThroughCountEqualToAsync(1, WaitTimeout.Seconds(1))).Must().BeFalse();
   }

   class OrdersEndpointDeclaration(Given_an_endpoint_storing_orders_and_another_subscribing_to_their_tevents specification) : ExactlyOnceEndpointDeclaration<OrdersEndpointDeclaration>, IEndpointIdentity
   {
      readonly Given_an_endpoint_storing_orders_and_another_subscribing_to_their_tevents _specification = specification;

      public static string Name => "Orders";
      public static EndpointId Id { get; } = new(Guid.Parse("7665e63b-062e-4844-8ee1-0dfab5399d7a"));

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireIntegrationTestTypeMappings();

      protected override void RegisterTypermediaTommandHandlers(ITypermediaTommandHandlerRegistrar handle) => handle
         .ForTommand((PlaceOrderTommand tommand, ILocalTypermediaNavigatorSession navigator) =>
          {
             _specification.PlacingHandler.AwaitPassThrough();
             Order.Place(navigator, tommand.OrderId);
          });

      //A taggregate publishes its tevents synchronously, so the handler of its own endpoint is synchronous.
      protected override void RegisterExactlyOnceTeventHandlers(IExactlyOnceTeventHandlerRegistrar handle) => handle
         .ForTevent((IOrderTevent _) => _specification.OwnHandler.AwaitPassThrough());

      protected override void ObserveTevents(ITeventObservationRegistrar observe) => observe
         .ForTevent((IOrderTevent _) => _specification.OwnObserver.AwaitPassThrough());

      protected override void Declare(ExactlyOnceEndpointBuilder endpoint) =>
         endpoint.RegisterTeventStore().HandleTaggregate<Order, IOrderTevent>(dependencies => new Order(dependencies));
   }

   class InvoicingEndpointDeclaration(Given_an_endpoint_storing_orders_and_another_subscribing_to_their_tevents specification) : ExactlyOnceEndpointDeclaration<InvoicingEndpointDeclaration>, IEndpointIdentity
   {
      readonly Given_an_endpoint_storing_orders_and_another_subscribing_to_their_tevents _specification = specification;

      public static string Name => "Invoicing";
      public static EndpointId Id { get; } = new(Guid.Parse("a664c7d8-c085-4d79-9b23-575d901639ca"));

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireIntegrationTestTypeMappings();

      protected override void RegisterExactlyOnceTeventHandlers(IExactlyOnceTeventHandlerRegistrar handle) => handle
         .ForTevent((IOrderTevent _) => _specification.SubscribersHandler.AwaitPassThroughAsync())
         .ForTevent((IOrderTevent<IOrderTevent> _) => _specification.SubscribersWrapperHandler.AwaitPassThroughAsync());

      protected override void ObserveTevents(ITeventObservationRegistrar observe) => observe
         .ForTevent((IOrderTevent _) => _specification.SubscribersObserver.AwaitPassThrough());
   }
}

class PlaceOrderTommand : Remotable.AtMostOnce.AtMostOnceTypermediaTommand
{
   PlaceOrderTommand() {}
   public static PlaceOrderTommand Create() => new() { Id = TessageId.New(), OrderId = EntityId.New() };

   public EntityId OrderId { get; private set; } = null!;
}
