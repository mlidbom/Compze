using Compze.Sql.Common._internal;
using Compze.Sql.MicrosoftSql._internal;
using Microsoft.Data.SqlClient;

namespace Compze.DbPool.MicrosoftSql._private;

///<summary>A SQL Server instance, reached through its master connection string, as a place to create pool databases in, empty them and<br/>
/// drop them, by their names.</summary>
sealed class MsSqlInstance
{
   readonly string _masterConnectionString;
   readonly IMsSqlConnectionPool _masterConnectionPool;

   ///<summary>The instance <paramref name="masterConnectionString"/> connects to, with a login that may create and drop databases.</summary>
   internal MsSqlInstance(string masterConnectionString)
   {
      _masterConnectionString = masterConnectionString;
      _masterConnectionPool = IMsSqlConnectionPool.CreateInstance(masterConnectionString);
   }

   ///<summary>The connection string of the database <paramref name="databaseName"/>, with a pool of ten connections, as the test databases of<br/>
   /// PostgreSQL and MySQL have: a test that exhausts the pool exhausts it on all three.</summary>
   internal string ConnectionStringFor(string databaseName)
      => new SqlConnectionStringBuilder(_masterConnectionString) { InitialCatalog = databaseName, MaxPoolSize = 10 }.ConnectionString;

   internal void EnsureDatabaseExistsAndIsEmpty(string databaseName, CancellationToken cancellationToken)
   {
      var exists = (string?)_masterConnectionPool.ExecuteScalar($"select name from sysdatabases where name = '{databaseName}'", cancellationToken) == databaseName;
      if(exists)
      {
         ResetDatabase(databaseName, cancellationToken);
      } else
      {
         _masterConnectionPool.ExecuteNonQuery($"""
                                                CREATE DATABASE [{databaseName}]
                                                ALTER DATABASE [{databaseName}] SET RECOVERY SIMPLE;
                                                ALTER DATABASE[{databaseName}] SET READ_COMMITTED_SNAPSHOT ON
                                                """, cancellationToken);
      }
   }

   ///<summary>Clears the driver pools for <paramref name="connectionString"/>, as <see cref="ConnectionStringFor"/> made it, including pools<br/>
   /// Compze registered for operations that commit on their own.</summary>
   internal static void ClearDriverPools(string connectionString) => IMsSqlConnectionPool.CreateInstance(connectionString).ClearPools();

   internal void ResetDatabase(string databaseName, CancellationToken cancellationToken)
   {
      var pool = IMsSqlConnectionPool.CreateInstance(ConnectionStringFor(databaseName));
      pool.ClearPools();
      try
      {
         pool.ExecuteNonQuery(MsSqlDatabaseHelpers.DropAllObjectsAndSetReadCommittedSnapshotIsolationLevel, cancellationToken);
      }
      catch
      {
         pool.ClearPools(); //The connection pool has cached the belief that this database does not exist. We must clear that.
         throw;
      }
   }
}
