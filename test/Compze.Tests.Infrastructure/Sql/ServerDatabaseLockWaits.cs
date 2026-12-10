using System.Data.Common;
using System.Globalization;
using Compze.DbPool;
using Microsoft.Data.SqlClient;
using MySqlConnector;
using Npgsql;

namespace Compze.Tests.Infrastructure.Sql;

///<summary>The sessions on a database that its server shows waiting for a lock: lets a specification act once the code it specifies<br/>
/// waits for a lock in the database, such as the lock of a taggregate another unit of work holds, whatever kind of lock the code takes.</summary>
public static class ServerDatabaseLockWaits
{
   static readonly TimeSpan PollingInterval = TimeSpan.FromMilliseconds(20);

   extension(IReservedDatabase @this)
   {
      ///<summary>Returns once the database server shows at least <paramref name="sessions"/> sessions on the database waiting for a lock.<br/>
      /// Throws a <see cref="TimeoutException"/>, saying how many it last showed, if it hasn't within <paramref name="patience"/>.</summary>
      public async Task AwaitSessionsWaitingForALockAsync(int sessions, TimeSpan patience)
      {
         await using var control = await @this.OpenASessionOfItsOwnAsync().ConfigureAwait(false);
         await using var count = control.CreateCommand();
         count.CommandText = SqlCountingTheSessionsWaitingForALock(control);
         using var deadline = new CancellationTokenSource(patience);
         var waiting = 0;
         try
         {
            while((waiting = Convert.ToInt32(await count.ExecuteScalarAsync(deadline.Token).ConfigureAwait(false), CultureInfo.InvariantCulture)) < sessions)
               await Task.Delay(PollingInterval, deadline.Token).ConfigureAwait(false);
         }
         catch(OperationCanceledException) when(deadline.IsCancellationRequested)
         {
            throw new TimeoutException($"After {patience}, the database server showed {waiting} sessions on the database waiting for a lock, not {sessions}.");
         }
      }
   }

   ///<remarks>MySQL lists a wait once for each lock that blocks it, the requests queued ahead of it included, so it counts the waiting<br/>
   /// transactions.</remarks>
   static string SqlCountingTheSessionsWaitingForALock(DbConnection control) => control switch
   {
      SqlConnection => "SELECT COUNT(*) FROM sys.dm_exec_requests WHERE database_id = DB_ID() AND wait_type LIKE 'LCK[_]M[_]%'",
      NpgsqlConnection => "SELECT COUNT(*) FROM pg_stat_activity WHERE datname = current_database() AND wait_event_type = 'Lock'",
      MySqlConnection => """
                         SELECT COUNT(DISTINCT waits.REQUESTING_ENGINE_TRANSACTION_ID)
                         FROM performance_schema.data_lock_waits waits
                         JOIN performance_schema.data_locks requested ON requested.ENGINE_LOCK_ID = waits.REQUESTING_ENGINE_LOCK_ID
                         WHERE requested.OBJECT_SCHEMA = DATABASE()
                         """,
      _ => throw new InvalidOperationException($"{control.GetType()} is no connection to a database server.")
   };
}
