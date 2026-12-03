using System.Data.Common;
using System.Globalization;
using System.Text.RegularExpressions;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;

namespace Compze.DbPool.Service._private.Instances;

///<summary>The service's ownership of a SQL instance, for as long as it holds the lock: the ownership connection, which holds the lock, and<br/>
/// the pools and databases of the ownership, which the service keeps in memory only. A new ownership knows nothing of an earlier one's<br/>
/// reservations: it retires every database of the pool it finds, which it never lends again, and names the databases it creates with a<br/>
/// stamp of its own, so that no name an earlier ownership lent is ever lent again.</summary>
sealed class Ownership : IAsyncDisposable
{
   readonly DbConnection _ownershipConnection;
   readonly string _poolName;
   readonly string _stamp;
   readonly Dictionary<Guid, Pool> _pools = [];
   readonly Dictionary<long, PoolDatabase> _databases = [];
   long _lastDatabaseId;

   Ownership(DbConnection ownershipConnection, int epoch, string poolName, string stamp)
   {
      _ownershipConnection = ownershipConnection;
      Epoch = epoch;
      _poolName = poolName;
      _stamp = stamp;
   }

   ///<summary>The ownership the service has taken through <paramref name="ownershipConnection"/>, which holds the lock: it records as retired<br/>
   /// each of <paramref name="namesOfTheInstancesDatabases"/> named as the pool's databases are.</summary>
   internal static Ownership TakenOver(DbConnection ownershipConnection, int epoch, string poolName, IReadOnlyList<string> namesOfTheInstancesDatabases)
   {
      var namedAsThePoolsDatabasesAre = new Regex($"^{Regex.Escape(poolName)}_[0-9]{{12}}_[0-9]{{6}}$");
      var namesOfThePoolsDatabases = namesOfTheInstancesDatabases.Where(name => namedAsThePoolsDatabasesAre.IsMatch(name)).ToList();
      var ownership = new Ownership(ownershipConnection, epoch, poolName, StampNoneOf(namesOfThePoolsDatabases, poolName));
      foreach(var name in namesOfThePoolsDatabases) ownership.Add(PoolDatabase.FoundRetired(ownership.NextDatabaseId(), name));
      return ownership;
   }

   ///<summary>The stamp of the databases the ownership creates: when it was taken, in UTC to the second, a second later for each stamp that<br/>
   /// <paramref name="namesOfThePoolsDatabases"/> has already.</summary>
   static string StampNoneOf(IReadOnlyList<string> namesOfThePoolsDatabases, string poolName)
   {
      var takenAt = DateTime.UtcNow;
      while(true)
      {
         var stamp = takenAt.ToString("yyMMddHHmmss", CultureInfo.InvariantCulture);
         if(!namesOfThePoolsDatabases.Any(name => name.StartsWith($"{poolName}_{stamp}_", StringComparison.Ordinal))) return stamp;
         takenAt += TimeSpan.FromSeconds(1);
      }
   }

   ///<summary>Which ownership of the instance by this service this is: it grows each time the service takes the lock, so that the outcome of<br/>
   /// work begun under an ownership that has ended is told apart, and ignored.</summary>
   internal int Epoch { get; }

   internal IEnumerable<PoolDatabase> Databases => _databases.Values;

   internal IEnumerable<Pool> Pools => _pools.Values;

   internal Pool? PoolWithId(Guid poolId) => _pools.GetValueOrDefault(poolId);

   internal PoolDatabase? DatabaseWithId(long id) => _databases.GetValueOrDefault(id);

   internal PoolDatabase? DatabaseReservedFor(Guid poolId, string reservationName) => Databases.FirstOrDefault(it => it.IsReservedFor(poolId, reservationName));

   ///<summary>A ready database, the one reserved last, whose files and the server's caches are most likely warm.</summary>
   internal PoolDatabase? ReadyDatabaseReservedLast() => Databases.Where(it => it.State == PoolDatabaseState.Ready).MaxBy(it => it.ReservedAt ?? DateTime.MinValue);

   ///<summary>The databases that count against the most the service may create: those in service, not retired.</summary>
   internal int NumberOfDatabasesInService => Databases.Count(it => it.IsInService);

   ///<summary>A database to create for the ownership, named with the pool name, the ownership's stamp and an id no database of the ownership<br/>
   /// has had.</summary>
   internal PoolDatabase BeingCreated()
   {
      var id = NextDatabaseId();
      var database = PoolDatabase.BeingCreated(id, $"{_poolName}_{_stamp}_{id.ToString("000000", CultureInfo.InvariantCulture)}");
      Add(database);
      return database;
   }

   long NextDatabaseId() => ++_lastDatabaseId;

   void Add(PoolDatabase database) => _databases.Add(database.Id, database);

   internal void Update(PoolDatabase database) => _databases[database.Id] = database;

   ///<summary>Forgets a retired database once it has been dropped.</summary>
   internal void Forget(PoolDatabase dropped) => _databases.Remove(dropped.Id);

   internal void Add(Pool pool) => _pools.Add(pool.Id, pool);

   internal void Forget(Pool pool) => _pools.Remove(pool.Id);

   ///<summary>Throws if the ownership connection, and with it the lock, has ended.</summary>
   internal async Task AssertTheLockIsHeldAsync(CancellationToken cancellationToken)
   {
      using var command = _ownershipConnection.CreateCommand();
      command.CommandText = "SELECT 1";
      await command.ExecuteScalarAsync(cancellationToken).caf();
   }

   ///<summary>Ends the ownership connection, and with it the lock.</summary>
   public async ValueTask DisposeAsync() => await _ownershipConnection.DisposeAsync().caf();
}
