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

   ///<summary>Empties the database: see <see cref="ExecuteInTheDatabaseAsync"/>.</summary>
   internal override Task ResetDatabaseAsync(string databaseName, CancellationToken cancellationToken) =>
      ExecuteInTheDatabaseAsync(databaseName, MsSqlDropAllObjects.AndSetReadCommittedSnapshotIsolationLevel, cancellationToken);

   ///<summary>Runs the statements as one batch, as a schema manager does: see <see cref="ExecuteInTheDatabaseAsync"/>.</summary>
   internal override Task SetUpAsync(string databaseName, IReadOnlyList<string> statements, CancellationToken cancellationToken) =>
      ExecuteInTheDatabaseAsync(databaseName, string.Join(Environment.NewLine, statements), cancellationToken);

   ///<summary>Runs <paramref name="sql"/> in the database on a connection to the master database, which goes into the database and back out,<br/>
   /// so that the pooled session leaves it as it goes back to the pool. One that fails on the way leaves the pool, with every idle session<br/>
   /// of the pool.</summary>
   async Task ExecuteInTheDatabaseAsync(string databaseName, string sql, CancellationToken cancellationToken)
   {
      var connection = (SqlConnection)NewConnectionToTheMasterDatabase();
      await using(connection.caf())
      {
         try
         {
            await ExecuteAsync(connection, string.Join(Environment.NewLine, $"USE [{databaseName}];", sql, "USE master;"), cancellationToken).caf();
         }
         catch
         {
            SqlConnection.ClearPool(connection);
            throw;
         }
      }
   }

   internal override async Task<bool> TryDropUnusedDatabaseAsync(string databaseName, CancellationToken cancellationToken)
   {
      if(await ScalarOnMasterAsync($"SELECT COUNT(*) FROM sys.dm_exec_sessions WHERE database_id = DB_ID('{databaseName}')", cancellationToken).caf() != 0) return false;
      await ExecuteOnMasterAsync($"DROP DATABASE IF EXISTS [{databaseName}]", cancellationToken).caf();
      return true;
   }

   protected override string SelectTheNameOfEveryDatabase => "SELECT name FROM sys.databases";
}
