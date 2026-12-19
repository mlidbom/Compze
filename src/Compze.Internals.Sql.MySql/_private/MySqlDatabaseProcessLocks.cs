using System.Data.Common;
using Compze.Internals.Sql.Common._internal.ProcessLocks;
using Compze.Internals.Sql.Common.Commands;
using Compze.Internals.Sql.MySql.Connections;
using Compze.Internals.Sql.MySql.Schema;
using MySqlConnector;
using Holders = Compze.Internals.Sql.Common._internal.ProcessLocks.DatabaseProcessLockHolderSchemaStrings;

namespace Compze.Internals.Sql.MySql._private;

///<summary>The process locks of a MySQL database: each a named lock (<c>GET_LOCK</c>), owned by the session that takes it. MySQL's lock names are<br/>
/// server-wide and at most 64 characters long, so each is hashed from the database's name and the lock's.</summary>
sealed class MySqlDatabaseProcessLocks : DatabaseServerProcessLocks<MySqlConnection, MySqlConnectionStringBuilder>
{
   internal static readonly string SchemaCreationSql =
      $"""

        CREATE TABLE IF NOT EXISTS {Holders.TableName}
        (
            {Holders.LockName} VARCHAR({Holders.LockNameLength}) NOT NULL,
            {Holders.Holder}   VARCHAR({Holders.HolderLength})   NOT NULL,

            PRIMARY KEY ( {Holders.LockName} )
        )
        ENGINE = InnoDB
        DEFAULT CHARACTER SET = utf8mb4;

       """;

   readonly MySqlSqlLayerSchemaManager _schemaManager;

   internal MySqlDatabaseProcessLocks(IMySqlConnectionPool connectionPool, MySqlSqlLayerSchemaManager schemaManager, TimeProvider clock)
      : base(connectionPool.SessionsThatHoldLocks(ApplicationNameOfTheSessionsThatHoldLocks), clock) => _schemaManager = schemaManager;

   protected override void EnsureTheHolderTableExists() => _schemaManager.EnsureSchemaInitialized();

   ///<remarks>GET_LOCK answers 1 when it took the lock and 0 when another session holds it: NULL, for an error, fails the take.</remarks>
   protected override void SetUpTheTry(DbCommand command, string lockName)
   {
      command.CommandText = "SELECT GET_LOCK(@LockName, 0)";
      AddParameter(command, "LockName", NameOf(command, lockName));
   }

   protected override void SetUpTheRelease(DbCommand command, string lockName)
   {
      //review: If cancelling the keepalive with its private release token raises MySQL error 1317 during reader cleanup,
      //   MySqlConnector may leave this session unusable for RELEASE_LOCK.
      command.SetCommandText("SELECT RELEASE_LOCK(@LockName)");
      AddParameter(command, "LockName", NameOf(command, lockName));
   }

   ///<remarks>IS_USED_LOCK answers the id of the session that holds the lock, or NULL when none does.</remarks>
   protected override void SetUpTheTestOfWhetherHeld(DbCommand command, string lockName)
   {
      command.CommandText = "SELECT IS_USED_LOCK(@LockName) IS NOT NULL";
      AddParameter(command, "LockName", NameOf(command, lockName));
   }

   protected override string RecordTheHolderSql =>
      $"""
       INSERT INTO {Holders.TableName} ({Holders.LockName}, {Holders.Holder}) VALUES (@{Holders.LockName}, @{Holders.Holder})
       ON DUPLICATE KEY UPDATE {Holders.Holder} = @{Holders.Holder}
       """;

   static string NameOf(DbCommand command, string lockName) => DatabaseProcessLockKeys.Name(command.Connection!.Database, lockName);
}
