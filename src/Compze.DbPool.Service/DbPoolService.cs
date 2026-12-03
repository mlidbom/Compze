using System.Net;
using Compze.DbPool.Service._private.Endpoint;
using Compze.DbPool.Service._private.Instances;
using Compze.DbPool.ServiceClient._internal;
using Compze.DependencyInjection.Microsoft;
using Compze.Hosting;
using Compze.Hosting.AcrossMachines;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Tessaging.Endpoints;

namespace Compze.DbPool.Service;

///<summary>The DbPool service, running: it owns the SQL instances its <see cref="DbPoolServiceConfiguration"/> names, one of each engine, and<br/>
/// lends their databases to the DbPools of every machine that can reach it. A pool finds it through the registry server it runs, at<br/>
/// <see cref="RegistryServerListensAt"/>, whose port is the one address a pool is configured with.</summary>
///<remarks>It owns an instance by holding a lock there, on a connection of its own, so that no two services lend the same databases, on<br/>
/// whatever addresses they reach the instance. It keeps the reservations in memory: a service that starts retires every database of its<br/>
/// pool that it finds, never lending it again, and drops each once nothing is connected to it.</remarks>
public sealed class DbPoolService : IAsyncDisposable
{
   readonly EndpointRegistryServer _registryServer;
   readonly NetworkEndpointRegistry _registry;
   readonly OwnedSqlInstances _instances;
   readonly IEndpointHost _host;

   DbPoolService(DbPoolServiceConfiguration configuration)
   {
      _registryServer = EndpointRegistryServer.StartListeningAt(new IPEndPoint(IPAddress.Any, configuration.RegistryServerPort));
      _registry = NetworkEndpointRegistry.OpenOnServerAt(DbPoolServiceRegistry.Name, new IPEndPoint(configuration.ListenOn, _registryServer.ListensAt.Port));
      _instances = new OwnedSqlInstances(configuration);
      _host = EndpointHost.Production.Create(() => new MicrosoftContainerBuilder());
      _host.RegisterEndpoint(new DbPoolServiceEndpoint(_instances), new DbPoolServiceEnvironment(configuration.ListenOn, _registry));
   }

   ///<summary>Starts the service as <paramref name="configuration"/> says: its registry server, its endpoint, and its attempts to own each<br/>
   /// SQL instance, which go on in the background until it does.</summary>
   public static async Task<DbPoolService> StartAsync(DbPoolServiceConfiguration configuration)
   {
      var service = new DbPoolService(configuration.AssertValid());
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

   ///<summary>Where the service's registry server listens: on every address of this machine, at the configured port, or the one the<br/>
   /// operating system picked for port 0.</summary>
   public IPEndPoint RegistryServerListensAt => _registryServer.ListensAt;

   ///<summary>Completes when the service has stopped: when it is disposed, or when its endpoint stopped on a failure, which it then holds.</summary>
   public Task Stopped => _host.Stopped;

   ///<summary>Stops the service: its endpoint, its registry server, and its ownership of each instance, whose lock it releases. The<br/>
   /// reservations stay in the instances' tables, for the next service to own them to honour.</summary>
   public async ValueTask DisposeAsync()
   {
      await _host.DisposeAsync().caf();
      await _registry.DisposeAsync().caf();
      await _registryServer.DisposeAsync().caf();
      await _instances.DisposeAsync().caf();
   }
}
