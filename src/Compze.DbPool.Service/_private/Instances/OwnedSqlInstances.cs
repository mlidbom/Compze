using Compze.DbPool.Service._private.Engines;
using Compze.DbPool.ServiceClient._internal;
using Compze.DbPool.ServiceClient._internal.Protocol;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;

namespace Compze.DbPool.Service._private.Instances;

///<summary>The SQL instances a service owns, at most one of each <see cref="SqlEngine"/>, as its configuration names them: what the service's<br/>
/// endpoint hands each tommand of a pool to.</summary>
sealed class OwnedSqlInstances : IAsyncDisposable
{
   readonly IReadOnlyDictionary<SqlEngine, OwnedSqlInstance> _byEngine;

   internal OwnedSqlInstances(DbPoolServiceConfiguration configuration)
   {
      var served = new List<ServedSqlInstance>();
      if(configuration.PostgreSql is {} postgreSql) served.Add(new ServedPgSqlInstance(postgreSql));
      if(configuration.MySql is {} mySql) served.Add(new ServedMySqlInstance(mySql));
      if(configuration.MicrosoftSql is {} microsoftSql) served.Add(new ServedMsSqlInstance(microsoftSql));
      _byEngine = served.ToDictionary(it => it.Engine, it => new OwnedSqlInstance(it, configuration));
   }

   ///<summary>Completes once the service owns each instance, or has found it unreachable for now: see <see cref="OwnedSqlInstance.Started"/>.</summary>
   ///<exception cref="AnotherServiceOwnsTheInstanceException">Another service owns one of the instances.</exception>
   internal Task StartedAsync() => Task.WhenAll(_byEngine.Values.Select(it => it.Started));

   internal Task<PoolOpened> OpenPoolAsync(OpenPool tommand) =>
      _byEngine.TryGetValue(tommand.Engine, out var instance) ? instance.OpenPoolAsync(tommand.ReservationLength) : Task.FromResult(PoolOpened.Refused(NoInstanceOf(tommand.Engine)));

   internal Task<DatabaseReserved> ReserveAsync(ReserveDatabase tommand) => ReserveAsync(tommand.Engine, tommand.PoolId, tommand.ReservationName, Schema.None);

   internal Task<DatabaseReserved> ReserveAsync(ReserveDatabaseWithSchema tommand) => ReserveAsync(tommand.Engine, tommand.PoolId, tommand.ReservationName, Schema.Of(tommand.SchemaStatements));

   Task<DatabaseReserved> ReserveAsync(SqlEngine engine, Guid poolId, string reservationName, Schema schema) =>
      _byEngine.TryGetValue(engine, out var instance) ? instance.ReserveAsync(poolId, reservationName, schema) : Task.FromResult(DatabaseReserved.Refused(NoInstanceOf(engine)));

   internal Task<PoolReturned> ReturnAsync(ReturnPool tommand) =>
      _byEngine.TryGetValue(tommand.Engine, out var instance) ? instance.ReturnAsync(tommand.PoolId) : Task.FromResult(PoolReturned.Refused(NoInstanceOf(tommand.Engine)));

   static string NoInstanceOf(SqlEngine engine) => $"The DbPool service owns no {engine} instance: its configuration names none.";

   public async ValueTask DisposeAsync() => await Task.WhenAll(_byEngine.Values.Select(it => it.DisposeAsync().AsTask())).caf();
}
