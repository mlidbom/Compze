using System.Net;
using Compze.DbPool.Service._private.Instances;
using Compze.DbPool.Service._private.Listening;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;

namespace Compze.DbPool.Service._private;

///<summary>The DbPool service, running: it owns the SQL instances its <see cref="DbPoolServiceConfiguration"/> names, one of each engine, and<br/>
/// lends their databases to the DbPools of every machine that can reach it, at its <see cref="Address"/>, the one address a pool is<br/>
/// configured with.</summary>
///<remarks>It owns an instance by holding a lock there, on a connection of its own, so that no two services lend the same databases, on<br/>
/// whatever addresses they reach the instance. It keeps the reservations in memory: a service that starts resets each database of its pool<br/>
/// that it finds, and lends it again once empty, even one that a test still holds.</remarks>
sealed class DbPoolService : IAsyncDisposable
{
   readonly OwnedSqlInstances _instances;
   readonly DbPoolServiceListener _listener;
   readonly IPAddress _listenOn;

   DbPoolService(DbPoolServiceConfiguration configuration, OwnedSqlInstances instances)
   {
      _listenOn = configuration.ListenOn;
      _instances = instances;
      _listener = new DbPoolServiceListener(configuration.WhereItListens, _instances.AnswerAsync);
   }

   ///<summary>Starts the service as <paramref name="configuration"/> says: first its ownership of each SQL instance, then its listener. An<br/>
   /// instance it can't reach yet, as when its server hasn't started, it goes on trying to own in the background.</summary>
   ///<exception cref="AnotherServiceOwnsTheInstanceException">Another service owns one of the instances: a SQL instance has one service.</exception>
   internal static async Task<DbPoolService> StartAsync(DbPoolServiceConfiguration configuration)
   {
#pragma warning disable CA2000 // Disposed below when the start fails, and by the service it is handed to otherwise.
      var instances = new OwnedSqlInstances(configuration.AssertValid());
#pragma warning restore CA2000
      try
      {
         await instances.StartedAsync().caf();
         return new DbPoolService(configuration, instances);
      }
      catch
      {
         await instances.DisposeAsync().caf();
         throw;
      }
   }

   ///<summary>The address the pools reach the service at, which a test project's build property <c>CompzeDbPoolService</c> points them at: the<br/>
   /// configured <see cref="DbPoolServiceConfiguration.ListenOn"/>, and the port it listens at, the configured one, or the one the operating<br/>
   /// system picked for port 0.</summary>
   internal IPEndPoint Address => new(_listenOn, _listener.Port);

   ///<summary>Completes when the service has stopped taking requests: when it is disposed, or on a failure of its listener, which it then holds.</summary>
   internal Task Stopped => _listener.Stopped;

   ///<summary>Stops the service: it takes no more requests, refuses those still waiting, answers those it was answering, and gives up its<br/>
   /// ownership of each instance, whose lock it releases. The databases stay on the instances, for the next service to own them to reset<br/>
   /// and lend.</summary>
   public async ValueTask DisposeAsync()
   {
      await _listener.StopAcceptingAsync().caf();
      await _instances.DisposeAsync().caf();
      await _listener.DisposeAsync().caf();
   }
}
