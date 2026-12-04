using System.Net;
using Compze.DbPool.Service._private.Endpoint;
using Compze.DbPool.Service._private.Instances;
using Compze.DbPool.ServiceClient._internal;
using Compze.DependencyInjection.Microsoft;
using Compze.Hosting;
using Compze.Hosting.AcrossMachines;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Tessaging.Endpoints;

namespace Compze.DbPool.Service._private;

///<summary>The DbPool service, running: it owns the SQL instances its <see cref="DbPoolServiceConfiguration"/> names, one of each engine, and<br/>
/// lends their databases to the DbPools of every machine that can reach it. A pool finds it through the registry server it runs, at its<br/>
/// <see cref="Address"/>, the one address a pool is configured with.</summary>
///<remarks>It owns an instance by holding a lock there, on a connection of its own, so that no two services lend the same databases, on<br/>
/// whatever addresses they reach the instance. It keeps the reservations in memory: a service that starts resets each database of its pool<br/>
/// that it finds, and lends it again once empty, even one that a test still holds.</remarks>
sealed class DbPoolService : IAsyncDisposable
{
   readonly EndpointRegistryServer _registryServer;
   readonly NetworkEndpointRegistry _registry;
   readonly OwnedSqlInstances _instances;
   readonly IEndpointHost _host;
   readonly IPAddress _listenOn;

   DbPoolService(DbPoolServiceConfiguration configuration, OwnedSqlInstances instances)
   {
      _listenOn = configuration.ListenOn;
      _instances = instances;
      _registryServer = EndpointRegistryServer.StartListeningAt(configuration.WhereTheRegistryServerListens);
      _registry = NetworkEndpointRegistry.OpenOnServerAt(DbPoolServiceRegistry.Name, new IPEndPoint(configuration.ListenOn, _registryServer.ListensAt.Port));
      _host = EndpointHost.Production.Create(() => new MicrosoftContainerBuilder());
      _host.RegisterEndpoint(new DbPoolServiceEndpoint(_instances), new DbPoolServiceEnvironment(configuration.ListenOn, _registry));
   }

   ///<summary>Starts the service as <paramref name="configuration"/> says: first its ownership of each SQL instance, then its registry server<br/>
   /// and its endpoint. An instance it can't reach yet, as when its server hasn't started, it goes on trying to own in the background.</summary>
   ///<exception cref="AnotherServiceOwnsTheInstanceException">Another service owns one of the instances: a SQL instance has one service.</exception>
   internal static async Task<DbPoolService> StartAsync(DbPoolServiceConfiguration configuration)
   {
#pragma warning disable CA2000 // Disposed below when the start fails, and by the service it is handed to otherwise.
      var instances = new OwnedSqlInstances(configuration.AssertValid());
#pragma warning restore CA2000
      try
      {
         await instances.StartedAsync().caf();
      }
      catch
      {
         await instances.DisposeAsync().caf();
         throw;
      }

      var service = new DbPoolService(configuration, instances);
      try
      {
         await service._host.StartAsync().caf();
         return service;
      }
      catch
      {
         await service.DisposeAsync().caf();
         throw;
      }
   }

   ///<summary>The address the pools reach the service at, which a test project's build property <c>CompzeDbPoolService</c> points them at: the configured<br/>
   /// <see cref="DbPoolServiceConfiguration.ListenOn"/>, and the port of its registry server, the configured one, or the one the operating<br/>
   /// system picked for port 0.</summary>
   internal IPEndPoint Address => new(_listenOn, _registryServer.ListensAt.Port);

   ///<summary>Completes when the service has stopped: when it is disposed, or when its endpoint stopped on a failure, which it then holds.</summary>
   internal Task Stopped => _host.Stopped;

   ///<summary>Stops the service: its endpoint, its registry server, and its ownership of each instance, whose lock it releases. The<br/>
   /// databases stay on the instances, for the next service to own them to reset and lend.</summary>
   public async ValueTask DisposeAsync()
   {
      await _host.DisposeAsync().caf();
      await _registry.DisposeAsync().caf();
      await _registryServer.DisposeAsync().caf();
      await _instances.DisposeAsync().caf();
   }
}
