using System.Text.Json.Serialization;
using Compze.Tessaging.Endpoints;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Hosting;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Internals.Testing;
using Compze.Threading.Tasks;
using Compze.Must;
using Compze.Tessaging;
using Compze.Tessaging.Endpoints.BestEffort;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Tessaging.Typermedia;
using Compze.Tessaging.TessageTypes;
using static Compze.Must.MustActions;
using Compze.Tessaging.Tests.Infrastructure.Hosting;
using Compze.UnitOfWork;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.IntegrationSpecifications.Hosting;

///<summary>
/// Two best-effort endpoints (<see cref="BestEffortEndpointDeclaration{TIdentity}"/>) converse in typermedia —
/// request/response neither queues nor persists, so the tier serves it identically to the exactly-once tier. The requesting
/// endpoint navigates the responding endpoint's tueries and tommands through its own
/// <see cref="IRemotableTypermediaNavigator"/>, routed by its router's live reconciliation against the registry its
/// environment declared it discovers through — never by a configured address. The responding endpoint's environment declares
/// no registry: it only serves, and navigating from it to a type another endpoint would serve fails loud naming the missing
/// declaration. The host is the
/// production host and the environment is the specification's own — nothing is pre-registered: everything each endpoint is
/// comes from its declaration and its environment.
///</summary>
public class Given_two_best_effort_endpoints_conversing_in_typermedia : UniversalTestBase
{
   readonly TemporaryEndpointRegistry _registry = new();

   readonly IEndpointHost _host;
   readonly BestEffortEndpoint _requestingEndpoint;
   readonly BestEffortEndpoint _respondingEndpoint;

   public Given_two_best_effort_endpoints_conversing_in_typermedia()
   {
      _host = EndpointHost.Production.Create(() => TestEnv.DIContainer.CreateTestingContainerBuilder(),
                                             MatrixBestEffortEnvironment.WithDiscovery(_registry.Registry));

      _requestingEndpoint = _host.RegisterEndpoint(new RequestingEndpointDeclaration());
      //The responding endpoint announces where it listens but declares no discovery: it is reachable, and navigates nowhere.
      _respondingEndpoint = _host.RegisterEndpoint(new RespondingEndpointDeclaration(), MatrixBestEffortEnvironment.WithAnnouncement(_registry.Registry));
   }

   class RequestingEndpointDeclaration : BestEffortEndpointDeclaration<RequestingEndpointDeclaration>, IEndpointIdentity
   {
      public static string Name => "TypermediaRequester";
      public static EndpointId Id { get; } = new(Guid.Parse("3F7B9C25-81D4-4A6E-B0F2-C58A17D93E46"));

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireIntegrationSpecificationTypeMappings();
   }

   internal class RespondingEndpointDeclaration : BestEffortEndpointDeclaration<RespondingEndpointDeclaration>, IEndpointIdentity
   {
      public static string Name => "TypermediaResponder";
      public static EndpointId Id { get; } = new(Guid.Parse("B93D40E7-2C58-4F1B-A6D9-04E8C6A25F17"));

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar
         .RequireIntegrationSpecificationTypeMappings()
         ._mutate(it => it.Register(Scoped.For<GreetingFlourisher>().CreatedBy(() => new GreetingFlourisher())));

      protected override void RegisterTueryHandlers(ITueryHandlerRegistrar handle) => handle
         .ForTuery((ResponderIdentityTuery _) => new ResponderIdentityResource(Name));

      protected override void RegisterTypermediaTommandHandlers(ITypermediaTommandHandlerRegistrar handle) => handle
         .ForTommand((RegisterGreetingTypermediaTommand tommand) => new GreetingRegisteredConfirmationResource(tommand.Greeting))
         .ForTommand((RegisterGreetingWithFlourishTommand tommand, GreetingFlourisher flourisher) => new GreetingRegisteredConfirmationResource(flourisher.AddFlourish(tommand.Greeting)))
         .ForTommand((AsyncRegisterGreetingTommand tommand, IUnitOfWorkResolver _) => Task.FromResult(new GreetingRegisteredConfirmationResource(tommand.Greeting)));
   }

   protected override async Task InitializeAsyncInternal() => await _host.StartAsync().caf();

   protected override async Task DisposeAsyncInternal()
   {
      await _host.DisposeAsync().caf();
      _registry.Dispose();
   }

   [PCT] public void a_remote_tuery_returns_the_responding_endpoints_identity_in_a_record_member_renamed_by_JsonPropertyName() =>
      NavigateFromRequester(navigator => navigator.Get(new ResponderIdentityTuery()))
        .AnsweredBy.Must().Be(RespondingEndpointDeclaration.Name);

   [PCT] public void a_tommand_posted_on_one_endpoint_is_handled_by_the_endpoint_handling_its_type_and_its_result_comes_back() =>
      NavigateFromRequester(navigator => navigator.Post(RegisterGreetingTypermediaTommand.Create("hello from the asking endpoint")))
        .Greeting.Must().Be("hello from the asking endpoint");

   [PCT] public void a_tommand_whose_handler_was_declared_through_the_with_dependency_overload_returns_a_result_using_the_resolved_dependency() =>
      NavigateFromRequester(navigator => navigator.Post(RegisterGreetingWithFlourishTommand.Create("hello")))
        .Greeting.Must().Be("hello, with a flourish!");

   [PCT] public void a_tommand_whose_handler_was_declared_through_the_core_async_result_verb_returns_a_result() =>
      NavigateFromRequester(navigator => navigator.Post(AsyncRegisterGreetingTommand.Create("hello asynchronously")))
        .Greeting.Must().Be("hello asynchronously");

   [PCT] public void navigating_from_the_endpoint_that_declared_no_discovery_registry_to_a_type_it_does_not_serve_fails_loud_naming_the_missing_declaration() =>
      Invoking(() => _respondingEndpoint.ServiceLocator.Resolve<IScopeFactory>().ExecuteInIsolatedScope(
                  scope => scope.Resolve<IRemotableTypermediaNavigator>().Get(new UnhandledTuery())))
        .Must().Throw<Exception>().Which.Message.Must().Contain("DiscoverEndpointsThrough/ParticipateIn");

   TResult NavigateFromRequester<TResult>(Func<IRemotableTypermediaNavigator, TResult> navigate) =>
      _requestingEndpoint.ServiceLocator.Resolve<IScopeFactory>().ExecuteInIsolatedScope(scope => navigate(scope.Resolve<IRemotableTypermediaNavigator>()));

   protected internal class ResponderIdentityTuery : Remotable.NonTransactional.Tueries.Tuery<ResponderIdentityResource>;

   protected internal class UnhandledTuery : Remotable.NonTransactional.Tueries.Tuery<ResponderIdentityResource>;

   protected internal sealed record ResponderIdentityResource([property: JsonPropertyName("endpoint")] string AnsweredBy);

   protected internal class RegisterGreetingTypermediaTommand : Remotable.AtMostOnce.AtMostOnceTypermediaTommand<GreetingRegisteredConfirmationResource>
   {
      RegisterGreetingTypermediaTommand() {}

      public static RegisterGreetingTypermediaTommand Create(string greeting) => new()
                                                                                 {
                                                                                    Greeting = greeting,
                                                                                    Id = TessageId.New()
                                                                                 };

      public string Greeting { get; private init; } = "";
   }

   protected internal class GreetingRegisteredConfirmationResource(string greeting)
   {
      public string Greeting { get; } = greeting;
   }

   protected internal class RegisterGreetingWithFlourishTommand : Remotable.AtMostOnce.AtMostOnceTypermediaTommand<GreetingRegisteredConfirmationResource>
   {
      RegisterGreetingWithFlourishTommand() {}

      public static RegisterGreetingWithFlourishTommand Create(string greeting) => new()
                                                                                            {
                                                                                               Greeting = greeting,
                                                                                               Id = TessageId.New()
                                                                                            };

      public string Greeting { get; private init; } = "";
   }

   protected internal class AsyncRegisterGreetingTommand : Remotable.AtMostOnce.AtMostOnceTypermediaTommand<GreetingRegisteredConfirmationResource>
   {
      AsyncRegisterGreetingTommand() {}

      public static AsyncRegisterGreetingTommand Create(string greeting) => new()
                                                                                              {
                                                                                                 Greeting = greeting,
                                                                                                 Id = TessageId.New()
                                                                                              };

      public string Greeting { get; private init; } = "";
   }

   class GreetingFlourisher
   {
      public string AddFlourish(string greeting) => $"{greeting}, with a flourish!";
   }
}
