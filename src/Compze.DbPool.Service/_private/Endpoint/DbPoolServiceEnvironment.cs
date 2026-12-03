using System.Net;
using Compze.Hosting.AcrossMachines;
using Compze.Serialization.SystemTextJson.Wiring;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Transport.Tcp;

namespace Compze.DbPool.Service._private.Endpoint;

///<summary>Where the service's endpoint runs: the TCP transport, listening on the address the configuration names, System.Text.Json, and<br/>
/// the service's own registry, where the endpoint announces the address it listens at.</summary>
sealed class DbPoolServiceEnvironment : IEndpointEnvironment
{
   readonly IPAddress _listenOn;
   readonly NetworkEndpointRegistry _registry;

   internal DbPoolServiceEnvironment(IPAddress listenOn, NetworkEndpointRegistry registry)
   {
      _listenOn = listenOn;
      _registry = registry;
   }

   public void Configure(EndpointBuilder endpointBuilder) =>
      endpointBuilder.TcpEndpointTransport(_listenOn)
                     .SystemTextJsonSerializer()
                     .ParticipateIn(_registry);

   public void ConfigureDomainDatabase(ExactlyOnceEndpointBuilder endpointBuilder) {} //Never called: the service's endpoint is a best-effort endpoint, which has no domain database.
}
