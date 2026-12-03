using Compze.Sql.Common._internal;
using Compze.Underscore;
using Compze.Sql.MySql._internal;
using Compze.Threading.ResourceAccess;
using MySqlConnector;

namespace Compze.DbPool.MySql._private;

///<summary>A MySQL server, reached through its master connection string, as a place to create pool databases in, empty them and drop<br/>
/// them, by their names.</summary>
sealed class MySqlInstance
{
   readonly IMySqlConnectionPool _masterConnectionPool;
   readonly IThreadShared<MySqlConnectionStringBuilder> _connectionStringBuilder;

   ///<summary>The server <paramref name="masterConnectionString"/> connects to, with a login that may create and drop databases.</summary>
   internal MySqlInstance(string masterConnectionString)
   {
      _masterConnectionPool = IMySqlConnectionPool.CreateInstance(masterConnectionString);
      _connectionStringBuilder = IThreadShared.New(new MySqlConnectionStringBuilder(masterConnectionString));
   }

   ///<summary>The connection string of the database <paramref name="databaseName"/>, with the pool settings every pool database's users get.</summary>
   internal string ConnectionStringFor(string databaseName)
      => _connectionStringBuilder.Locked(it => it._mutate(me =>
      {
         me.Database = databaseName;
         me.MinimumPoolSize = 1;
         me.MaximumPoolSize = 10;
         me.ConnectionLifeTime = 10;
      }).ConnectionString);

   ///<summary>Clears the driver pools for <paramref name="connectionString"/>, as <see cref="ConnectionStringFor"/> made it, and the pools<br/>
   /// Compze opens with automatic enlistment disabled, including pools Compze registered for operations that commit on their own.</summary>
   internal static void ClearDriverPools(string connectionString)
   {
      using var connection = new MySqlConnection(connectionString);
      MySqlConnection.ClearPool(connection);
      IMySqlConnectionPool.CreateInstance(connectionString).ClearPools();
   }

   ///<summary>Drops and creates the database, which also creates it when it doesn't exist.</summary>
   internal void ResetDatabase(string databaseName, CancellationToken cancellationToken)
   {
      IMySqlConnectionPool.CreateInstance(ConnectionStringFor(databaseName)).ClearPools();
      //performance: with a test class per logical processor, this waits seconds for the server, which the suite then
      //   saturates with DDL: with InnoDB's defaults, a pool database's use, a test's CREATE TABLE statements and this
      //   drop, is about 440 syncs to disk. C-Test runs at most 8 classes at once per assembly in a run with MySql, and
      //   this then takes about 1 s; runners without that cap, such as Rider's, still wait seconds. Dropping the tables
      //   instead, as the other layers drop their objects, is no faster; emptying them and keeping them, with DELETE,
      //   gave 23 times the database uses a second, and was declined: it would complicate the DbPool and the tests. All
      //   measured in dev_docs/why-resets-take-seconds-on-mysql.md.
      _masterConnectionPool.ExecuteNonQuery($"""
                                             DROP DATABASE IF EXISTS {databaseName};
                                             CREATE DATABASE {databaseName};
                                             """, cancellationToken);
   }
}
