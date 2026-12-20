using Compze.Hosting.SameMachine;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;

namespace Compze.Tessaging.Hosting.Testing._private;

///<summary>The environment a <see cref="TestingEndpointHost"/> builds its endpoints in by default, its<br/>
/// <see cref="Compze.Hosting.EndpointHost.Environment"/>: the host's environment without its endpoint registry<br/>
/// (<see cref="EnvironmentWithoutTheTestingHostsEndpointRegistry"/>), with each endpoint taking part in that registry, which is<br/>
/// private to the host, so that the host's endpoints find each other, and only each other.</summary>
///<remarks>It remembers the endpoints it built, for <see cref="TestingEndpointHost.AwaitEndpointsHaveDiscoveredEachOtherAsync"/>,<br/>
/// which awaits only the endpoints that take part in the host's endpoint registry: those built in it, or in a decorator of it.</remarks>
sealed class EnvironmentInTheTestingHostsEndpointRegistry : IEndpointEnvironment
{
   readonly IEndpointEnvironment _withoutTheHostsEndpointRegistry;
   readonly InterprocessEndpointRegistry _endpointRegistry;
   readonly HashSet<EndpointId> _endpointsTakingPart = [];

   internal EnvironmentInTheTestingHostsEndpointRegistry(IEndpointEnvironment withoutTheHostsEndpointRegistry, InterprocessEndpointRegistry endpointRegistry)
   {
      _withoutTheHostsEndpointRegistry = withoutTheHostsEndpointRegistry;
      _endpointRegistry = endpointRegistry;
   }

   public void Configure(EndpointBuilder endpointBuilder)
   {
      _withoutTheHostsEndpointRegistry.Configure(endpointBuilder);
      endpointBuilder.ParticipateIn(_endpointRegistry);
      _endpointsTakingPart.Add(endpointBuilder.Configuration.Id);
   }

   public void ConfigureDomainDatabase(ExactlyOnceEndpointBuilder endpointBuilder) => _withoutTheHostsEndpointRegistry.ConfigureDomainDatabase(endpointBuilder);

   ///<summary>Whether <paramref name="endpoint"/> was built in this environment, or in a decorator of it, and so takes part in the host's endpoint registry.</summary>
   internal bool TakesPartInTheHostsEndpointRegistry(Endpoint endpoint) => _endpointsTakingPart.Contains(endpoint.Id);
}
