using Compze.DependencyInjection.Abstractions;
using Compze.Tessaging._internal.TessagesInFlight;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;

namespace Compze.Tessaging.Hosting.Testing._private;

///<summary>What a <see cref="TestingEndpointHost"/> gives each endpoint it hosts, but for a place in its private endpoint registry:<br/>
/// the host's one tracker of tessages in flight, the transport the test chose, and an exactly-once endpoint's domain database.<br/>
/// The host offers it as <see cref="TestingEndpointHost.EnvironmentWithoutItsEndpointRegistry"/>, and its<br/>
/// <see cref="Compze.Hosting.EndpointHost.Environment"/> decorates it (<see cref="EnvironmentInTheTestingHostsEndpointRegistry"/>).</summary>
sealed class EnvironmentWithoutTheTestingHostsEndpointRegistry : IEndpointEnvironment
{
   readonly TessagesInFlightTracker _tessagesInFlightTracker;
   readonly Action<IComponentRegistrar> _registerTransport;
   readonly Action<ExactlyOnceEndpointBuilder>? _configureDomainDatabase;

   internal EnvironmentWithoutTheTestingHostsEndpointRegistry(TessagesInFlightTracker tessagesInFlightTracker, Action<IComponentRegistrar> registerTransport,
                                                              Action<ExactlyOnceEndpointBuilder>? configureDomainDatabase)
   {
      _tessagesInFlightTracker = tessagesInFlightTracker;
      _registerTransport = registerTransport;
      _configureDomainDatabase = configureDomainDatabase;
   }

   public void Configure(EndpointBuilder endpointBuilder)
   {
      endpointBuilder.TrackTessagesInFlightWith(_tessagesInFlightTracker);
      endpointBuilder.TransportProtocol(_registerTransport);
   }

   public void ConfigureDomainDatabase(ExactlyOnceEndpointBuilder endpointBuilder)
   {
      if(_configureDomainDatabase is null)
         throw new InvalidOperationException($"Hosting exactly-once endpoint {endpointBuilder.Configuration.Id} requires a database binding. Pass configureDomainDatabase to TestingEndpointHost.Create.");
      endpointBuilder.UseTestDirectoryForTommandRunnerLocks(new DirectoryInfo(Path.Combine(Path.GetTempPath(), "Compze", "Tests", "TommandRunners")));
      _configureDomainDatabase(endpointBuilder);
   }
}
