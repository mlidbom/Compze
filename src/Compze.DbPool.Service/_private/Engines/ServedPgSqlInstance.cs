using System.Data.Common;
using System.Security.Cryptography;
using System.Text;
using Compze.DbPool.ServiceClient._internal;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Underscore;
using Npgsql;

namespace Compze.DbPool.Service._private.Engines;

///<summary>A PostgreSQL instance the service lends databases on. Its lock is an advisory lock in the master database, <c>postgres</c>.<br/>
/// PostgreSQL folds the unquoted names the service uses to lower case, and the service's names are lower case already.</summary>
sealed class ServedPgSqlInstance : ServedSqlInstance
{
   internal ServedPgSqlInstance(string masterConnectionString) : base(masterConnectionString) {}

   internal override SqlEngine Engine => SqlEngine.PostgreSql;

   internal override string Description => new NpgsqlConnectionStringBuilder(MasterConnectionString) is var builder ? $"PostgreSQL at {builder.Host}:{builder.Port}" : "";

   internal override DbConnection NewOwnershipConnection(string lockName) =>
      new NpgsqlConnection(new NpgsqlConnectionStringBuilder(MasterConnectionString) { Pooling = false, KeepAlive = 5, ApplicationName = NameOfTheOwnershipConnection(lockName) }.ConnectionString);

   protected override DbConnection NewConnectionToTheMasterDatabase() =>
      new NpgsqlConnection(new NpgsqlConnectionStringBuilder(MasterConnectionString) { Pooling = true, ApplicationName = ApplicationNameOfTheServicesConnections }.ConnectionString);

   ///<summary>A new connection to <paramref name="databaseName"/> that no driver pool shares: a PostgreSQL connection stays in the database it<br/>
   /// connected to, and a pooled one would stay there idle, where a test may need to be the only one connected, as to drop it.</summary>
   DbConnection NewUnpooledConnectionTo(string databaseName) =>
      new NpgsqlConnection(new NpgsqlConnectionStringBuilder(MasterConnectionString) { Pooling = false, ApplicationName = ApplicationNameOfTheServicesConnections, Database = databaseName }.ConnectionString);

   protected override string SqlThatTriesToTakeTheLock(string lockName) => $"SELECT CASE WHEN pg_try_advisory_lock({AdvisoryLockKeyOf(lockName)}) THEN 1 ELSE 0 END";

   ///<summary>An advisory lock is known by a number: the first eight bytes of the SHA-256 hash of the lock's name.</summary>
   static long AdvisoryLockKeyOf(string lockName) => BitConverter.ToInt64(SHA256.HashData(Encoding.UTF8.GetBytes(lockName)), 0);

   ///<summary><c>pg_locks</c> shows an advisory lock's number in two halves, the high one as its <c>classid</c> and the low one as its <c>objid</c>.</summary>
   protected override string SqlThatSelectsTheSessionHoldingTheLock(string lockName)
   {
      var key = AdvisoryLockKeyOf(lockName);
      return $"""
              SELECT activity.application_name, COALESCE(host(activity.client_addr), 'a local socket of the server')
              FROM pg_locks locks JOIN pg_stat_activity activity ON activity.pid = locks.pid
              WHERE locks.locktype = 'advisory' AND locks.granted AND locks.objsubid = 1
                AND locks.classid = '{(uint)(key >> 32)}'::oid AND locks.objid = '{(uint)key}'::oid
              """;
   }

   internal override string ConnectionStringFor(string databaseName) =>
      new NpgsqlConnectionStringBuilder(MasterConnectionString) { Database = databaseName, MinPoolSize = 1, ConnectionIdleLifetime = 10 }.ConnectionString;

   internal override async Task CreateEmptyDatabaseAsync(string databaseName, CancellationToken cancellationToken)
   {
      if(await ScalarOnMasterAsync($"SELECT count(*) FROM pg_database WHERE datname = '{databaseName}'", cancellationToken).caf() != 0) await ResetDatabaseAsync(databaseName, cancellationToken).caf();
      else await ExecuteOnMasterAsync($"CREATE DATABASE {databaseName}", cancellationToken).caf();
   }

   ///<summary>Drops every schema of the database and creates <c>public</c> anew, on a connection to the database of its own.</summary>
   internal override async Task ResetDatabaseAsync(string databaseName, CancellationToken cancellationToken)
   {
#pragma warning disable CA2000 // Disposed through what caf() wraps it in, as the awaits of this program are made.
      var connection = NewUnpooledConnectionTo(databaseName);
#pragma warning restore CA2000
      await using(connection.caf())
         await ExecuteAsync(connection, """
                            DO $$
                            DECLARE
                               dbRecord RECORD;
                            BEGIN
                               FOR dbRecord IN (SELECT nspname
                                                FROM pg_catalog.pg_namespace
                                                WHERE nspname NOT IN ('information_schema', 'pg_catalog', 'pg_toast'))
                               LOOP
                                  EXECUTE format('DROP SCHEMA %I CASCADE;', dbRecord.nspname);
                               END LOOP;

                               CREATE SCHEMA public AUTHORIZATION postgres;
                               COMMENT ON SCHEMA public IS 'standard public schema';
                               GRANT ALL ON SCHEMA public TO PUBLIC;
                               GRANT ALL ON SCHEMA public TO postgres;
                            END; $$;
                            """, cancellationToken).caf();
   }

   ///<summary>On a connection to the database of its own, as it resets one.</summary>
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

   ///<summary>SQL that is true where the schema named in <paramref name="column"/> is a user's, not PostgreSQL's own.</summary>
   static string IsAUsersSchema(string column) => $"{column} NOT IN ('pg_catalog', 'information_schema') AND {column} !~ '^pg_(toast|temp)'";

   protected override IReadOnlyList<string> QueriesSelectingTheCatalog { get; } =
   [
      $"""
       SELECT 'relation', namespace.nspname, class.relname, class.relkind FROM pg_class class JOIN pg_namespace namespace ON namespace.oid = class.relnamespace
       WHERE {IsAUsersSchema("namespace.nspname")}
       """,
      $"""
       SELECT 'column', table_schema, table_name, column_name, data_type, is_nullable, column_default, is_identity FROM information_schema.columns
       WHERE {IsAUsersSchema("table_schema")}
       """,
      $"""
       SELECT 'constraint', namespace.nspname, constraints.conname, pg_get_constraintdef(constraints.oid)
       FROM pg_constraint constraints JOIN pg_namespace namespace ON namespace.oid = constraints.connamespace
       WHERE {IsAUsersSchema("namespace.nspname")}
       """,
      $"SELECT 'index', indexdef FROM pg_indexes WHERE {IsAUsersSchema("schemaname")}",
      $"""
       SELECT 'function', namespace.nspname, function.proname, pg_get_function_identity_arguments(function.oid)
       FROM pg_proc function JOIN pg_namespace namespace ON namespace.oid = function.pronamespace
       WHERE {IsAUsersSchema("namespace.nspname")}
       """
   ];

   protected override string SelectTheTables { get; } = $"SELECT format('%I.%I', schemaname, tablename) FROM pg_tables WHERE {IsAUsersSchema("schemaname")}";

   protected override string SelectTheForeignKeys => """
                                                     SELECT format('%I.%I', referencing_namespace.nspname, referencing.relname),
                                                            format('%I.%I', referenced_namespace.nspname, referenced.relname)
                                                     FROM pg_constraint constraints
                                                     JOIN pg_class referencing ON referencing.oid = constraints.conrelid
                                                     JOIN pg_namespace referencing_namespace ON referencing_namespace.oid = referencing.relnamespace
                                                     JOIN pg_class referenced ON referenced.oid = constraints.confrelid
                                                     JOIN pg_namespace referenced_namespace ON referenced_namespace.oid = referenced.relnamespace
                                                     WHERE constraints.contype = 'f'
                                                     """;

   ///<summary>Sets each sequence, an identity column's too, back to its start with <c>setval</c>. <c>ALTER SEQUENCE … RESTART</c> would give<br/>
   /// it a new file, which costs as much as creating it.</summary>
   protected override IReadOnlyList<string> StatementsRestartingTheRowNumbers { get; } =
      [$"SELECT setval(format('%I.%I', schemaname, sequencename)::regclass, start_value, false) FROM pg_sequences WHERE {IsAUsersSchema("schemaname")}"];

   internal override async Task<bool> TryDropUnusedDatabaseAsync(string databaseName, CancellationToken cancellationToken)
   {
      if(await ScalarOnMasterAsync($"SELECT count(*) FROM pg_stat_activity WHERE datname = '{databaseName}'", cancellationToken).caf() != 0) return false;
      await ExecuteOnMasterAsync($"DROP DATABASE IF EXISTS {databaseName}", cancellationToken).caf();
      return true;
   }

   protected override string SelectTheNameOfEveryDatabase => "SELECT datname FROM pg_database";
}
