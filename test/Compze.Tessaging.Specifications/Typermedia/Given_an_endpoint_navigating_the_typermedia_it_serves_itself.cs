using Compze.Tests.Infrastructure.Matrix;
using Compze.Tessaging.Endpoints;
using Compze.DependencyInjection.Abstractions;
using Compze.Threading.Tasks;
using Compze.Must;
using Compze.DependencyInjection;
using Compze.Tessaging.Endpoints.BestEffort;
using Compze.Tessaging.Typermedia;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.XUnit;
using static Compze.Must.MustActions;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.Typermedia;

///<summary>An endpoint's remotable navigator finds the typermedia the endpoint serves itself, and executes it there as another<br/>
/// endpoint would execute it, only without the wire: so a remotable API behaves the same wherever it is served.</summary>
public class Given_an_endpoint_navigating_the_typermedia_it_serves_itself : UniversalTestBase
{
   const string HandlerErrorMessage = "B7E4A2D9 the throwing handler threw";

   readonly TestingEndpointHost _host;
   readonly BestEffortEndpoint _navigatingEndpoint;
   readonly TueryResult _originalTueryResult = new() { Message = "from the navigating endpoint" };
   IRemotableTypermediaNavigator _navigator = null!;

   public Given_an_endpoint_navigating_the_typermedia_it_serves_itself()
   {
      _host = MatrixEndpointHost.Create();
      _navigatingEndpoint = _host.RegisterEndpoint(new NavigatingEndpointDeclaration(_originalTueryResult));
      _host.RegisterEndpoint(new OtherEndpointDeclaration());
   }

   class NavigatingEndpointDeclaration : BestEffortEndpointDeclaration<NavigatingEndpointDeclaration>, IEndpointIdentity
   {
      public static string Name => "Navigating";
      public static EndpointId Id => new(Guid.Parse("3E9B6A41-7C25-4F80-B1D3-58A0C2E7F964"));

      readonly TueryResult _originalTueryResult;

      internal NavigatingEndpointDeclaration(TueryResult originalTueryResult) => _originalTueryResult = originalTueryResult;

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingSpecificationTypeMappings();

      protected override void RegisterTueryHandlers(ITueryHandlerRegistrar handle) => handle
         .ForTuery((LoopbackTuery _) => _originalTueryResult)
         .ForTuery((SharedTuery _) => new TueryResult { Message = "from the navigating endpoint" });

      //The throwing handler is a method group: a lambda that only throws would bind to the asynchronous form, which the
      //synchronous Post rejects.
      protected override void RegisterTypermediaTommandHandlers(ITypermediaTommandHandlerRegistrar handle) => handle
         .ForTommand((LoopbackTommand tommand) => new NumberResource { Value = tommand.Number * 2 })
         .ForTommand<ThrowingLoopbackTommand>(ThrowHandlerException);

      static void ThrowHandlerException(ThrowingLoopbackTommand _) => throw new InvalidOperationException(HandlerErrorMessage);
   }

   class OtherEndpointDeclaration : BestEffortEndpointDeclaration<OtherEndpointDeclaration>, IEndpointIdentity
   {
      public static string Name => "Other";
      public static EndpointId Id => new(Guid.Parse("A06D2F8C-91E4-4B37-8C5A-D4F1B9E02736"));

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingSpecificationTypeMappings();

      protected override void RegisterTueryHandlers(ITueryHandlerRegistrar handle) => handle
         .ForTuery((SharedTuery _) => new TueryResult { Message = "from the other endpoint" });
   }

   protected override async Task InitializeAsyncInternal()
   {
      await _host.StartAsync().caf();
      //The specification of a type both endpoints serve needs the other endpoint's advertisement seen by the navigating one:
      //otherwise it would pass however the navigator chose.
      await _host.AwaitEndpointsHaveDiscoveredEachOtherAsync().caf();
      _navigator = _navigatingEndpoint.ServiceLocator.Resolve<IRemotableTypermediaNavigator>();
   }

   protected override async Task DisposeAsyncInternal() => await _host.DisposeAsync().caf();

   [PCT] public async Task getting_a_tuery_it_serves_returns_its_own_handlers_result() =>
      (await _navigator.GetAsync(new LoopbackTuery())).Message.Must().Be("from the navigating endpoint");

   [PCT] public async Task the_tuerys_result_is_a_copy_of_what_the_handler_returned_as_when_another_endpoint_serves_it() =>
      (await _navigator.GetAsync(new LoopbackTuery())).Must().Satisfy(it => !ReferenceEquals(it, _originalTueryResult));

   [PCT] public async Task posting_a_tommand_it_serves_returns_its_own_handlers_result() =>
      (await _navigator.PostAsync(LoopbackTommand.Create(21))).Value.Must().Be(42);

   [PCT] public async Task a_handler_that_throws_fails_the_navigation_with_TessageHandlerFailedException_holding_the_handlers_exception() =>
      (await InvokingAsync(() => _navigator.PostAsync(new ThrowingLoopbackTommand())).Must().ThrowAsync<TessageHandlerFailedException>())
      .Which.Message.Must().Contain(HandlerErrorMessage);

   [PCT] public async Task a_handler_that_throws_fails_the_navigation_with_an_exception_that_gives_the_message_of_the_handlers_exception_alone() =>
      (await InvokingAsync(() => _navigator.PostAsync(new ThrowingLoopbackTommand())).Must().ThrowAsync<TessageHandlerFailedException>())
      .Which.OriginalExceptionMessage.Must().Be(HandlerErrorMessage);

   [PCT] public async Task a_type_the_other_endpoint_serves_too_is_executed_by_the_navigating_endpoint() =>
      (await _navigator.GetAsync(new SharedTuery())).Message.Must().Be("from the navigating endpoint");

   [PCT] public void getting_a_tuery_it_serves_synchronously_returns_its_own_handlers_result() =>
      _navigator.Get(new LoopbackTuery()).Message.Must().Be("from the navigating endpoint");

   [PCT] public void the_synchronous_tuerys_result_is_a_copy_of_what_the_handler_returned_as_when_another_endpoint_serves_it() =>
      _navigator.Get(new LoopbackTuery()).Must().Satisfy(it => !ReferenceEquals(it, _originalTueryResult));

   [PCT] public void posting_a_tommand_it_serves_synchronously_returns_its_own_handlers_result() =>
      _navigator.Post(LoopbackTommand.Create(21)).Value.Must().Be(42);

   [PCT] public void a_handler_that_throws_fails_the_synchronous_navigation_with_TessageHandlerFailedException_holding_the_handlers_exception() =>
      Invoking(() => _navigator.Post(new ThrowingLoopbackTommand())).Must().Throw<TessageHandlerFailedException>()
                                                                                       .Which.Message.Must().Contain(HandlerErrorMessage);

   [PCT] public void a_handler_that_throws_fails_the_synchronous_navigation_with_an_exception_that_gives_the_message_of_the_handlers_exception_alone() =>
      Invoking(() => _navigator.Post(new ThrowingLoopbackTommand())).Must().Throw<TessageHandlerFailedException>()
                                                                                       .Which.OriginalExceptionMessage.Must().Be(HandlerErrorMessage);

   [PCT] public void a_type_the_other_endpoint_serves_too_is_executed_synchronously_by_the_navigating_endpoint() =>
      _navigator.Get(new SharedTuery()).Message.Must().Be("from the navigating endpoint");
}
