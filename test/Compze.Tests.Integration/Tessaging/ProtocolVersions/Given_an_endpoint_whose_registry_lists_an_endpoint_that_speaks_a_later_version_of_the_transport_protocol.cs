using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Hosting.SameMachine;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.BestEffort;
using Compze.Tessaging.Typermedia;
using Compze.Tessaging.Typermedia.Client;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Tests.Integration.Hosting;
using static Compze.Must.MustActions;
using static Compze.Tests.Integration.Hosting.Given_two_best_effort_endpoints_conversing_in_typermedia;

// ReSharper disable InconsistentNaming for testing
#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.Tessaging.ProtocolVersions;

///<summary>An endpoint discovers its peers through a registry that lists an endpoint of version 4 of the transport<br/>
/// protocol, where the endpoint itself speaks version 3. Version 4 is one that no Compze speaks yet, so that endpoint is<br/>
/// simulated (<see cref="SimulatedEndpointOfALaterProtocolVersion"/>).</summary>
///<remarks>The endpoint cannot ask such a peer what it serves, so it passes it over. Whatever the peer serves is then<br/>
/// missing, and a call that waits for a handler of it ends as one for a type that nothing serves. What that failure<br/>
/// says is the only place where whoever deploys the two is told why.</remarks>
public class Given_an_endpoint_whose_registry_lists_an_endpoint_that_speaks_a_later_version_of_the_transport_protocol : UniversalTestBase
{
   readonly InterprocessEndpointRegistry _registry = InterprocessEndpointRegistry.OpenOrCreateSessionLocal(
      Guid.NewGuid().ToString(),
      Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "Compze", "Tests", "EndpointRegistry")));

   SimulatedEndpointOfALaterProtocolVersion _endpointOfTheLaterVersion = null!;
   BestEffortEndpoint _navigatingEndpoint = null!;

   sealed class NavigatingEndpoint : BestEffortEndpointDeclaration<NavigatingEndpoint>, IEndpointIdentity
   {
      public static string Name => nameof(NavigatingEndpoint);
      public static EndpointId Id { get; } = new(Guid.Parse("b1c4f2a8-6d0e-4b57-9c3a-2e8f7d5a1c64"));

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireIntegrationTestTypeMappings();

      //Short deliberately: the specification pins what the failure says once the patience has run out, so waiting out the default would only slow the suite.
      protected override TimeSpan? HandlerAvailabilityPatience => TimeSpan.FromMilliseconds(100);
   }

   protected override async Task InitializeAsyncInternal()
   {
      _endpointOfTheLaterVersion = SimulatedEndpointOfALaterProtocolVersion.OnTheCurrentTestsTransport();
      _registry.AnnounceEndpointAddress(new EndpointId(Guid.NewGuid()), _endpointOfTheLaterVersion.Address);
      _navigatingEndpoint = new NavigatingEndpoint().Build(TestEnv.DIContainer.CreateTestingContainerBuilder(),
                                                           CurrentTestsBestEffortEnvironment.DiscoveringEndpointsThrough(_registry));
      await _navigatingEndpoint.StartAsync();
   }

   protected override async Task DisposeAsyncInternal()
   {
      if(_navigatingEndpoint != null) await _navigatingEndpoint.DisposeAsync();
      if(_endpointOfTheLaterVersion != null) await _endpointOfTheLaterVersion.DisposeAsync();
      _registry.Dispose();
   }

   [PCT] public async Task navigating_a_typermedia_type_that_nothing_it_met_serves_fails_naming_the_endpoint_it_passed_over_the_version_each_of_the_two_speaks_and_which_to_upgrade() =>
      (await InvokingAsync(() => _navigatingEndpoint.ServiceLocator.Resolve<IRemotableTypermediaNavigator>().GetAsync(new TueryNoEndpointServes()))
            .Must().ThrowAsync<NoHandlerForTypermediaTypeException>())
     .Which.Message.Must().Contain($"The endpoint at {_endpointOfTheLaterVersion.Address.Uri} speaks version 4 of Compze's transport protocol and this process speaks version 3.")
     .Contain("Upgrade the Compze packages of this process, which speaks the older version.");
}
