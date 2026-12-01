using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Hosting;
using Compze.Hosting.SameMachine;
using Compze.Underscore;
using Compze.Hosting.Testing;
using Compze.Hosting.Testing.Wiring;
using Compze.Internals.Testing;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Must;
using Compze.Tessaging;
using Compze.Tessaging.Endpoints.BestEffort;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Tessaging.Typermedia;
using Compze.Tessaging.TessageTypes;
using static Compze.Must.MustActions;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.Hosting;

///<summary>
/// Two best-effort endpoints (<see cref="BestEffortEndpointDeclaration{TIdentity}"/>) converse in typermedia —
/// request/response neither queues nor persists, so the tier serves it identically to the exactly-once tier. The asking
/// endpoint navigates the answering endpoint's tueries and tommands through its own
/// <see cref="IRemotableTypermediaNavigator"/>, routed by its router's live reconciliation against the registry its
/// environment declared it discovers through — never by a configured address. The answering endpoint's environment declares
/// no registry: it only serves, and navigating from it to a type another endpoint would serve fails loud naming the missing
/// declaration. The host is the
/// production host and the environment is the specification's own — nothing is pre-registered: everything each endpoint is
/// comes from its declaration and its environment.
///</summary>
public class Given_two_best_effort_endpoints_conversing_in_typermedia : UniversalTestBase
{
   static DirectoryInfo TestDirectory => new DirectoryInfo(Path.Combine(Path.GetTempPath(), "Compze", "Tests", "EndpointRegistry"))._mutate(it => it.Create());
   readonly InterprocessEndpointRegistry _registry = InterprocessEndpointRegistry.OpenOrCreateSessionLocal(Guid.NewGuid().ToString(), TestDirectory);

   readonly IEndpointHost _host;
   readonly BestEffortEndpoint _askingEndpoint;
   readonly BestEffortEndpoint _answeringEndpoint;

   public Given_two_best_effort_endpoints_conversing_in_typermedia()
   {
      _host = EndpointHost.Production.Create(() => TestEnv.DIContainer.CreateTestingContainerBuilder(),
                                             CurrentTestsBestEffortEnvironment.DiscoveringEndpointsThrough(_registry));

      _askingEndpoint = _host.RegisterEndpoint(new AskingEndpointDeclaration());
      //The answering endpoint announces where it listens but declares no discovery: it is reachable, and navigates nowhere.
      _answeringEndpoint = _host.RegisterEndpoint(new AnsweringEndpointDeclaration(), CurrentTestsBestEffortEnvironment.AnnouncingItsAddressTo(_registry));
   }

   class AskingEndpointDeclaration : BestEffortEndpointDeclaration<AskingEndpointDeclaration>, IEndpointIdentity
   {
      public static string Name => "TypermediaAskingEndpoint";
      public static EndpointId Id { get; } = new(Guid.Parse("3F7B9C25-81D4-4A6E-B0F2-C58A17D93E46"));

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireIntegrationTestTypeMappings();
   }

   internal class AnsweringEndpointDeclaration : BestEffortEndpointDeclaration<AnsweringEndpointDeclaration>, IEndpointIdentity
   {
      public static string Name => "TypermediaAnsweringEndpoint";
      public static EndpointId Id { get; } = new(Guid.Parse("B93D40E7-2C58-4F1B-A6D9-04E8C6A25F17"));

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar
         .RequireIntegrationTestTypeMappings()
         ._mutate(it => it.Register(Scoped.For<GreetingFlourisher>().CreatedBy(() => new GreetingFlourisher())));

      protected override void RegisterTueryHandlers(ITueryHandlerRegistrar handle) => handle
         .ForTuery((GetTheAnswerTuery _) => new AnswerResource(answeredBy: Name));

      protected override void RegisterTypermediaTommandHandlers(ITypermediaTommandHandlerRegistrar handle) => handle
         .ForTommand((RegisterGreetingTypermediaTommand tommand) => new GreetingRegisteredConfirmationResource(tommand.Greeting))
         .ForTommand((RegisterGreetingWithAResolvedFlourishTommand tommand, GreetingFlourisher flourisher) => new GreetingRegisteredConfirmationResource(flourisher.AddFlourish(tommand.Greeting)))
         .ForTommand((RegisterGreetingThroughTheCoreAsyncVerbTommand tommand, IUnitOfWorkResolver _) => Task.FromResult(new GreetingRegisteredConfirmationResource(tommand.Greeting)));
   }

   protected override async Task InitializeAsyncInternal() => await _host.StartAsync().caf();

   protected override async Task DisposeAsyncInternal() => await _host.DisposeAsync().caf();

   [PCT] public void a_tuery_executed_on_one_endpoint_is_answered_by_the_endpoint_handling_its_type() =>
      NavigateFromTheAskingEndpoint(navigator => navigator.Get(new GetTheAnswerTuery()))
        .AnsweredBy.Must().Be(AnsweringEndpointDeclaration.Name);

   [PCT] public void a_tommand_posted_on_one_endpoint_is_handled_by_the_endpoint_handling_its_type_and_its_result_comes_back() =>
      NavigateFromTheAskingEndpoint(navigator => navigator.Post(RegisterGreetingTypermediaTommand.Create("hello from the asking endpoint")))
        .Greeting.Must().Be("hello from the asking endpoint");

   [PCT] public void a_tommand_whose_handler_was_declared_through_the_with_dependency_overload_is_answered_using_the_resolved_dependency() =>
      NavigateFromTheAskingEndpoint(navigator => navigator.Post(RegisterGreetingWithAResolvedFlourishTommand.Create("hello")))
        .Greeting.Must().Be("hello, with a flourish!");

   [PCT] public void a_tommand_whose_handler_was_declared_through_the_core_async_result_verb_is_answered() =>
      NavigateFromTheAskingEndpoint(navigator => navigator.Post(RegisterGreetingThroughTheCoreAsyncVerbTommand.Create("hello asynchronously")))
        .Greeting.Must().Be("hello asynchronously");

   [PCT] public void navigating_from_the_endpoint_that_declared_no_discovery_registry_to_a_type_it_does_not_serve_fails_loud_naming_the_missing_declaration() =>
      Invoking(() => _answeringEndpoint.ServiceLocator.Resolve<IScopeFactory>().ExecuteInIsolatedScope(
                  scope => scope.Resolve<IRemotableTypermediaNavigator>().Get(new TueryNoEndpointServes())))
        .Must().Throw<Exception>().Which.Message.Must().Contain("DiscoverEndpointsThrough/ParticipateIn");

   TResult NavigateFromTheAskingEndpoint<TResult>(Func<IRemotableTypermediaNavigator, TResult> navigate) =>
      _askingEndpoint.ServiceLocator.Resolve<IScopeFactory>().ExecuteInIsolatedScope(scope => navigate(scope.Resolve<IRemotableTypermediaNavigator>()));

   protected internal class GetTheAnswerTuery : Remotable.NonTransactional.Tueries.Tuery<AnswerResource>;

   protected internal class TueryNoEndpointServes : Remotable.NonTransactional.Tueries.Tuery<AnswerResource>;

   protected internal class AnswerResource(string answeredBy)
   {
      public string AnsweredBy { get; private set; } = answeredBy;
   }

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

   protected internal class RegisterGreetingWithAResolvedFlourishTommand : Remotable.AtMostOnce.AtMostOnceTypermediaTommand<GreetingRegisteredConfirmationResource>
   {
      RegisterGreetingWithAResolvedFlourishTommand() {}

      public static RegisterGreetingWithAResolvedFlourishTommand Create(string greeting) => new()
                                                                                            {
                                                                                               Greeting = greeting,
                                                                                               Id = TessageId.New()
                                                                                            };

      public string Greeting { get; private init; } = "";
   }

   protected internal class RegisterGreetingThroughTheCoreAsyncVerbTommand : Remotable.AtMostOnce.AtMostOnceTypermediaTommand<GreetingRegisteredConfirmationResource>
   {
      RegisterGreetingThroughTheCoreAsyncVerbTommand() {}

      public static RegisterGreetingThroughTheCoreAsyncVerbTommand Create(string greeting) => new()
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
