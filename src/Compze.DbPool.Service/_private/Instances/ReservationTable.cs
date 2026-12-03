using System.Data.Common;
using System.Globalization;
using Compze.DbPool.Service._private.Engines;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;

namespace Compze.DbPool.Service._private.Instances;

///<summary>The reservation table of one pool name on one SQL instance: its pools and its databases, read and written through the ownership<br/>
/// connection, which holds the lock that makes this service its only writer. Each write commits on its own, before the service answers.</summary>
///<remarks>A write that fails, as when the ownership connection has ended, throws: the service then has lost the lock with the connection,<br/>
/// and knows nothing more of the table until it has taken the lock again and read it anew.</remarks>
sealed class ReservationTable
{
   readonly DbConnection _ownershipConnection;
   readonly ServedSqlInstance _instance;
   readonly string _pools;
   readonly string _databases;

   ReservationTable(DbConnection ownershipConnection, ServedSqlInstance instance, string poolName)
   {
      _ownershipConnection = ownershipConnection;
      _instance = instance;
      _pools = instance.Table(poolName, "pools");
      _databases = instance.Table(poolName, "databases");
   }

   ///<summary>The table of <paramref name="poolName"/>, created where it doesn't exist, through <paramref name="ownershipConnection"/>, which<br/>
   /// must hold the lock.</summary>
   internal static async Task<ReservationTable> CreatedIfMissingAsync(DbConnection ownershipConnection, ServedSqlInstance instance, string poolName)
   {
      var table = new ReservationTable(ownershipConnection, instance, poolName);
      foreach(var statement in instance.CreateTheReservationTableIfMissing(poolName)) await table.ExecuteAsync(statement).caf();
      return table;
   }

   internal async Task<DateTime> ServersUtcNowAsync()
   {
      using var command = Command(_instance.SelectTheServersUtcNow);
      return AsUtc((DateTime)(await command.ExecuteScalarAsync().caf())!);
   }

   internal async Task<IReadOnlyList<Pool>> PoolsAsync()
   {
      using var command = Command($"SELECT id, reservation_length_ms, opened_at FROM {_pools}");
      using var reader = await command.ExecuteReaderAsync().caf();
      var pools = new List<Pool>();
      while(await reader.ReadAsync().caf())
         pools.Add(new Pool(Guid.Parse(reader.GetString(0)), TimeSpan.FromMilliseconds(reader.GetInt64(1)), AsUtc(reader.GetDateTime(2))));
      return pools;
   }

   internal async Task<IReadOnlyList<PoolDatabase>> DatabasesAsync()
   {
      using var command = Command($"SELECT id, name, state, pool_id, reservation_name, reserved_at, reserved_until FROM {_databases}");
      using var reader = await command.ExecuteReaderAsync().caf();
      var databases = new List<PoolDatabase>();
      while(await reader.ReadAsync().caf()) databases.Add(await DatabaseInTheRowAsync().caf());
      return databases;

      async Task<PoolDatabase> DatabaseInTheRowAsync() => new(reader.GetInt64(0),
                                                              reader.GetString(1),
                                                              Enum.Parse<PoolDatabaseState>(reader.GetString(2)),
                                                              await reader.IsDBNullAsync(3).caf() ? null : Guid.Parse(reader.GetString(3)),
                                                              await reader.IsDBNullAsync(4).caf() ? null : reader.GetString(4),
                                                              await reader.IsDBNullAsync(5).caf() ? null : AsUtc(reader.GetDateTime(5)),
                                                              await reader.IsDBNullAsync(6).caf() ? null : AsUtc(reader.GetDateTime(6)));
   }

   internal async Task InsertAsync(Pool pool) =>
      await ExecuteAsync($"INSERT INTO {_pools} (id, reservation_length_ms, opened_at) VALUES (@id, @reservation_length_ms, @opened_at)",
                         ("id", pool.Id.ToString()),
                         ("reservation_length_ms", (long)pool.ReservationLength.TotalMilliseconds),
                         ("opened_at", pool.OpenedAt)).caf();

   internal async Task DeleteAsync(Pool pool) => await ExecuteAsync($"DELETE FROM {_pools} WHERE id = @id", ("id", pool.Id.ToString())).caf();

   internal async Task InsertAsync(PoolDatabase database) =>
      await ExecuteAsync($"INSERT INTO {_databases} (id, name, state, pool_id, reservation_name, reserved_at, reserved_until) VALUES (@id, @name, @state, @pool_id, @reservation_name, @reserved_at, @reserved_until)",
                         ColumnsOf(database)).caf();

   internal async Task UpdateAsync(PoolDatabase database) =>
      await ExecuteAsync($"UPDATE {_databases} SET name = @name, state = @state, pool_id = @pool_id, reservation_name = @reservation_name, reserved_at = @reserved_at, reserved_until = @reserved_until WHERE id = @id",
                         ColumnsOf(database)).caf();

   static (string Name, object? Value)[] ColumnsOf(PoolDatabase database) =>
   [
      ("id", database.Id),
      ("name", database.Name),
      ("state", database.State.ToString()),
      ("pool_id", database.PoolId?.ToString()),
      ("reservation_name", database.ReservationName),
      ("reserved_at", database.ReservedAt),
      ("reserved_until", database.ReservedUntil)
   ];

   ///<summary>Takes the lock named <paramref name="lockName"/> on <paramref name="ownershipConnection"/>'s session, unless another session<br/>
   /// holds it: returns whether it did.</summary>
   internal static async Task<bool> TryTakeTheLockAsync(DbConnection ownershipConnection, ServedSqlInstance instance, string lockName)
   {
      using var command = ownershipConnection.CreateCommand();
      command.CommandText = instance.TryTakeTheLock(lockName);
      return Convert.ToInt64(await command.ExecuteScalarAsync().caf(), CultureInfo.InvariantCulture) == 1;
   }

   async Task ExecuteAsync(string sql, params (string Name, object? Value)[] parameters)
   {
      using var command = Command(sql);
      foreach(var (name, value) in parameters)
      {
         var parameter = command.CreateParameter();
         parameter.ParameterName = $"@{name}";
         parameter.Value = value ?? DBNull.Value;
         command.Parameters.Add(parameter);
      }
      await command.ExecuteNonQueryAsync().caf();
   }

   DbCommand Command(string sql)
   {
      var command = _ownershipConnection.CreateCommand();
      command.CommandText = sql;
      return command;
   }

   ///<summary>A time the server wrote: MySQL and SQL Server keep no time zone, and the service writes only UTC.</summary>
   static DateTime AsUtc(DateTime time) => DateTime.SpecifyKind(time, DateTimeKind.Utc);
}
