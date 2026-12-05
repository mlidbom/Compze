using Compze.DbPool.Service._private.Engines;
using Compze.DbPool.ServiceClient._internal;
using Compze.DbPool.ServiceClient._internal.Protocol;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;

namespace Compze.DbPool.Service._private.Instances;

///<summary>The SQL instances a service owns, at most one of each <see cref="SqlEngine"/>, as its configuration names them: what answers each<br/>
/// request of a pool, at the instance of the engine the request names.</summary>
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

   ///<summary>The answer to <paramref name="request"/>, once the instance it names has served it, or refused it.</summary>
   internal async Task<AnswerOfTheDbPoolService> AnswerAsync(DbPoolServiceRequest request) => request switch
   {
      OpenPool open           => await OpenPoolAsync(open).caf(),
      ReserveDatabase reserve => await ReserveAsync(reserve).caf(),
      ReturnPool @return      => await ReturnAsync(@return).caf(),
      _                       => throw new ArgumentOutOfRangeException(nameof(request), request, "The DbPool service's protocol has three requests.")
   };

   Task<PoolOpened> OpenPoolAsync(OpenPool request) =>
      _byEngine.TryGetValue(request.Engine, out var instance) ? instance.OpenPoolAsync(request.PoolId, request.ReservationLength) : Task.FromResult(PoolOpened.Refused(NoInstanceOf(request.Engine)));

   Task<DatabaseReserved> ReserveAsync(ReserveDatabase request) =>
      _byEngine.TryGetValue(request.Engine, out var instance)
         ? instance.ReserveAsync(request.PoolId, request.ReservationName, Schema.Of(request.SchemaStatements))
         : Task.FromResult(DatabaseReserved.Refused(NoInstanceOf(request.Engine)));

   Task<PoolReturned> ReturnAsync(ReturnPool request) =>
      _byEngine.TryGetValue(request.Engine, out var instance) ? instance.ReturnAsync(request.PoolId) : Task.FromResult(PoolReturned.Refused(NoInstanceOf(request.Engine)));

   static string NoInstanceOf(SqlEngine engine) => $"The DbPool service owns no {engine} instance: its configuration names none.";

   public async ValueTask DisposeAsync() => await Task.WhenAll(_byEngine.Values.Select(it => it.DisposeAsync().AsTask())).caf();
}
