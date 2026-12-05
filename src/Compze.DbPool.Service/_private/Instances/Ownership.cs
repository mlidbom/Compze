using System.Data.Common;
using System.Globalization;
using System.Text.RegularExpressions;
using Compze.DbPool._internal.Tasks;

namespace Compze.DbPool.Service._private.Instances;

///<summary>The service's ownership of a SQL instance, for as long as it holds the lock: the ownership connection, which holds the lock, and<br/>
/// the pools and databases of the ownership, which the service keeps in memory only. A new ownership knows nothing of an earlier one's<br/>
/// reservations: it resets each database of the pool it finds, and lends it again once empty.</summary>
sealed class Ownership : IAsyncDisposable
{
   readonly DbConnection _ownershipConnection;
   readonly string _poolName;
   readonly Dictionary<Guid, Pool> _pools = [];
   readonly Dictionary<long, PoolDatabase> _databases = [];
   long _lastDatabaseId;

   Ownership(DbConnection ownershipConnection, int epoch, string poolName)
   {
      _ownershipConnection = ownershipConnection;
      Epoch = epoch;
      _poolName = poolName;
   }

   ///<summary>The ownership the service has taken through <paramref name="ownershipConnection"/>, which holds the lock: it takes in, as needing<br/>
   /// a reset, each of <paramref name="namesOfTheInstancesDatabases"/> named as the pool's databases are, and gives the databases it creates<br/>
   /// ids after theirs.</summary>
   internal static Ownership TakenOver(DbConnection ownershipConnection, int epoch, string poolName, IReadOnlyList<string> namesOfTheInstancesDatabases)
   {
      var ownership = new Ownership(ownershipConnection, epoch, poolName);
      var namedAsThePoolsDatabasesAre = new Regex($"^{Regex.Escape(poolName)}_(?<id>[0-9]{{6,18}})$");
      foreach(var name in namesOfTheInstancesDatabases)
         if(namedAsThePoolsDatabasesAre.Match(name) is { Success: true } match)
            ownership.TakeIn(PoolDatabase.Found(long.Parse(match.Groups["id"].Value, CultureInfo.InvariantCulture), name));
      return ownership;
   }

   ///<summary>Which ownership of the instance by this service this is: it grows each time the service takes the lock, so that the outcome of<br/>
   /// work begun under an ownership that has ended is told apart, and ignored.</summary>
   internal int Epoch { get; }

   internal IEnumerable<PoolDatabase> Databases => _databases.Values;

   internal IEnumerable<Pool> Pools => _pools.Values;

   internal Pool? PoolWithId(Guid poolId) => _pools.GetValueOrDefault(poolId);

   internal PoolDatabase? DatabaseWithId(long id) => _databases.GetValueOrDefault(id);

   ///<summary>The database with the id <paramref name="id"/>, which the service owns: one it doesn't own is a bug.</summary>
   internal PoolDatabase TheDatabaseWithId(long id) => DatabaseWithId(id) ?? throw new InvalidOperationException($"The service owns no database with the id {id}.");

   internal PoolDatabase? DatabaseReservedFor(Guid poolId, string reservationName) => Databases.FirstOrDefault(it => it.IsReservedFor(poolId, reservationName));

   ///<summary>A ready database set up with <paramref name="schema"/>, the one reserved last, whose files and the server's caches are most likely<br/>
   /// warm.</summary>
   internal PoolDatabase? ReadyDatabaseSetUpWith(Schema schema) => ReadyDatabaseReservedLast(Databases.Where(it => it.SetUp.Schema.IsTheSameAs(schema)));

   ///<summary>A ready database, the one reserved last.</summary>
   internal PoolDatabase? ReadyDatabaseReservedLast() => ReadyDatabaseReservedLast(Databases);

   static PoolDatabase? ReadyDatabaseReservedLast(IEnumerable<PoolDatabase> databases) =>
      databases.Where(it => it.State == PoolDatabaseState.Ready).MaxBy(it => it.ReservedAt ?? DateTime.MinValue);

   ///<summary>The databases that count against the most the service may create: those in service, not retired.</summary>
   internal int NumberOfDatabasesInService => Databases.Count(it => it.IsInService);

   ///<summary>A database to create for the ownership, named with the pool name and an id after every one the ownership has known.</summary>
   internal PoolDatabase BeingCreated()
   {
      var id = _lastDatabaseId + 1;
      var database = PoolDatabase.BeingCreated(id, $"{_poolName}_{id.ToString("000000", CultureInfo.InvariantCulture)}");
      TakeIn(database);
      return database;
   }

   void TakeIn(PoolDatabase database)
   {
      _databases.Add(database.Id, database);
      _lastDatabaseId = Math.Max(_lastDatabaseId, database.Id);
   }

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
