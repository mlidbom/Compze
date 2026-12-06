using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.BestEffort;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tessaging.Typermedia;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Hosting;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using static Compze.Tests.Integration.Hosting.Given_two_best_effort_endpoints_conversing_in_typermedia;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.Hosting;

///<summary>
/// A <see cref="TestingEndpointHost"/> hosting two endpoints in its <see cref="Compze.Hosting.EndpointHost.Environment"/>, which
/// meet each other through the host's private endpoint registry, and two in its
/// <see cref="TestingEndpointHost.EnvironmentWithoutItsEndpointRegistry"/>, decorated with a place in a registry the
/// specification gives them, as a production composition decorates its production environment with its discovery: one only
/// discovers through it, as the tooling's hub discovers its Cloyd, and the other takes part in it, as that Cloyd does. Both
/// pairs' answering endpoints answer the same tuery, each with its own name, so the answer tells which registry the asking
/// endpoint found it through; and an asking endpoint that found both would fail, unable to choose.
///</summary>
public class Given_a_testing_host_with_two_endpoints_in_its_endpoint_registry_and_two_in_a_registry_of_the_specifications_own : UniversalTestBase
{
   readonly EndpointRegistryInATemporaryDirectory _registryOfTheSpecification = new();
   readonly TestingEndpointHost _host = CurrentTestsEndpointHost.Create();
   readonly BestEffortEndpoint _askingEndpointInTheHostsEndpointRegistry;
   readonly BestEffortEndpoint _askingEndpointInTheRegistryOfTheSpecification;

   public Given_a_testing_host_with_two_endpoints_in_its_endpoint_registry_and_two_in_a_registry_of_the_specifications_own()
   {
      _askingEndpointInTheHostsEndpointRegistry = _host.RegisterEndpoint(new AskingEndpointInTheHostsEndpointRegistry());
      _host.RegisterEndpoint(new AnsweringEndpointInTheHostsEndpointRegistry());

      _askingEndpointInTheRegistryOfTheSpecification = _host.RegisterEndpoint(
         new AskingEndpointInTheRegistryOfTheSpecification(),
         new EnvironmentWithADiscoveryOfItsOwn(_host.EnvironmentWithoutItsEndpointRegistry, it => it.DiscoverEndpointsThrough(_registryOfTheSpecification.Registry)));
      _host.RegisterEndpoint(
         new AnsweringEndpointInTheRegistryOfTheSpecification(),
         new EnvironmentWithADiscoveryOfItsOwn(_host.EnvironmentWithoutItsEndpointRegistry, it => it.ParticipateIn(_registryOfTheSpecification.Registry)));
   }

   protected override async Task InitializeAsyncInternal() => await _host.StartAsync();

   protected override async Task DisposeAsyncInternal()
   {
      await _host.DisposeAsync();
      _registryOfTheSpecification.Dispose();
   }

   [PCT] public void the_endpoint_discovering_through_the_registry_of_the_specification_is_answered_by_the_endpoint_taking_part_in_it() =>
      TheAnswerTo(_askingEndpointInTheRegistryOfTheSpecification).AnsweredBy.Must().Be(AnsweringEndpointInTheRegistryOfTheSpecification.Name);

   [PCT] public void the_asking_endpoint_in_the_hosts_endpoint_registry_is_answered_by_the_answering_endpoint_in_it() =>
      TheAnswerTo(_askingEndpointInTheHostsEndpointRegistry).AnsweredBy.Must().Be(AnsweringEndpointInTheHostsEndpointRegistry.Name);

   [PCT] public async Task awaiting_the_endpoints_meeting_each_other_completes_leaving_out_the_two_endpoints_in_the_registry_of_the_specification() =>
      await _host.AwaitEndpointsHaveMetEachOtherAsync();

   static AnswerResource TheAnswerTo(BestEffortEndpoint askingEndpoint) =>
      askingEndpoint.ServiceLocator.Resolve<IScopeFactory>().ExecuteInIsolatedScope(scope => scope.Resolve<IRemotableTypermediaNavigator>().Get(new GetTheAnswerTuery()));

   ///<summary>The host's environment without its endpoint registry, with a discovery of the endpoint's own declared besides, as a<br/>
   /// production composition decorates its production environment.</summary>
   sealed class EnvironmentWithADiscoveryOfItsOwn : IEndpointEnvironment
   {
      readonly IEndpointEnvironment _withoutTheHostsEndpointRegistry;
      readonly Action<EndpointBuilder> _declareItsDiscovery;

      internal EnvironmentWithADiscoveryOfItsOwn(IEndpointEnvironment withoutTheHostsEndpointRegistry, Action<EndpointBuilder> declareItsDiscovery)
      {
         _withoutTheHostsEndpointRegistry = withoutTheHostsEndpointRegistry;
         _declareItsDiscovery = declareItsDiscovery;
      }

      public void Configure(EndpointBuilder endpointBuilder)
      {
         _withoutTheHostsEndpointRegistry.Configure(endpointBuilder);
         _declareItsDiscovery(endpointBuilder);
      }

      public void ConfigureDomainDatabase(ExactlyOnceEndpointBuilder endpointBuilder) => _withoutTheHostsEndpointRegistry.ConfigureDomainDatabase(endpointBuilder);
   }

   sealed class AskingEndpointInTheHostsEndpointRegistry : BestEffortEndpointDeclaration<AskingEndpointInTheHostsEndpointRegistry>, IEndpointIdentity
   {
      public static string Name => nameof(AskingEndpointInTheHostsEndpointRegistry);
      public static EndpointId Id { get; } = new(Guid.Parse("5b1f0c2e-7a3d-4e8b-9c61-2f4d8a0e6b13"));

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireIntegrationTestTypeMappings();
   }

   sealed class AnsweringEndpointInTheHostsEndpointRegistry : BestEffortEndpointDeclaration<AnsweringEndpointInTheHostsEndpointRegistry>, IEndpointIdentity
   {
      public static string Name => nameof(AnsweringEndpointInTheHostsEndpointRegistry);
      public static EndpointId Id { get; } = new(Guid.Parse("c4e9a7d1-3b6f-4a20-8e5c-91d7f2b0a6e4"));

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireIntegrationTestTypeMappings();

      protected override void RegisterTueryHandlers(ITueryHandlerRegistrar handle) => handle.ForTuery((GetTheAnswerTuery _) => new AnswerResource(Name));
   }

   sealed class AskingEndpointInTheRegistryOfTheSpecification : BestEffortEndpointDeclaration<AskingEndpointInTheRegistryOfTheSpecification>, IEndpointIdentity
   {
      public static string Name => nameof(AskingEndpointInTheRegistryOfTheSpecification);
      public static EndpointId Id { get; } = new(Guid.Parse("8f2d6b4a-0c19-4e7f-a3b5-6d0e9c1f7a28"));

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireIntegrationTestTypeMappings();
   }

   sealed class AnsweringEndpointInTheRegistryOfTheSpecification : BestEffortEndpointDeclaration<AnsweringEndpointInTheRegistryOfTheSpecification>, IEndpointIdentity
   {
      public static string Name => nameof(AnsweringEndpointInTheRegistryOfTheSpecification);
      public static EndpointId Id { get; } = new(Guid.Parse("e07a3c95-4d2b-4f61-b8e0-5a9c3d7f1b42"));

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireIntegrationTestTypeMappings();

      protected override void RegisterTueryHandlers(ITueryHandlerRegistrar handle) => handle.ForTuery((GetTheAnswerTuery _) => new AnswerResource(Name));
   }
}
