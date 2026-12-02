using System.Data.Common;
using MySqlConnector;

namespace Compze.Tests.Infrastructure.Sql;

public sealed partial class ServerDatabaseCommandBlocker
{
   sealed class MySql(string connectionString) : ServerLock
   {
      internal override MySqlConnection Holder { get; } = new(new MySqlConnectionStringBuilder(connectionString) { Pooling = false, AutoEnlist = false, AllowUserVariables = true }.ConnectionString);

      readonly string _lock = "compze-spec-" + Guid.NewGuid().ToString("N");
      internal override int SessionId(DbConnection connection) => ((MySqlConnection)connection).ServerThread;
      internal override string SqlToTakeTheLock => $"SELECT GET_LOCK('{_lock}', 0)";

      //Give back a lock acquired when the blocker is released before cancellation. DO contributes no result set.
      internal override string SqlToWaitForTheLock => $"DO RELEASE_LOCK(IF(GET_LOCK('{_lock}', -1) = 1, '{_lock}', NULL)); ";

      string SelectBlockedSession(int waiter) =>
         $"SELECT id FROM information_schema.processlist WHERE id = {waiter} AND state = 'User lock' AND LOCATE('{_lock}', info) > 0 AND IS_USED_LOCK('{_lock}') = CONNECTION_ID()";
      internal override string SqlCountingBlockedSessions(int waiter) => $"SELECT COUNT(*) FROM ({SelectBlockedSession(waiter)}) AS blocked";

      internal override async Task DisconnectAsync(int waiter)
      {
         //KILL takes a session id but does not permit a subquery. Select the proven waiter on the lock holder's
         //own session. An absent waiter gives NULL and cannot disconnect another session.
         await ScalarAsync(Holder, $"SET @compze_waiter = ({SelectBlockedSession(waiter)}); KILL CONNECTION @compze_waiter;").ConfigureAwait(false);
      }
   }
}
