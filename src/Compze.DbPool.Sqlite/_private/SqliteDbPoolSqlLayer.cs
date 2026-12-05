using Compze.DbPool._internal;
using Compze.Internals.SystemCE;
using Compze.Internals.SystemCE.IOCE;
using Compze.Internals.SystemCE.LinqCE;
using Microsoft.Data.Sqlite;

namespace Compze.DbPool.Sqlite._private;

///<summary>The <see cref="IDbPoolSqlLayer"/> of SQLite databases in files: one file for each, in the folder<br/>
/// <c>COMPOSABLE_SQLITE_DATABASE_POOL_BASE_DIRECTORY</c> names, else in <c>CompzeDbPool/Sqlite</c> in the temporary folder.</summary>
///<remarks>Its full type name names the file of the machine-wide state of its databases, and the databases' names don't hold it: renaming it, or<br/>
/// moving it to another namespace, would give a new state file over the same databases, which an old and a new DbPool on one machine<br/>
/// would then reserve with no exclusion. Raise <c>DbPoolMachineWideState.FormatVersion</c>, in Compze.DbPool, with any such change.</remarks>
sealed class SqliteDbPoolSqlLayer : IDbPoolSqlLayer
{
   readonly DirectoryInfo _baseDirectory;

   // Without a unique name we can end up with another test re-creating a deleted database,
   // causing very odd behavior in tests that should just have exploded with the message that
   // their database is gone due to premature disposing of the pool. Yes, this really happened.
   readonly string _poolId = Guid.NewGuid().ToString();

   const string DbDirectoryEnvironmentVariableName = "COMPOSABLE_SQLITE_DATABASE_POOL_BASE_DIRECTORY";

   internal SqliteDbPoolSqlLayer()
   {
      _baseDirectory = new DirectoryInfo(
         Environment.GetEnvironmentVariable(DbDirectoryEnvironmentVariableName)
      ?? Path.Combine(Path.GetTempPath(), "CompzeDbPool", "Sqlite"));

      _baseDirectory.Create();
   }

   public string ConnectionStringFor(DbPoolDatabase db)
   {
      var dbFile = FileInfoFor(db);
      return new SqliteConnectionStringBuilder
             {
                DataSource = dbFile.FullName,
                Mode = SqliteOpenMode.ReadWriteCreate
             }.ConnectionString;
   }

   public void EnsureDatabaseExistsAndIsEmpty(DbPoolDatabase db, CancellationToken cancellationToken) => ResetDatabase(db, cancellationToken);

   public void ResetDatabase(DbPoolDatabase db, CancellationToken cancellationToken)
   {
      Delete(db, cancellationToken);
      using var dbCreatingConnection = new SqliteConnection(ConnectionStringFor(db));
      dbCreatingConnection.Open();
   }

   FileInfo FileInfoFor(DbPoolDatabase db) => _baseDirectory.File($"{db.Name}_{_poolId}.db");

   // Deletes the database file together with the WAL sidecar files. A leftover -wal/-shm from a deleted database
   // would otherwise be recovered into the next database created with the same name, resurrecting stale data.
   // FileInfo.Delete() is a no-op when the file is absent, so deleting sidecars that were never created is safe.
   void DeleteDatabaseFiles(DbPoolDatabase db)
   {
      var databaseFile = FileInfoFor(db);
      databaseFile.Delete();
      _baseDirectory.File($"{databaseFile.Name}-wal").Delete();
      _baseDirectory.File($"{databaseFile.Name}-shm").Delete();
   }

   public void Dispose(IReadOnlyList<DbPoolDatabase> reservedDatabases) => reservedDatabases.ForEach(db => Delete(db, CancellationToken.None));

   void Delete(DbPoolDatabase db, CancellationToken cancellationToken)
   {
      // Sqlite sometimes takes a moment to release the files, so we retry in a loop for a maximum of 10 seconds
      var startTime = DateTime.UtcNow;
      while(true)
      {
         cancellationToken.ThrowIfCancellationRequested();
         try
         {
            using var connection = new SqliteConnection(ConnectionStringFor(db));
            SqliteConnection.ClearPool(connection);
            DeleteDatabaseFiles(db);
            return;
         }
         catch(Exception ex)
         {
            if(DateTime.UtcNow - startTime > 10.Seconds())
            {
               throw new Exception($"Failed to clean up database {FileInfoFor(db).FullName}", ex);
            }

            cancellationToken.WaitHandle.WaitOne(TimeSpan.FromMilliseconds(10));
         }
      }
   }

}
