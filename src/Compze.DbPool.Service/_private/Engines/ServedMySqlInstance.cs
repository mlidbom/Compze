using System.Data.Common;
using Compze.DbPool.ServiceClient._internal;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using MySqlConnector;

namespace Compze.DbPool.Service._private.Engines;

///<summary>A MySQL instance the service lends databases on. Its lock is a named lock, <c>GET_LOCK</c>.</summary>
sealed class ServedMySqlInstance : ServedSqlInstance
{
   internal ServedMySqlInstance(string masterConnectionString) : base(masterConnectionString) {}

   internal override SqlEngine Engine => SqlEngine.MySql;

   internal override string Description => new MySqlConnectionStringBuilder(MasterConnectionString) is var builder ? $"MySQL at {builder.Server}:{builder.Port}" : "";

   internal override DbConnection NewOwnershipConnection(string lockName) =>
      new MySqlConnection(new MySqlConnectionStringBuilder(MasterConnectionString) { Pooling = false, Keepalive = 5, ApplicationName = NameOfTheOwnershipConnection(lockName) }.ConnectionString);

   ///<summary>The driver resets a pooled session as it is taken from the pool again: session variables, such as the lock wait timeout a drop<br/>
   /// sets, last no longer than the statements that set them.</summary>
   protected override DbConnection NewConnectionToTheMasterDatabase() =>
      new MySqlConnection(new MySqlConnectionStringBuilder(MasterConnectionString) { Pooling = true, ConnectionReset = true, ApplicationName = ApplicationNameOfTheServicesConnections }.ConnectionString);

   protected override string SqlThatTriesToTakeTheLock(string lockName) => $"SELECT COALESCE(GET_LOCK('{lockName}', 0), 0)";

   ///<summary>The connection's name is the <c>program_name</c> attribute the driver sends as it connects, which the performance schema keeps.</summary>
   protected override string SqlThatSelectsTheSessionHoldingTheLock(string lockName) => $"""
                                                                                SELECT (SELECT attributes.ATTR_VALUE FROM performance_schema.session_connect_attrs attributes
                                                                                        WHERE attributes.PROCESSLIST_ID = processes.ID AND attributes.ATTR_NAME = 'program_name'),
                                                                                       processes.HOST
                                                                                FROM information_schema.PROCESSLIST processes
                                                                                WHERE processes.ID = IS_USED_LOCK('{lockName}')
                                                                                """;

   internal override string ConnectionStringFor(string databaseName) =>
      new MySqlConnectionStringBuilder(MasterConnectionString) { Database = databaseName, MinimumPoolSize = 1, ConnectionLifeTime = 10 }.ConnectionString;

   internal override async Task CreateEmptyDatabaseAsync(string databaseName, CancellationToken cancellationToken) => await ResetDatabaseAsync(databaseName, cancellationToken).caf();

   ///<summary>Drops and creates the database, which also creates it when it doesn't exist.</summary>
   internal override async Task ResetDatabaseAsync(string databaseName, CancellationToken cancellationToken) =>
      //performance: with a test class per logical processor, this waits seconds for the server, which the suite then saturates with
      //   DDL: with InnoDB's defaults, a pool database's use, a test's CREATE TABLE statements and this drop, is about 440 syncs to
      //   disk. Dropping the tables instead, as the other engines drop their objects, is no faster; emptying them and keeping them, with
      //   DELETE, gave 23 times the database uses a second, and was declined: it would complicate the DbPool and the tests. All measured
      //   in src/Compze.DbPool.MySql/dev_docs/why-resets-take-seconds-on-mysql.md, when the test processes reset their databases.
      await ExecuteOnMasterAsync($"""
                                DROP DATABASE IF EXISTS {databaseName};
                                CREATE DATABASE {databaseName};
                                """, cancellationToken).caf();

   ///<summary>Runs each script as a command of its own, on a connection to the database of its own.</summary>
   internal override async Task SetUpAsync(string databaseName, IReadOnlyList<string> statements, CancellationToken cancellationToken)
   {
#pragma warning disable CA2000 // Disposed through what caf() wraps it in, as the awaits of this program are made.
      var connection = NewUnpooledConnectionTo(databaseName);
#pragma warning restore CA2000
      await using(connection.caf()) await ExecuteEachAsync(connection, statements, cancellationToken).caf();
   }

   ///<summary>A new connection to <paramref name="databaseName"/> that no driver pool shares: a pooled one would stay in the database idle,<br/>
   /// which keeps the service from dropping it once it is retired.</summary>
   DbConnection NewUnpooledConnectionTo(string databaseName) =>
      new MySqlConnection(new MySqlConnectionStringBuilder(MasterConnectionString) { Pooling = false, Database = databaseName, ApplicationName = ApplicationNameOfTheServicesConnections }.ConnectionString);

   ///<summary>Drops the database unless a connection to it is open. The drop waits for no lock longer than a few seconds: a connection opened<br/>
   /// since the count may hold one, and the drop is tried again later.</summary>
   internal override async Task<bool> TryDropUnusedDatabaseAsync(string databaseName, CancellationToken cancellationToken)
   {
      if(await ScalarOnMasterAsync($"SELECT COUNT(*) FROM information_schema.PROCESSLIST WHERE DB = '{databaseName}'", cancellationToken).caf() != 0) return false;
      await ExecuteOnMasterAsync($"SET SESSION lock_wait_timeout = 5; DROP DATABASE IF EXISTS {databaseName};", cancellationToken).caf();
      return true;
   }

   protected override string SelectTheNameOfEveryDatabase => "SELECT SCHEMA_NAME FROM information_schema.SCHEMATA";
}
