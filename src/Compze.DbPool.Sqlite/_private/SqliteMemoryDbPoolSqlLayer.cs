using Compze.DbPool._internal;
using Compze.Internals.SystemCE.LinqCE;
using Compze.Threading.ResourceAccess;
using Microsoft.Data.Sqlite;

namespace Compze.DbPool.Sqlite._private;

///<summary>The <see cref="IDbPoolSqlLayer"/> of in-memory SQLite databases, each kept alive by a connection the layer holds open, and private<br/>
/// to the pool whose layer it is.</summary>
///<remarks>Its full type name names the file of the machine-wide state of its databases, and the databases' names don't hold it: renaming it, or<br/>
/// moving it to another namespace, would give a new state file over the same databases, which an old and a new DbPool on one machine<br/>
/// would then reserve with no exclusion. Raise <c>DbPoolMachineWideState.FormatVersion</c>, in Compze.DbPool, with any such change.</remarks>
sealed class SqliteMemoryDbPoolSqlLayer : IDbPoolSqlLayer
{
   readonly string _poolId = Guid.NewGuid().ToString();

   // Keep one connection open per database to prevent the in-memory database from disappearing when the last connection is closed
   readonly IThreadShared<IDictionary<string, SqliteConnection>> _keepInMemoryDatabaseAliveConnections =
      IThreadShared.New(new Dictionary<string, SqliteConnection>());

   ///<summary>Many more than a server's 100: an in-memory database costs memory only while a pool holds it, and is private to that pool, so<br/>
   /// nothing but the most databases a test suite holds at once calls for a limit. Compze's suite held 152 at once on a machine with 32 logical<br/>
   /// processors in November 2026, and 100 made its tests time out.</summary>
   public int MaximumNumberOfDatabases => 1000;

   public string ConnectionStringFor(DbPoolDatabase db)
   {
      return new SqliteConnectionStringBuilder
             {
                //In case the cleanup in dispose is not successful in getting rid of the database (say for instance some code somewhere is keeping a connection open, thus keeping the database alive across pool instances)
                //,we want a unique connection string so that we never get an existing in memory database for a new pool, breaking test isolation
                DataSource = $"{db.Name}_pool_id_{_poolId}",
                Mode = SqliteOpenMode.Memory,
                Cache = SqliteCacheMode.Shared
             }.ConnectionString;
   }

   public void EnsureDatabaseExistsAndIsEmpty(DbPoolDatabase db, CancellationToken cancellationToken) => ResetDatabase(db, cancellationToken);
   public void ResetDatabase(DbPoolDatabase db, CancellationToken cancellationToken) => _keepInMemoryDatabaseAliveConnections.Locked(cons =>
   {
      if(cons.TryGetValue(db.Name, out var oldConnection))
      {
         SqliteConnection.ClearPool(oldConnection);
         oldConnection.Dispose();
         cons.Remove(db.Name);
      }
      cons[db.Name] = CreateOpenConnectionThusCreatingANewInMemoryDatabase(db);
   }, cancellationToken);

   public void Dispose(IReadOnlyList<DbPoolDatabase> reservedDatabases)
   {
      _keepInMemoryDatabaseAliveConnections.Locked(keepAliveConnections =>
      {
         keepAliveConnections.Values.ForEach(connection =>
         {
            SqliteConnection.ClearPool(connection);
            connection.Dispose();
         });
         keepAliveConnections.Clear();
      });
   }

   SqliteConnection CreateOpenConnectionThusCreatingANewInMemoryDatabase(DbPoolDatabase db)
   {
      var connectionToNewInMemoryDatabase = new SqliteConnection(ConnectionStringFor(db));
      connectionToNewInMemoryDatabase.Open();
      return connectionToNewInMemoryDatabase;
   }
}
