using System.Data.Common;
using System.Security.Cryptography;
using System.Text;
using Compze.DbPool.ServiceClient._internal;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Underscore;
using Npgsql;

namespace Compze.DbPool.Service._private.Engines;

///<summary>A PostgreSQL instance the service lends databases on. Its lock is an advisory lock in the master database, <c>postgres</c>, and its<br/>
/// reservation table is in a schema there named after the pool. PostgreSQL folds the unquoted names the service uses to lower case, and the<br/>
/// service's names are lower case already.</summary>
sealed class ServedPgSqlInstance : ServedSqlInstance
{
   internal ServedPgSqlInstance(string masterConnectionString) : base(masterConnectionString) {}

   internal override SqlEngine Engine => SqlEngine.PostgreSql;

   internal override string Description => new NpgsqlConnectionStringBuilder(MasterConnectionString) is var builder ? $"PostgreSQL at {builder.Host}:{builder.Port}" : "";

   internal override DbConnection NewOwnershipConnection(string lockName) =>
      new NpgsqlConnection(new NpgsqlConnectionStringBuilder(MasterConnectionString) { Pooling = false, KeepAlive = 5, ApplicationName = lockName }.ConnectionString);

   protected override DbConnection NewUnpooledConnection(string? databaseName) =>
      new NpgsqlConnection(new NpgsqlConnectionStringBuilder(MasterConnectionString)._mutate(it =>
      {
         it.Pooling = false;
         it.ApplicationName = "Compze.DbPool.Service";
         if(databaseName != null) it.Database = databaseName;
      }).ConnectionString);

   internal override string TryTakeTheLock(string lockName) => $"SELECT CASE WHEN pg_try_advisory_lock({AdvisoryLockKeyOf(lockName)}) THEN 1 ELSE 0 END";

   ///<summary>An advisory lock is known by a number: the first eight bytes of the SHA-256 hash of the lock's name.</summary>
   static long AdvisoryLockKeyOf(string lockName) => BitConverter.ToInt64(SHA256.HashData(Encoding.UTF8.GetBytes(lockName)), 0);

   internal override IReadOnlyList<string> CreateTheReservationTableIfMissing(string poolName) =>
   [
      $"CREATE SCHEMA IF NOT EXISTS {poolName}",
      $"CREATE TABLE IF NOT EXISTS {Table(poolName, "pools")} (id varchar(36) PRIMARY KEY, reservation_length_ms bigint NOT NULL, opened_at timestamptz NOT NULL)",
      $"CREATE TABLE IF NOT EXISTS {Table(poolName, "databases")} (id bigint PRIMARY KEY, name varchar(64) NOT NULL, state varchar(16) NOT NULL, pool_id varchar(36) NULL, reservation_name text NULL, reserved_at timestamptz NULL, reserved_until timestamptz NULL)"
   ];

   internal override string Table(string poolName, string table) => $"{poolName}.{table}";

   internal override string SelectTheServersUtcNow => "SELECT now()";

   internal override string ConnectionStringFor(string databaseName) =>
      new NpgsqlConnectionStringBuilder(MasterConnectionString) { Database = databaseName, MinPoolSize = 1, MaxPoolSize = 10, ConnectionIdleLifetime = 10 }.ConnectionString;

   internal override async Task CreateEmptyDatabaseAsync(string databaseName, CancellationToken cancellationToken)
   {
      if(await ScalarOnMasterAsync($"SELECT count(*) FROM pg_database WHERE datname = '{databaseName}'", cancellationToken).caf() != 0) await ResetDatabaseAsync(databaseName, cancellationToken).caf();
      else await ExecuteAsync(null, $"CREATE DATABASE {databaseName}", cancellationToken).caf();
   }

   internal override async Task ResetDatabaseAsync(string databaseName, CancellationToken cancellationToken) =>
      await ExecuteAsync(databaseName, """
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

   internal override async Task<bool> TryDropUnusedDatabaseAsync(string databaseName, CancellationToken cancellationToken)
   {
      if(await ScalarOnMasterAsync($"SELECT count(*) FROM pg_stat_activity WHERE datname = '{databaseName}'", cancellationToken).caf() != 0) return false;
      await ExecuteAsync(null, $"DROP DATABASE IF EXISTS {databaseName}", cancellationToken).caf();
      return true;
   }

   protected override string SelectTheNameOfEveryDatabase => "SELECT datname FROM pg_database";
}
