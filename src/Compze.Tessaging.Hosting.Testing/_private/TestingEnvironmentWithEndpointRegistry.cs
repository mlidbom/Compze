using Compze.Hosting.SameMachine;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;

namespace Compze.Tessaging.Hosting.Testing._private;

///<summary>The environment a <see cref="TestingEndpointHost"/> builds its endpoints in by default, its<br/>
/// <see cref="Compze.Hosting.EndpointHost.Environment"/>: the host's environment without its endpoint registry<br/>
/// (<see cref="TestingEnvironmentWithoutEndpointRegistry"/>), with each endpoint taking part in that registry, which is<br/>
/// private to the host, so that the host's endpoints find each other, and only each other.</summary>
///<remarks>It tracks the endpoints it built, for <see cref="TestingEndpointHost.AwaitEndpointsHaveDiscoveredEachOtherAsync"/>,<br/>
/// which awaits only the endpoints that take part in the host's endpoint registry: those built in it, or in a decorator of it.</remarks>
sealed class TestingEnvironmentWithEndpointRegistry : IEndpointEnvironment
{
   readonly IEndpointEnvironment _environmentWithoutRegistry;
   readonly InterprocessEndpointRegistry _endpointRegistry;
   readonly HashSet<EndpointId> _participatingEndpointIds = [];

   internal TestingEnvironmentWithEndpointRegistry(IEndpointEnvironment environmentWithoutRegistry, InterprocessEndpointRegistry endpointRegistry)
   {
      _environmentWithoutRegistry = environmentWithoutRegistry;
      _endpointRegistry = endpointRegistry;
   }

   public void Configure(EndpointBuilder endpointBuilder)
   {
      _environmentWithoutRegistry.Configure(endpointBuilder);
      endpointBuilder.ParticipateIn(_endpointRegistry);
      _participatingEndpointIds.Add(endpointBuilder.Configuration.Id);
   }

   public void ConfigureDomainDatabase(ExactlyOnceEndpointBuilder endpointBuilder) => _environmentWithoutRegistry.ConfigureDomainDatabase(endpointBuilder);

   ///<summary>Whether <paramref name="endpoint"/> was built in this environment, or in a decorator of it, and so takes part in the host's endpoint registry.</summary>
   internal bool IsRegistryParticipant(Endpoint endpoint) => _participatingEndpointIds.Contains(endpoint.Id);
}
