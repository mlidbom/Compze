using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tests.Infrastructure.Matrix;

namespace Compze.Tessaging.Specifications.BestEffort;

sealed class DiscoveryEnvironment(IEndpointRegistry? registry = null) : IEndpointEnvironment
{
   readonly IEndpointRegistry? _registry = registry;

   public void Configure(EndpointBuilder builder)
   {
      builder.TransportProtocol(it => it.CurrentTestsEndpointTransport())
             .Serializer(it => it.CurrentTestsSerializersIfNotClonedContainer());
      if(_registry != null) builder.DiscoverEndpointsThrough(_registry);
   }

   public void ConfigureDomainDatabase(ExactlyOnceEndpointBuilder builder) => throw new NotSupportedException();
}
