using System.Data.Common;
using System.Text.RegularExpressions;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;

namespace Compze.DbPool.Service._private.Instances;

///<summary>The service's ownership of a SQL instance, for as long as it holds the lock: the ownership connection, the reservation table, and<br/>
/// what the table holds, which the service keeps as the table has it. Each change is written to the table first and kept after, so a write<br/>
/// that fails, which ends the ownership, leaves nothing kept that the table doesn't hold.</summary>
sealed class Ownership : IAsyncDisposable
{
   readonly DbConnection _ownershipConnection;
   readonly Dictionary<Guid, Pool> _pools;
   readonly Dictionary<long, PoolDatabase> _databases;

   Ownership(DbConnection ownershipConnection, ReservationTable table, int epoch, IEnumerable<Pool> pools, IEnumerable<PoolDatabase> databases)
   {
      _ownershipConnection = ownershipConnection;
      Table = table;
      Epoch = epoch;
      _pools = pools.ToDictionary(it => it.Id);
      _databases = databases.ToDictionary(it => it.Id);
   }

   ///<summary>Reads the table, retires every database it finds being prepared, whose reset or creation has an unknown outcome, and records<br/>
   /// as retired each database on the instance named as the pool's are that the table doesn't hold, as one a reset or creation that outlived<br/>
   /// an earlier ownership may have left: so that nothing is lent whose state the service doesn't know.</summary>
   internal static async Task<Ownership> TakenOverAsync(DbConnection ownershipConnection, ReservationTable table, int epoch, string poolName, IReadOnlyList<string> namesOfTheInstancesDatabasesStartingWithThePoolName)
   {
      var ownership = new Ownership(ownershipConnection, table, epoch, await table.PoolsAsync().caf(), await table.DatabasesAsync().caf());
      foreach(var beingPrepared in ownership.Databases.Where(it => it.State == PoolDatabaseState.Preparing).ToList())
         await ownership.UpdateAsync(beingPrepared.Retired()).caf();

      var namePattern = new Regex($"^{Regex.Escape(poolName)}_(?<id>[0-9]+)$");
      var known = ownership.Databases.Select(it => it.Name).ToHashSet(StringComparer.Ordinal);
      foreach(var match in namesOfTheInstancesDatabasesStartingWithThePoolName.Where(name => !known.Contains(name)).Select(name => namePattern.Match(name)).Where(it => it.Success))
         await ownership.InsertAsync(new PoolDatabase(long.Parse(match.Groups["id"].Value, System.Globalization.CultureInfo.InvariantCulture), match.Value, PoolDatabaseState.Retired, null, null, null, null)).caf();
      return ownership;
   }

   internal ReservationTable Table { get; }

   ///<summary>Which ownership of the instance by this service this is: it grows each time the service takes the lock, so that the outcome of<br/>
   /// work begun under an ownership that has ended is told apart, and ignored.</summary>
   internal int Epoch { get; }

   internal IEnumerable<PoolDatabase> Databases => _databases.Values;

   internal Pool? PoolWithId(Guid poolId) => _pools.GetValueOrDefault(poolId);

   internal PoolDatabase? DatabaseWithId(long id) => _databases.GetValueOrDefault(id);

   internal PoolDatabase? DatabaseReservedFor(Guid poolId, string reservationName) => Databases.FirstOrDefault(it => it.IsReservedFor(poolId, reservationName));

   ///<summary>A ready database, the one reserved last, whose files and the server's caches are most likely warm.</summary>
   internal PoolDatabase? ReadyDatabaseReservedLast() => Databases.Where(it => it.State == PoolDatabaseState.Ready).MaxBy(it => it.ReservedAt ?? DateTime.MinValue);

   ///<summary>The databases that count against the most the service may create: every one not retired.</summary>
   internal int NumberOfDatabasesNotRetired => Databases.Count(it => it.State != PoolDatabaseState.Retired);

   ///<summary>An id no database has had: names are never reused, since a borrower whose reservation ended may still hold an old one.</summary>
   internal long NextDatabaseId() => _databases.Count == 0 ? 1 : _databases.Keys.Max() + 1;

   internal async Task InsertAsync(Pool pool)
   {
      await Table.InsertAsync(pool).caf();
      _pools[pool.Id] = pool;
   }

   internal async Task DeleteAsync(Pool pool)
   {
      await Table.DeleteAsync(pool).caf();
      _pools.Remove(pool.Id);
   }

   internal IEnumerable<Pool> Pools => _pools.Values;

   internal async Task InsertAsync(PoolDatabase database)
   {
      await Table.InsertAsync(database).caf();
      _databases[database.Id] = database;
   }

   internal async Task UpdateAsync(PoolDatabase database)
   {
      await Table.UpdateAsync(database).caf();
      _databases[database.Id] = database;
   }

   internal async Task DeleteAsync(PoolDatabase database)
   {
      await Table.DeleteAsync(database).caf();
      _databases.Remove(database.Id);
   }

   ///<summary>Ends the ownership connection, and with it the lock.</summary>
   public async ValueTask DisposeAsync() => await _ownershipConnection.DisposeAsync().caf();
}
