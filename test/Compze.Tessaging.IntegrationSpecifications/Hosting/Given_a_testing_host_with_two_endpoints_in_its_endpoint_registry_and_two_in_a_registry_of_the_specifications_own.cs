using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.BestEffort;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tessaging.Typermedia;
using Compze.Tests.Infrastructure;
using Compze.Tessaging.Tests.Infrastructure.Hosting;
using Compze.Tessaging.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using static Compze.Tessaging.IntegrationSpecifications.Hosting.Given_two_best_effort_endpoints_conversing_in_typermedia;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.IntegrationSpecifications.Hosting;

///<summary>Two pairs of endpoints discover each other through separate registries. One pair uses<br/>
/// the host's default registry, the other supplies its own through <see cref="TestingEndpointHost.EnvironmentWithoutEndpointRegistry"/>.<br/>
/// The responders handle the same tuery. The returned identity shows which pair discovered each other.</summary>
public class Given_a_testing_host_with_two_endpoints_in_its_endpoint_registry_and_two_in_a_registry_of_the_specifications_own : UniversalTestBase
{
   readonly TemporaryEndpointRegistry _specificationRegistry = new();
   readonly TestingEndpointHost _host = MatrixEndpointHost.Create();
   readonly BestEffortEndpoint _hostRegistryRequester;
   readonly BestEffortEndpoint _specificationRegistryRequester;

   public Given_a_testing_host_with_two_endpoints_in_its_endpoint_registry_and_two_in_a_registry_of_the_specifications_own()
   {
      _hostRegistryRequester = _host.RegisterEndpoint(new HostRegistryRequester());
      _host.RegisterEndpoint(new HostRegistryResponder());

      _specificationRegistryRequester = _host.RegisterEndpoint(
         new SpecificationRegistryRequester(),
         new CustomDiscoveryEnvironment(_host.EnvironmentWithoutEndpointRegistry, it => it.DiscoverEndpointsThrough(_specificationRegistry.Registry)));
      _host.RegisterEndpoint(
         new SpecificationRegistryResponder(),
         new CustomDiscoveryEnvironment(_host.EnvironmentWithoutEndpointRegistry, it => it.ParticipateIn(_specificationRegistry.Registry)));
   }

   protected override async Task InitializeAsyncInternal() => await _host.StartAsync();

   protected override async Task DisposeAsyncInternal()
   {
      await _host.DisposeAsync();
      _specificationRegistry.Dispose();
   }

   [PCT] public void the_endpoint_in_the_specification_registry_responds_to_the_requester_discovering_through_it() =>
      GetResponse(_specificationRegistryRequester).AnsweredBy.Must().Be(SpecificationRegistryResponder.Name);

   [PCT] public void the_endpoint_in_the_host_registry_responds_to_the_requester_in_it() =>
      GetResponse(_hostRegistryRequester).AnsweredBy.Must().Be(HostRegistryResponder.Name);

   [PCT] public async Task awaiting_endpoint_discovery_excludes_the_two_endpoints_in_the_specification_registry() =>
      await _host.AwaitEndpointsHaveDiscoveredEachOtherAsync();

   static ResponderIdentityResource GetResponse(BestEffortEndpoint requestingEndpoint) =>
      requestingEndpoint.ServiceLocator.Resolve<IScopeFactory>().ExecuteInIsolatedScope(scope => scope.Resolve<IRemotableTypermediaNavigator>().Get(new ResponderIdentityTuery()));

   ///<summary>The host's environment without its endpoint registry, with a discovery of the endpoint's own declared besides, as a<br/>
   /// production composition decorates its production environment.</summary>
   sealed class CustomDiscoveryEnvironment : IEndpointEnvironment
   {
      readonly IEndpointEnvironment _environmentWithoutRegistry;
      readonly Action<EndpointBuilder> _configureDiscovery;

      internal CustomDiscoveryEnvironment(IEndpointEnvironment environmentWithoutRegistry, Action<EndpointBuilder> configureDiscovery)
      {
         _environmentWithoutRegistry = environmentWithoutRegistry;
         _configureDiscovery = configureDiscovery;
      }

      public void Configure(EndpointBuilder endpointBuilder)
      {
         _environmentWithoutRegistry.Configure(endpointBuilder);
         _configureDiscovery(endpointBuilder);
      }

      public void ConfigureDomainDatabase(ExactlyOnceEndpointBuilder endpointBuilder) => _environmentWithoutRegistry.ConfigureDomainDatabase(endpointBuilder);
   }

   sealed class HostRegistryRequester : BestEffortEndpointDeclaration<HostRegistryRequester>, IEndpointIdentity
   {
      public static string Name => nameof(HostRegistryRequester);
      public static EndpointId Id { get; } = new(Guid.Parse("5b1f0c2e-7a3d-4e8b-9c61-2f4d8a0e6b13"));

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireIntegrationSpecificationTypeMappings();
   }

   sealed class HostRegistryResponder : BestEffortEndpointDeclaration<HostRegistryResponder>, IEndpointIdentity
   {
      public static string Name => nameof(HostRegistryResponder);
      public static EndpointId Id { get; } = new(Guid.Parse("c4e9a7d1-3b6f-4a20-8e5c-91d7f2b0a6e4"));

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireIntegrationSpecificationTypeMappings();

      protected override void RegisterTueryHandlers(ITueryHandlerRegistrar handle) => handle.ForTuery((ResponderIdentityTuery _) => new ResponderIdentityResource(Name));
   }

   sealed class SpecificationRegistryRequester : BestEffortEndpointDeclaration<SpecificationRegistryRequester>, IEndpointIdentity
   {
      public static string Name => nameof(SpecificationRegistryRequester);
      public static EndpointId Id { get; } = new(Guid.Parse("8f2d6b4a-0c19-4e7f-a3b5-6d0e9c1f7a28"));

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireIntegrationSpecificationTypeMappings();
   }

   sealed class SpecificationRegistryResponder : BestEffortEndpointDeclaration<SpecificationRegistryResponder>, IEndpointIdentity
   {
      public static string Name => nameof(SpecificationRegistryResponder);
      public static EndpointId Id { get; } = new(Guid.Parse("e07a3c95-4d2b-4f61-b8e0-5a9c3d7f1b42"));

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireIntegrationSpecificationTypeMappings();

      protected override void RegisterTueryHandlers(ITueryHandlerRegistrar handle) => handle.ForTuery((ResponderIdentityTuery _) => new ResponderIdentityResource(Name));
   }
}
