using System.Data.Common;
using Compze.Internals.Sql.Common._internal.ProcessLocks;
using Compze.Internals.Sql.Common.Commands;
using Compze.Internals.Sql.MicrosoftSql.Commands;
using Compze.Internals.Sql.MicrosoftSql.Connections;
using Compze.Internals.Sql.MicrosoftSql.Schema;
using Microsoft.Data.SqlClient;
using Holders = Compze.Internals.Sql.Common._internal.ProcessLocks.DatabaseProcessLockHolderSchemaStrings;

namespace Compze.Internals.Sql.MicrosoftSql._private;

///<summary>The process locks of a SQL Server database: each an application lock (<c>sp_getapplock</c>) owned by the session that takes it. An<br/>
/// application lock's resource is scoped to the database it is taken in, so the lock's name alone names it.</summary>
sealed class MsSqlDatabaseProcessLocks : DatabaseServerProcessLocks<SqlConnection, SqlConnectionStringBuilder>
{
   protected override bool IsCommandCancellation(Exception failure) => SqlExceptions.MsSql.IsCommandCancellation(failure);

   readonly MsSqlSqlLayerSchemaManager _schemaManager;

   internal MsSqlDatabaseProcessLocks(IMsSqlConnectionPool connectionPool, MsSqlSqlLayerSchemaManager schemaManager, TimeProvider clock)
      : base(connectionPool.SessionsThatHoldLocks(ApplicationNameOfTheSessionsThatHoldLocks), clock) => _schemaManager = schemaManager;

   internal static readonly string SchemaCreationSql =
      $"""

       IF NOT EXISTS(SELECT NAME FROM sys.tables WHERE name = '{Holders.TableName}')
           CREATE TABLE {Holders.TableName}
           (
               {Holders.LockName} nvarchar({Holders.LockNameLength}) NOT NULL CONSTRAINT PK_{Holders.TableName} PRIMARY KEY CLUSTERED,
               {Holders.Holder}   nvarchar({Holders.HolderLength})   NOT NULL
           );

       """;

   protected override void EnsureTheHolderTableExists() => _schemaManager.EnsureSchemaInitialized();

   protected override void SetUpTheTry(DbCommand command, string lockName)
   {
      command.CommandText = """
                            DECLARE @LockResult int;
                            EXEC @LockResult = sp_getapplock @Resource = @LockResource, @LockMode = 'Exclusive', @LockOwner = 'Session', @LockTimeout = 0;
                            SELECT CASE WHEN @LockResult >= 0 THEN 1 WHEN @LockResult = -1 THEN 0 ELSE @LockResult END;
                            """;
      AddParameter(command, "LockResource", ResourceOf(lockName));
   }

   protected override void SetUpTheRelease(DbCommand command, string lockName)
   {
      command.SetCommandText("EXEC sp_releaseapplock @Resource = @LockResource, @LockOwner = 'Session';");
      AddParameter(command, "LockResource", ResourceOf(lockName));
   }

   ///<remarks>APPLOCK_TEST answers 1 when the lock could be granted to this session now, and 0 when another session holds it. With the<br/>
   /// <c>Session</c> owner it needs no transaction, and it takes nothing.</remarks>
   protected override void SetUpTheTestOfWhetherHeld(DbCommand command, string lockName)
   {
      command.CommandText = "SELECT 1 - APPLOCK_TEST('public', @LockResource, 'Exclusive', 'Session')";
      AddParameter(command, "LockResource", ResourceOf(lockName));
   }

   protected override string RecordTheHolderSql =>
      $"""
       UPDATE {Holders.TableName} SET {Holders.Holder} = @{Holders.Holder} WHERE {Holders.LockName} = @{Holders.LockName};
       IF @@ROWCOUNT = 0
          INSERT INTO {Holders.TableName} ({Holders.LockName}, {Holders.Holder}) VALUES (@{Holders.LockName}, @{Holders.Holder});
       """;

   static string ResourceOf(string lockName) => $"Compze.DatabaseProcessLock:{lockName}";
}
