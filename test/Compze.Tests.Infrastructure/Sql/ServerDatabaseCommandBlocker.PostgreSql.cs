using System.Data.Common;
using Npgsql;

namespace Compze.Tests.Infrastructure.Sql;

public sealed partial class ServerDatabaseCommandBlocker
{
   sealed class PostgreSql(string connectionString) : ServerLock
   {
      internal override NpgsqlConnection Holder { get; } = new(new NpgsqlConnectionStringBuilder(connectionString) { Pooling = false, Enlist = false }.ConnectionString);

      readonly string _lockKeySql = $"hashtextextended('compze-spec-{Guid.NewGuid():N}', 0)";
      internal override int SessionId(DbConnection connection) => ((NpgsqlConnection)connection).ProcessID;
      internal override string SqlToTakeTheLock => $"SELECT 1 FROM pg_advisory_lock({_lockKeySql})";

      //The waiting lock belongs to the command's transaction, including an implicit transaction.
      //DO returns no rows, so the endpoint still reads the original command's result.
      internal override string SqlToWaitForTheLock => $"DO $compze$ BEGIN PERFORM pg_advisory_xact_lock({_lockKeySql}); END $compze$; ";

      static string SelectBlockedSession(int waiter) => $"SELECT pid FROM pg_stat_activity WHERE pid = {waiter} AND pg_backend_pid() = ANY(pg_blocking_pids(pid))";
      internal override string SqlCountingBlockedSessions(int waiter) => $"SELECT COUNT(*) FROM ({SelectBlockedSession(waiter)}) AS blocked";

      internal override async Task DisconnectAsync(int waiter)
      {
         if(await ScalarAsync(Holder, $"SELECT pg_terminate_backend(pid) FROM ({SelectBlockedSession(waiter)}) AS blocked").ConfigureAwait(false) is not true)
            throw new InvalidOperationException("The fixture no longer blocks this PostgreSQL session.");
      }
   }
}
