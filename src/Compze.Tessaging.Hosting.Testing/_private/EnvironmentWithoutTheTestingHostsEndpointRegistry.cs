using Compze.DependencyInjection.Abstractions;
using Compze.Tessaging._internal.TessagesInFlight;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;

namespace Compze.Tessaging.Hosting.Testing._private;

///<summary>What a <see cref="TestingEndpointHost"/> gives each endpoint it hosts, but for a place in its private endpoint registry:<br/>
/// the host's one tracker of tessages in flight, the transport the test chose, and an exactly-once endpoint's domain database, when<br/>
/// the host was given a binding of it.<br/>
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

   ///<summary>Binds the endpoint to its domain database, when the host was given a binding of it. Without one, it binds none, which<br/>
   /// leaves the binding to an environment that decorates this one: an endpoint that nothing binds fails as it is built.</summary>
   public void ConfigureDomainDatabase(ExactlyOnceEndpointBuilder endpointBuilder) => _configureDomainDatabase?.Invoke(endpointBuilder);
}
