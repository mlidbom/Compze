using System.Data.Common;
using Compze.DbPool.ServiceClient._internal;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Microsoft.Data.SqlClient;

namespace Compze.DbPool.Service._private.Engines;

///<summary>A SQL Server instance the service lends databases on. Its lock is an application lock in <c>master</c>, owned by the session, and its<br/>
/// reservation table is in a database named after the pool.</summary>
sealed class ServedMsSqlInstance : ServedSqlInstance
{
   internal ServedMsSqlInstance(string masterConnectionString) : base(masterConnectionString) {}

   internal override SqlEngine Engine => SqlEngine.MicrosoftSql;

   internal override string Description => $"SQL Server at {new SqlConnectionStringBuilder(MasterConnectionString).DataSource}";

   internal override DbConnection NewOwnershipConnection(string lockName) =>
      new SqlConnection(new SqlConnectionStringBuilder(MasterConnectionString) { Pooling = false, InitialCatalog = "master", ApplicationName = lockName }.ConnectionString);

   protected override DbConnection NewUnpooledConnection(string? databaseName) =>
      new SqlConnection(new SqlConnectionStringBuilder(MasterConnectionString) { Pooling = false, InitialCatalog = databaseName ?? "master", ApplicationName = "Compze.DbPool.Service" }.ConnectionString);

   internal override string TryTakeTheLock(string lockName) => $"""
                                                                DECLARE @result int;
                                                                EXEC @result = sp_getapplock @Resource = '{lockName}', @LockMode = 'Exclusive', @LockOwner = 'Session', @LockTimeout = 0, @DbPrincipal = 'public';
                                                                SELECT CASE WHEN @result >= 0 THEN 1 ELSE 0 END;
                                                                """;

   internal override IReadOnlyList<string> CreateTheReservationTableIfMissing(string poolName) =>
   [
      $"IF DB_ID('{poolName}') IS NULL CREATE DATABASE [{poolName}]",
      $"IF OBJECT_ID('{Table(poolName, "pools")}') IS NULL CREATE TABLE {Table(poolName, "pools")} (id varchar(36) PRIMARY KEY, reservation_length_ms bigint NOT NULL, opened_at datetime2 NOT NULL)",
      $"IF OBJECT_ID('{Table(poolName, "databases")}') IS NULL CREATE TABLE {Table(poolName, "databases")} (id bigint PRIMARY KEY, name varchar(64) NOT NULL, state varchar(16) NOT NULL, pool_id varchar(36) NULL, reservation_name nvarchar(max) NULL, reserved_at datetime2 NULL, reserved_until datetime2 NULL)"
   ];

   internal override string Table(string poolName, string table) => $"[{poolName}].dbo.[{table}]";

   internal override string SelectTheServersUtcNow => "SELECT SYSUTCDATETIME()";

   ///<summary>With a pool of ten connections, as the databases on PostgreSQL and MySQL have: a test that exhausts the pool exhausts it on all three.</summary>
   internal override string ConnectionStringFor(string databaseName) =>
      new SqlConnectionStringBuilder(MasterConnectionString) { InitialCatalog = databaseName, MaxPoolSize = 10 }.ConnectionString;

   internal override async Task CreateEmptyDatabaseAsync(string databaseName, CancellationToken cancellationToken)
   {
      if(await ScalarOnMasterAsync($"SELECT COUNT(*) FROM sys.databases WHERE name = '{databaseName}'", cancellationToken).caf() != 0)
         await ResetDatabaseAsync(databaseName, cancellationToken).caf();
      else
         await ExecuteAsync(null, $"""
                                   CREATE DATABASE [{databaseName}]
                                   ALTER DATABASE [{databaseName}] SET RECOVERY SIMPLE;
                                   ALTER DATABASE [{databaseName}] SET READ_COMMITTED_SNAPSHOT ON
                                   """, cancellationToken).caf();
   }

   internal override async Task ResetDatabaseAsync(string databaseName, CancellationToken cancellationToken) =>
      await ExecuteAsync(databaseName, MsSqlDropAllObjects.AndSetReadCommittedSnapshotIsolationLevel, cancellationToken).caf();

   internal override async Task<bool> TryDropUnusedDatabaseAsync(string databaseName, CancellationToken cancellationToken)
   {
      if(await ScalarOnMasterAsync($"SELECT COUNT(*) FROM sys.dm_exec_sessions WHERE database_id = DB_ID('{databaseName}')", cancellationToken).caf() != 0) return false;
      await ExecuteAsync(null, $"DROP DATABASE IF EXISTS [{databaseName}]", cancellationToken).caf();
      return true;
   }

   protected override string SelectTheNameOfEveryDatabase => "SELECT name FROM sys.databases";
}
