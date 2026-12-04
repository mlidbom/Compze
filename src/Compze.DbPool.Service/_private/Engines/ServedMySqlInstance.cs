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
   ///<remarks>With InnoDB's defaults, a database's use, its CREATE TABLE statements and this drop, is about 440 syncs to disk, and a suite<br/>
   /// with a test class per logical processor saturates the server with it: measured in<br/>
   /// src/Compze.DbPool.MySql/dev_docs/why-resets-take-seconds-on-mysql.md. So a database set up with a pool's schema is emptied<br/>
   /// instead, keeping its tables (<see cref="ServedSqlInstance.EmptyAsync"/>), and this runs only for a database lent empty, or one whose<br/>
   /// tables its borrower changed.</remarks>
   internal override async Task ResetDatabaseAsync(string databaseName, CancellationToken cancellationToken) =>
      await ExecuteOnMasterAsync($"""
                                DROP DATABASE IF EXISTS {databaseName};
                                CREATE DATABASE {databaseName};
                                """, cancellationToken).caf();

   ///<summary>On a connection to the database of its own.</summary>
   protected override async Task InTheDatabaseAsync(string databaseName, Func<DbConnection, Task> work, CancellationToken cancellationToken)
   {
#pragma warning disable CA2000 // Disposed through what caf() wraps it in, as the awaits of this program are made.
      var connection = NewUnpooledConnectionTo(databaseName);
#pragma warning restore CA2000
      await using(connection.caf())
      {
         await connection.OpenAsync(cancellationToken).caf();
         await work(connection).caf();
      }
   }

   protected override IReadOnlyList<string> QueriesSelectingTheCatalog { get; } =
   [
      "SELECT 'table', TABLE_NAME, TABLE_TYPE FROM information_schema.TABLES WHERE TABLE_SCHEMA = DATABASE()",
      "SELECT 'column', TABLE_NAME, COLUMN_NAME, COLUMN_TYPE, IS_NULLABLE, COLUMN_DEFAULT, EXTRA FROM information_schema.COLUMNS WHERE TABLE_SCHEMA = DATABASE()",
      "SELECT 'index', TABLE_NAME, INDEX_NAME, SEQ_IN_INDEX, COLUMN_NAME, NON_UNIQUE FROM information_schema.STATISTICS WHERE TABLE_SCHEMA = DATABASE()",
      "SELECT 'constraint', TABLE_NAME, CONSTRAINT_NAME, CONSTRAINT_TYPE FROM information_schema.TABLE_CONSTRAINTS WHERE TABLE_SCHEMA = DATABASE()",
      "SELECT 'routine', ROUTINE_NAME, ROUTINE_TYPE FROM information_schema.ROUTINES WHERE ROUTINE_SCHEMA = DATABASE()",
      "SELECT 'trigger', TRIGGER_NAME FROM information_schema.TRIGGERS WHERE TRIGGER_SCHEMA = DATABASE()"
   ];

   protected override string SelectTheTables => "SELECT CONCAT('`', TABLE_NAME, '`') FROM information_schema.TABLES WHERE TABLE_SCHEMA = DATABASE() AND TABLE_TYPE = 'BASE TABLE'";

   protected override string SelectTheForeignKeys =>
      "SELECT CONCAT('`', TABLE_NAME, '`'), CONCAT('`', REFERENCED_TABLE_NAME, '`') FROM information_schema.REFERENTIAL_CONSTRAINTS WHERE CONSTRAINT_SCHEMA = DATABASE()";

   ///<summary>With the foreign keys unchecked meanwhile: InnoDB checks a reference as it deletes each row, so a table that references itself,<br/>
   /// as the tevent store's does, would refuse to delete a row another of its rows references.</summary>
   protected override IReadOnlyList<string> StatementsDeletingEveryRowOf(IReadOnlyList<string> tables) =>
      ["SET FOREIGN_KEY_CHECKS = 0", ..base.StatementsDeletingEveryRowOf(tables), "SET FOREIGN_KEY_CHECKS = 1"];

   ///<summary>None: the tables' counters go on from where they were. Restarting them with <c>ALTER TABLE … AUTO_INCREMENT</c> is DDL, which<br/>
   /// cost 17 more disk syncs for each use of a database of four counters, most of what emptying saves: measured in<br/>
   /// src/Compze.DbPool/dev_docs/TODO/lending-databases-with-their-schemas.md.</summary>
   protected override IReadOnlyList<string> StatementsRestartingTheRowNumbers => [];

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
