using System.Data.Common;
using Compze.DbPool.ServiceClient._internal;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using MySqlConnector;

namespace Compze.DbPool.Service._private.Engines;

///<summary>A MySQL instance the service lends databases on. Its lock is a named lock, <c>GET_LOCK</c>.</summary>
sealed class ServedMySqlInstance : ServedSqlInstance
{
   internal ServedMySqlInstance(string masterConnectionString) : base(masterConnectionString) {}

   internal override int MaximumConcurrentDatabasePreparations { get; } = int.Parse(Environment.GetEnvironmentVariable("COMPZE_MEASURE_MYSQL_PREPARATIONS") ?? "4", System.Globalization.CultureInfo.InvariantCulture);

   internal override SqlEngine Engine => SqlEngine.MySql;

   internal override string Description => new MySqlConnectionStringBuilder(MasterConnectionString) is var builder ? $"MySQL at {builder.Server}:{builder.Port}" : "";

   internal override DbConnection NewOwnershipConnection(string lockName) =>
      new MySqlConnection(new MySqlConnectionStringBuilder(MasterConnectionString) { Pooling = false, Keepalive = 5, ApplicationName = NameOfTheOwnershipConnection(lockName) }.ConnectionString);

   protected override DbConnection NewUnpooledConnection(string? databaseName)
   {
      var builder = new MySqlConnectionStringBuilder(MasterConnectionString) { Pooling = false, ApplicationName = "Compze.DbPool.Service" };
      if(databaseName != null) builder.Database = databaseName;
      return new MySqlConnection(builder.ConnectionString);
   }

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
      await ExecuteAsync(null, $"""
                                DROP DATABASE IF EXISTS {databaseName};
                                CREATE DATABASE {databaseName};
                                """, cancellationToken).caf();

   ///<summary>Drops the database unless a connection to it is open. The drop waits for no lock longer than a few seconds: a connection opened<br/>
   /// since the count may hold one, and the drop is tried again later.</summary>
   internal override async Task<bool> TryDropUnusedDatabaseAsync(string databaseName, CancellationToken cancellationToken)
   {
      if(await ScalarOnMasterAsync($"SELECT COUNT(*) FROM information_schema.PROCESSLIST WHERE DB = '{databaseName}'", cancellationToken).caf() != 0) return false;
      await ExecuteAsync(null, $"SET SESSION lock_wait_timeout = 5; DROP DATABASE IF EXISTS {databaseName};", cancellationToken).caf();
      return true;
   }

   protected override string SelectTheNameOfEveryDatabase => "SELECT SCHEMA_NAME FROM information_schema.SCHEMATA";
}
