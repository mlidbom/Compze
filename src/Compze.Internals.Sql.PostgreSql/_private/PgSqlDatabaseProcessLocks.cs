using System.Data.Common;
using Compze.Internals.Sql.Common._internal.ProcessLocks;
using Compze.Internals.Sql.Common.Commands;
using Compze.Internals.Sql.PostgreSql.Connections;
using Compze.Internals.Sql.PostgreSql.Schema;
using Npgsql;
using Holders = Compze.Internals.Sql.Common._internal.ProcessLocks.DatabaseProcessLockHolderSchemaStrings;

namespace Compze.Internals.Sql.PostgreSql._private;

///<summary>The process locks of a PostgreSQL database: each a session-scoped advisory lock, keyed by a 64-bit integer. The database's name<br/>
/// is part of what the key is hashed from, so that locks of the same name in two databases of one server never collide, however the<br/>
/// server scopes advisory locks.</summary>
sealed class PgSqlDatabaseProcessLocks : DatabaseServerProcessLocks<NpgsqlConnection, NpgsqlConnectionStringBuilder>
{
   internal static readonly IReadOnlyList<string> SchemaCreationStatements =
   [
      $"""
       CREATE TABLE IF NOT EXISTS {Holders.TableName}
       (
         {Holders.LockName} TEXT NOT NULL,
         {Holders.Holder}   TEXT NOT NULL,

         PRIMARY KEY ( {Holders.LockName} )
       )
       """
   ];

   readonly PgSqlSqlLayerSchemaManager _schemaManager;

   internal PgSqlDatabaseProcessLocks(IPgSqlConnectionPool connectionPool, PgSqlSqlLayerSchemaManager schemaManager, TimeProvider clock)
      : base(connectionPool.SessionsThatHoldLocks(ApplicationNameOfTheSessionsThatHoldLocks), clock) => _schemaManager = schemaManager;

   protected override void EnsureTheHolderTableExists() => _schemaManager.EnsureSchemaInitialized();

   protected override void SetUpTheTry(DbCommand command, string lockName)
   {
      command.CommandText = "SELECT CASE WHEN pg_try_advisory_lock(@LockKey) THEN 1 ELSE 0 END";
      AddParameter(command, "LockKey", KeyOf(command, lockName));
   }

   protected override void SetUpTheRelease(DbCommand command, string lockName)
   {
      command.SetCommandText("SELECT pg_advisory_unlock(@LockKey)");
      AddParameter(command, "LockKey", KeyOf(command, lockName));
   }

   ///<remarks><c>pg_locks</c> lists every session's advisory locks. An advisory lock keyed by a 64-bit integer shows its key's high and low<br/>
   /// 32 bits as <c>classid</c> and <c>objid</c>, with <c>objsubid</c> 1, and the database it was taken in as <c>database</c>.</remarks>
   protected override void SetUpTheTestOfWhetherHeld(DbCommand command, string lockName)
   {
      command.CommandText = """
                            SELECT CASE WHEN EXISTS(
                               SELECT 1 FROM pg_locks
                               WHERE locktype = 'advisory' AND objsubid = 1 AND granted
                                 AND database = (SELECT oid FROM pg_database WHERE datname = current_database())
                                 AND ((classid::bigint << 32) | objid::bigint) = @LockKey)
                            THEN 1 ELSE 0 END
                            """;
      AddParameter(command, "LockKey", KeyOf(command, lockName));
   }

   protected override string RecordTheHolderSql =>
      $"""
       INSERT INTO {Holders.TableName} ({Holders.LockName}, {Holders.Holder}) VALUES (@{Holders.LockName}, @{Holders.Holder})
       ON CONFLICT ({Holders.LockName}) DO UPDATE SET {Holders.Holder} = EXCLUDED.{Holders.Holder}
       """;

   static long KeyOf(DbCommand command, string lockName) => DatabaseProcessLockKeys.Int64Key(command.Connection!.Database, lockName);
}
