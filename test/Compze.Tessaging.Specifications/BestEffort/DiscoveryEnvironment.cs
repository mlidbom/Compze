using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tests.Infrastructure.Matrix;

namespace Compze.Tessaging.Specifications.BestEffort;

sealed class DiscoveryEnvironment(ControlledEndpointDiscovery? registry = null) : IEndpointEnvironment
{
   readonly ControlledEndpointDiscovery? _registry = registry;

   public void Configure(EndpointBuilder builder)
   {
      builder.ConfigureTransport(it => it.RegisterMatrixEndpointTransport());
      if(_registry != null) builder.DiscoverEndpointsThrough(_registry.Registry);
   }

   public void ConfigureDomainDatabase(ExactlyOnceEndpointBuilder builder) =>
      builder.ConfigurePersistence(it => it.RegisterMatrixEndpointPersistence(builder.Configuration.Id.ToString()));
}
