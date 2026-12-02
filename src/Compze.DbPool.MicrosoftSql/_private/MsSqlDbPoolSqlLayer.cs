using Compze.Sql.Common._internal;
using Compze.Sql.MicrosoftSql._internal;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Microsoft.Data.SqlClient;

namespace Compze.DbPool.MicrosoftSql._private;

class MsSqlDbPoolSqlLayer : IDbPoolSqlLayer
{
   public static IComponentRegistrar RegisterWith(IComponentRegistrar registrar) =>
      registrar.Register(Singleton.For<IDbPoolSqlLayer>()
                                  .DelegateToParentServiceLocatorWhenCloning()
                                  .CreatedBy(() => new MsSqlDbPoolSqlLayer()));

   readonly string _masterConnectionString;
   readonly IMsSqlConnectionPool _masterConnectionPool;

   const string ConnectionStringConfigurationParameterName = "COMPOSABLE_MSSQL_DATABASE_POOL_MASTER_CONNECTIONSTRING";

   MsSqlDbPoolSqlLayer()
   {
      _masterConnectionString = Environment.GetEnvironmentVariable(ConnectionStringConfigurationParameterName)
                             ?? "Data Source=localhost;Initial Catalog=master;Integrated Security=True;TrustServerCertificate=True;";

      _masterConnectionPool = IMsSqlConnectionPool.CreateInstance(_masterConnectionString);
   }

   ///<summary>The connection string of <paramref name="db"/>, with a pool of ten connections, as the test databases of PostgreSQL and<br/>
   /// MySQL have: a test that exhausts the pool exhausts it on all three.</summary>
   public string ConnectionStringFor(DbPoolDatabase db)
      => new SqlConnectionStringBuilder(_masterConnectionString) { InitialCatalog = db.Name, MaxPoolSize = 10 }.ConnectionString;

   public void EnsureDatabaseExistsAndIsEmpty(DbPoolDatabase db, CancellationToken cancellationToken)
   {
      var databaseName = db.Name;
      var exists = (string?)_masterConnectionPool.ExecuteScalar($"select name from sysdatabases where name = '{databaseName}'", cancellationToken) == databaseName;
      if(exists)
      {
         ResetDatabase(db, cancellationToken);
      } else
      {
         _masterConnectionPool.ExecuteNonQuery($"""
                                                CREATE DATABASE [{databaseName}]
                                                ALTER DATABASE [{databaseName}] SET RECOVERY SIMPLE;
                                                ALTER DATABASE[{databaseName}] SET READ_COMMITTED_SNAPSHOT ON
                                                """, cancellationToken);
      }
   }

   ///<summary>Clears the driver pools for the returned connection strings,<br/>
   /// including pools Compze registered for operations that commit on their own.</summary>
   public void Dispose(IReadOnlyList<DbPoolDatabase> reservedDatabases)
   {
      foreach(var database in reservedDatabases)
         IMsSqlConnectionPool.CreateInstance(ConnectionStringFor(database)).ClearPools();
   }

   public void ResetDatabase(DbPoolDatabase db, CancellationToken cancellationToken)
   {
      var pool = IMsSqlConnectionPool.CreateInstance(ConnectionStringFor(db));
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
