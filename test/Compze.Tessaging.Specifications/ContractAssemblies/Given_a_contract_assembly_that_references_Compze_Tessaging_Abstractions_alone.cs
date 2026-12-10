using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.BestEffort;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.Typermedia;
using Compze.Tests.AbstractionsOnlyContract;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Compze.TypeIdentifiers.DependencyInjection;
using Compze.xUnitBDD;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.ContractAssemblies;

///<summary>Specifies that a contract assembly, such as the processes of an application share, needs Compze.Tessaging.Abstractions<br/>
/// alone to name an endpoint by its <see cref="EndpointId"/> and to publish a <see cref="NavigationSpecification{TResult}"/>, and<br/>
/// that both work for the endpoints Compze.Tessaging runs: <see cref="GreeterEndpoint"/> and <see cref="GreeterApi"/>.</summary>
public class Given_a_contract_assembly_that_references_Compze_Tessaging_Abstractions_alone : UniversalTestBase
{
   static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

   [XF] public void its_assembly_references_Compze_Tessaging_Abstractions_and_not_Compze_Tessaging() =>
      typeof(GreeterEndpoint).Assembly.GetReferencedAssemblies().Select(it => it.Name).ToList()
                             .Must().Satisfy(names => names.Contains("Compze.Tessaging.Abstractions") && !names.Contains("Compze.Tessaging"));

   public class with_an_endpoint_declared_under_its_endpoint_identity_and_another_subscribing_to_its_tevents : Given_a_contract_assembly_that_references_Compze_Tessaging_Abstractions_alone
   {
      readonly TestingEndpointHost _host;
      readonly BestEffortEndpoint _subscriber;
      readonly TaskCompletionSource _deliveryFromTheGreeterStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);
      IRemotableTypermediaNavigator _subscribersNavigator = null!;

      public with_an_endpoint_declared_under_its_endpoint_identity_and_another_subscribing_to_its_tevents()
      {
         _host = CurrentTestsEndpointHost.Create();
         _host.RegisterEndpoint(new GreeterEndpointDeclaration());
         _subscriber = _host.RegisterEndpoint(new SubscriberDeclaration(this));
      }

      protected override async Task InitializeAsyncInternal()
      {
         await _host.StartAsync();
         await _host.AwaitEndpointsHaveMetEachOtherAsync();
         _subscribersNavigator = _subscriber.ServiceLocator.Resolve<IRemotableTypermediaNavigator>();
      }

      protected override async Task DisposeAsyncInternal() => await _host.DisposeAsync();

      [PCT] public async Task the_subscriber_hears_that_delivery_started_from_the_endpoint_the_contracts_EndpointId_names() =>
         await _deliveryFromTheGreeterStarted.Task.WaitAsync(Patience);

      [PCT] public void the_contracts_navigation_specification_navigated_on_the_subscriber_returns_the_text_of_the_greeting_it_navigates_to() =>
         GreeterApi.GreetingTextFor("Ada").NavigateOn(_subscribersNavigator).Must().Be("Hello, Ada");

      [PCT] public async Task the_contracts_navigation_specification_navigated_asynchronously_on_the_subscriber_returns_the_text_of_the_greeting_it_navigates_to() =>
         (await _subscribersNavigator.NavigateAsync(GreeterApi.GreetingTextFor("Ada"))).Must().Be("Hello, Ada");

      ///<summary>The endpoint the contract's <see cref="GreeterEndpoint"/> identifies, declared under it: serves <see cref="GreeterApi"/>.</summary>
      sealed class GreeterEndpointDeclaration : BestEffortEndpointDeclaration<GreeterEndpoint>
      {
         protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireMappedTypesFromAssemblyContaining<GreeterEndpoint>();

         protected override void RegisterTueryHandlers(ITueryHandlerRegistrar handle) => handle
            .ForTuery((GreeterStartTuery _) => new GreeterStart())
            .ForTuery((GreetingTuery tuery) => new Greeting { Text = $"Hello, {tuery.Name}" });
      }

      ///<summary>Subscribes to the greeter's <see cref="IGreeterTevent.Greeted"/>, and names the greeter by the contract's <see cref="EndpointId"/><br/>
      /// to hear when delivery from it starts.</summary>
      sealed class SubscriberDeclaration : BestEffortEndpointDeclaration<SubscriberDeclaration>, IEndpointIdentity
      {
         readonly with_an_endpoint_declared_under_its_endpoint_identity_and_another_subscribing_to_its_tevents _specification;
         internal SubscriberDeclaration(with_an_endpoint_declared_under_its_endpoint_identity_and_another_subscribing_to_its_tevents specification) => _specification = specification;

         public static string Name => "SubscriberOfTheGreeter";
         public static EndpointId Id { get; } = new(Guid.Parse("c2e85b1f-4a07-49d3-8f6e-b19d3a0c7e52"));

         protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireMappedTypesFromAssemblyContaining<GreeterEndpoint>();

         protected override void RegisterBestEffortTeventHandlers(IBestEffortTeventHandlerRegistrar handle) => handle.ForTevent((IGreeterTevent.Greeted _) => {});

         protected override void Declare(BestEffortEndpointBuilder endpoint) =>
            endpoint.BestEffortSubscriptionNotifications.OnDeliveryStartedOrResumedFrom(GreeterEndpoint.Id, (_, _) =>
            {
               _specification._deliveryFromTheGreeterStarted.TrySetResult();
               return Task.CompletedTask;
            });
      }
   }
}
