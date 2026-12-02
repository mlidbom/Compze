using Compze.Sql.Common._internal;
using Compze.Underscore;
using Compze.Sql.MySql._internal;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Threading.ResourceAccess;
using MySqlConnector;

namespace Compze.DbPool.MySql._private;

sealed class MySqlDbPoolSqlLayer : IDbPoolSqlLayer
{
   public static IComponentRegistrar RegisterWith(IComponentRegistrar registrar) =>
      registrar.Register(Singleton.For<IDbPoolSqlLayer>()
                                  .DelegateToParentServiceLocatorWhenCloning()
                                  .CreatedBy(() => new MySqlDbPoolSqlLayer()));

   readonly IMySqlConnectionPool _masterConnectionPool;

   const string ConnectionStringConfigurationParameterName = "COMPOSABLE_MYSQL_DATABASE_POOL_MASTER_CONNECTIONSTRING";

   readonly IThreadShared<MySqlConnectionStringBuilder> _connectionStringBuilder;

   MySqlDbPoolSqlLayer()
   {
      var masterConnectionString = Environment.GetEnvironmentVariable(ConnectionStringConfigurationParameterName)
                                ?? "Server=localhost;Database=mysql;Uid=root;Pwd=Development!1;";

      _masterConnectionPool = IMySqlConnectionPool.CreateInstance(masterConnectionString);
      _connectionStringBuilder = IThreadShared.New(new MySqlConnectionStringBuilder(masterConnectionString));
   }

   public string ConnectionStringFor(DbPoolDatabase db)
      => _connectionStringBuilder.Locked(it => it._mutate(me =>
      {
         me.Database = db.Name;
         me.MinimumPoolSize = 1;
         me.MaximumPoolSize = 10;
         me.ConnectionLifeTime = 10;
      }).ConnectionString);

   public void EnsureDatabaseExistsAndIsEmpty(DbPoolDatabase db, CancellationToken cancellationToken) => ResetDatabase(db, cancellationToken);

   ///<summary>Clears the driver pools for the returned connection strings and the pools Compze opens with automatic enlistment disabled,<br/>
   /// including pools Compze registered for operations that commit on their own.</summary>
   public void Dispose(IReadOnlyList<DbPoolDatabase> reservedDatabases)
   {
      foreach(var database in reservedDatabases)
      {
         var connectionString = ConnectionStringFor(database);
         using var connection = new MySqlConnection(connectionString);
         MySqlConnection.ClearPool(connection);
         IMySqlConnectionPool.CreateInstance(connectionString).ClearPools();
      }
   }

   public void ResetDatabase(DbPoolDatabase db, CancellationToken cancellationToken)
   {
      IMySqlConnectionPool.CreateInstance(ConnectionStringFor(db)).ClearPools();
      //performance: with a test class per logical processor, this waits seconds for the server, which the suite then
      //   saturates with DDL: with InnoDB's defaults, a pool database's use, a test's CREATE TABLE statements and this
      //   drop, is about 440 syncs to disk. C-Test runs at most 8 classes at once per assembly in a run with MySql, and
      //   this then takes about 1 s; runners without that cap, such as Rider's, still wait seconds. Dropping the tables
      //   instead, as the other layers drop their objects, is no faster; emptying them and keeping them, with DELETE,
      //   gave 23 times the database uses a second, and was declined: it would complicate the DbPool and the tests. All
      //   measured in dev_docs/why-resets-take-seconds-on-mysql.md.
      _masterConnectionPool.ExecuteNonQuery($"""
                                             DROP DATABASE IF EXISTS {db.Name};
                                             CREATE DATABASE {db.Name};
                                             """, cancellationToken);
   }
}
