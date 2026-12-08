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
   ///<summary>The folder of the tommand runner locks of every testing host's endpoints, which every test process on the machine shares,<br/>
   /// rather than keeping them in its <see cref="TestProcessDirectory"/>. A test process that is killed while an endpoint runs, as when<br/>
   /// a developer stops the debugger, leaves the endpoint's tommand runner open in its database, and only a process in the same lock<br/>
   /// domain takes it over. The locks no process holds are deleted as each process opens the folder first.</summary>
   static DirectoryInfo TheFolderOfTheTommandRunnerLocks => new(Path.Combine(Path.GetTempPath(), "Compze", "Tests", "TommandRunners"));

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
      endpointBuilder.UseTestDirectoryForTommandRunnerLocks(TheFolderOfTheTommandRunnerLocks);
      _configureDomainDatabase(endpointBuilder);
   }
}
