using System.Data.Common;
using Compze.DbPool;
using Microsoft.Data.SqlClient;

namespace Compze.Tests.Infrastructure.Sql;

public sealed partial class ServerDatabaseCommandBlocker
{
   sealed class SqlServer(SqlConnection holder, IReservedDatabase database) : ServerLock
   {
      ///<summary>The lock of a session of its own on <paramref name="database"/>, which it opens.</summary>
      internal static async Task<ServerLock> OpenedOnAsync(IReservedDatabase<SqlConnection> database) =>
         new SqlServer((SqlConnection)await database.OpenASessionOfItsOwnAsync().ConfigureAwait(false), database);

      internal override SqlConnection Holder { get; } = holder;

      readonly IReservedDatabase _database = database;
      readonly string _table = "##CompzeWait" + Guid.NewGuid().ToString("N");
      internal override int SessionId(DbConnection connection) => ((SqlConnection)connection).ServerProcessId;

      internal override string SqlToTakeTheLock =>
         $"CREATE TABLE {_table} (Value int); INSERT INTO {_table} VALUES (1); BEGIN TRANSACTION; UPDATE {_table} SET Value = 2; SELECT 1;";

      internal override string SqlToWaitForTheLock => $"DECLARE @compzeWait int; SELECT @compzeWait = Value FROM {_table} WITH (READCOMMITTEDLOCK); ";

      string SelectBlockedSession(int waiter) => $"SELECT session_id FROM sys.dm_exec_requests WHERE session_id = {waiter} AND blocking_session_id = {SessionId(Holder)}";
      internal override string SqlCountingBlockedSessions(int waiter) => $"SELECT COUNT(*) FROM ({SelectBlockedSession(waiter)}) AS blocked";

      internal override async Task DisconnectAsync(int waiter)
      {
         //SQL Server prohibits KILL in the transaction holding the table lock.
         await using var control = await _database.OpenASessionOfItsOwnAsync().ConfigureAwait(false);
         await ScalarAsync(control, $"IF EXISTS ({SelectBlockedSession(waiter)}) KILL {waiter}; ELSE THROW 50000, 'The fixture no longer blocks this session.', 1;").ConfigureAwait(false);
      }
   }
}
