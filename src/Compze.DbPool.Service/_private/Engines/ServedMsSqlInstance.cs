using System.Data.Common;
using Compze.DbPool.ServiceClient._internal;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Microsoft.Data.SqlClient;

namespace Compze.DbPool.Service._private.Engines;

///<summary>A SQL Server instance the service lends databases on. Its lock is an application lock in <c>master</c>, owned by the session.</summary>
sealed class ServedMsSqlInstance : ServedSqlInstance
{
   internal ServedMsSqlInstance(string masterConnectionString) : base(masterConnectionString) {}

   internal override SqlEngine Engine => SqlEngine.MicrosoftSql;

   internal override string Description => $"SQL Server at {new SqlConnectionStringBuilder(MasterConnectionString).DataSource}";

   internal override DbConnection NewOwnershipConnection(string lockName) =>
      new SqlConnection(new SqlConnectionStringBuilder(MasterConnectionString) { Pooling = false, InitialCatalog = "master", ApplicationName = NameOfTheOwnershipConnection(lockName) }.ConnectionString);

   protected override DbConnection NewConnectionToTheMasterDatabase() =>
      new SqlConnection(new SqlConnectionStringBuilder(MasterConnectionString) { Pooling = true, InitialCatalog = "master", ApplicationName = ApplicationNameOfTheServicesConnections }.ConnectionString);

   protected override string SqlThatTriesToTakeTheLock(string lockName) => $"""
                                                                DECLARE @result int;
                                                                EXEC @result = sp_getapplock @Resource = '{lockName}', @LockMode = 'Exclusive', @LockOwner = 'Session', @LockTimeout = 0, @DbPrincipal = 'public';
                                                                SELECT CASE WHEN @result >= 0 THEN 1 ELSE 0 END;
                                                                """;

   ///<summary>An application lock shows its name only cut short and hashed, so the session is found by the name of its connection, among those<br/>
   /// that hold an application lock: the lock's name, followed by the machine and process of a service of this version, or alone for a<br/>
   /// service of version 0.1.0.</summary>
   protected override string SqlThatSelectsTheSessionHoldingTheLock(string lockName) => $"""
                                                                                SELECT sessions.program_name, sessions.host_name
                                                                                FROM sys.dm_exec_sessions sessions
                                                                                WHERE (sessions.program_name = '{lockName}' OR sessions.program_name LIKE '{lockName} on %')
                                                                                  AND EXISTS (SELECT 1 FROM sys.dm_tran_locks locks
                                                                                              WHERE locks.request_session_id = sessions.session_id AND locks.resource_type = 'APPLICATION' AND locks.request_status = 'GRANT')
                                                                                """;

   ///<summary>With the driver's pool of up to 100 connections, as production code gets, and as the databases on PostgreSQL and MySQL have.</summary>
   internal override string ConnectionStringFor(string databaseName) =>
      new SqlConnectionStringBuilder(MasterConnectionString) { InitialCatalog = databaseName }.ConnectionString;

   internal override async Task CreateEmptyDatabaseAsync(string databaseName, CancellationToken cancellationToken)
   {
      if(await ScalarOnMasterAsync($"SELECT COUNT(*) FROM sys.databases WHERE name = '{databaseName}'", cancellationToken).caf() != 0)
         await ResetDatabaseAsync(databaseName, cancellationToken).caf();
      else
         await ExecuteOnMasterAsync($"""
                                   CREATE DATABASE [{databaseName}]
                                   ALTER DATABASE [{databaseName}] SET RECOVERY SIMPLE;
                                   ALTER DATABASE [{databaseName}] SET READ_COMMITTED_SNAPSHOT ON
                                   """, cancellationToken).caf();
   }

   ///<summary>Drops every object of the database: see <see cref="InTheDatabaseAsync"/>.</summary>
   internal override Task ResetDatabaseAsync(string databaseName, CancellationToken cancellationToken) =>
      InTheDatabaseAsync(databaseName, connection => ExecuteEachAsync(connection, [MsSqlDropAllObjects.AndSetReadCommittedSnapshotIsolationLevel], cancellationToken), cancellationToken);

   ///<summary>On a connection to the master database, which goes into the database and back out, so that the pooled session leaves it as it<br/>
   /// goes back to the pool: a login costs SQL Server about 200 ms of processor time. One that fails on the way leaves the pool, with every<br/>
   /// idle session of the pool.</summary>
   protected override async Task InTheDatabaseAsync(string databaseName, Func<DbConnection, Task> work, CancellationToken cancellationToken)
   {
      var connection = (SqlConnection)NewConnectionToTheMasterDatabase();
      await using(connection.caf())
      {
         try
         {
            await connection.OpenAsync(cancellationToken).caf();
            await ExecuteEachAsync(connection, [$"USE [{databaseName}];"], cancellationToken).caf();
            await work(connection).caf();
            await ExecuteEachAsync(connection, ["USE master;"], cancellationToken).caf();
         }
         catch
         {
            SqlConnection.ClearPool(connection);
            throw;
         }
      }
   }

   protected override IReadOnlyList<string> QueriesSelectingTheCatalog { get; } =
   [
      "SELECT 'object', SCHEMA_NAME(schema_id), name, type FROM sys.objects WHERE is_ms_shipped = 0",
      """
      SELECT 'column', SCHEMA_NAME(objects.schema_id), objects.name, columns.name, TYPE_NAME(columns.user_type_id), columns.max_length, columns.precision,
             columns.scale, columns.is_nullable, columns.is_identity
      FROM sys.columns columns JOIN sys.objects objects ON objects.object_id = columns.object_id WHERE objects.is_ms_shipped = 0
      """,
      """
      SELECT 'index', SCHEMA_NAME(objects.schema_id), objects.name, indexes.name, indexes.type, indexes.is_unique, index_columns.key_ordinal,
             COL_NAME(index_columns.object_id, index_columns.column_id)
      FROM sys.indexes indexes
      JOIN sys.objects objects ON objects.object_id = indexes.object_id
      JOIN sys.index_columns index_columns ON index_columns.object_id = indexes.object_id AND index_columns.index_id = indexes.index_id
      WHERE objects.is_ms_shipped = 0
      """
   ];

   protected override string SelectTheTables => "SELECT QUOTENAME(SCHEMA_NAME(schema_id)) + '.' + QUOTENAME(name) FROM sys.tables WHERE is_ms_shipped = 0";

   protected override string SelectTheForeignKeys => """
                                                     SELECT QUOTENAME(SCHEMA_NAME(referencing.schema_id)) + '.' + QUOTENAME(referencing.name),
                                                            QUOTENAME(SCHEMA_NAME(referenced.schema_id)) + '.' + QUOTENAME(referenced.name)
                                                     FROM sys.foreign_keys foreign_keys
                                                     JOIN sys.tables referencing ON referencing.object_id = foreign_keys.parent_object_id
                                                     JOIN sys.tables referenced ON referenced.object_id = foreign_keys.referenced_object_id
                                                     """;

   ///<summary>Reseeds each identity column that has given a row a number, so that the next row gets its seed. A table that never had a row<br/>
   /// gives the next its seed already, and a reseed would make that the seed less the increment.</summary>
   protected override IReadOnlyList<string> StatementsRestartingTheRowNumbers { get; } =
   [
      """
      DECLARE @reseeds nvarchar(max) = N'';
      SELECT @reseeds += N'DBCC CHECKIDENT (''' + REPLACE(QUOTENAME(SCHEMA_NAME(tables.schema_id)) + N'.' + QUOTENAME(tables.name), N'''', N'''''')
                         + N''', RESEED, ' + CAST(CAST(identity_columns.seed_value AS bigint) - CAST(identity_columns.increment_value AS bigint) AS nvarchar(30))
                         + N') WITH NO_INFOMSGS;'
      FROM sys.identity_columns identity_columns JOIN sys.tables tables ON tables.object_id = identity_columns.object_id
      WHERE identity_columns.last_value IS NOT NULL;
      EXEC sp_executesql @reseeds;
      """
   ];

   internal override async Task<bool> TryDropUnusedDatabaseAsync(string databaseName, CancellationToken cancellationToken)
   {
      if(await ScalarOnMasterAsync($"SELECT COUNT(*) FROM sys.dm_exec_sessions WHERE database_id = DB_ID('{databaseName}')", cancellationToken).caf() != 0) return false;
      await ExecuteOnMasterAsync($"DROP DATABASE IF EXISTS [{databaseName}]", cancellationToken).caf();
      return true;
   }

   protected override string SelectTheNameOfEveryDatabase => "SELECT name FROM sys.databases";
}
