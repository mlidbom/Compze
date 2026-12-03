using Compze.Underscore;
using Compze.Sql.Common._internal;
using Compze.Sql.PostgreSql._internal;
using Compze.Threading.ResourceAccess;
using Npgsql;

#pragma warning disable CA1308 // Normalize strings to uppercase: PostgreSQL folds unquoted names to lower case.

namespace Compze.DbPool.PostgreSql._private;

///<summary>A PostgreSQL server, reached through its master connection string, as a place to create pool databases in, empty them and<br/>
/// drop them, by their names.</summary>
sealed class PgSqlInstance
{
   readonly IPgSqlConnectionPool _masterConnectionPool;
   readonly IThreadShared<NpgsqlConnectionStringBuilder> _connectionStringBuilder;

   ///<summary>The server <paramref name="masterConnectionString"/> connects to, with a login that may create and drop databases.</summary>
   internal PgSqlInstance(string masterConnectionString)
   {
      _masterConnectionPool = IPgSqlConnectionPool.CreateInstance(masterConnectionString);
      _connectionStringBuilder = IThreadShared.New(new NpgsqlConnectionStringBuilder(masterConnectionString));
   }

   ///<summary>The connection string of the database <paramref name="databaseName"/>, with the pool settings every pool database's users get.</summary>
   internal string ConnectionStringFor(string databaseName)
      => _connectionStringBuilder.Locked(it => it._mutate(me =>
      {
         me.Database = databaseName.ToLowerInvariant();
         me.MinPoolSize = 1;
         me.MaxPoolSize = 10;
         me.ConnectionIdleLifetime = 10;
      }).ConnectionString);

   internal void EnsureDatabaseExistsAndIsEmpty(string databaseName, CancellationToken cancellationToken)
   {
      var name = databaseName.ToLowerInvariant();
      var exists = (string?)_masterConnectionPool.ExecuteScalar($"SELECT datname FROM pg_database WHERE datname = '{name}'", cancellationToken);
      if(!string.IsNullOrEmpty(exists))
      {
         ResetDatabase(databaseName, cancellationToken);
      } else
      {
         _masterConnectionPool.ExecuteNonQuery($"CREATE DATABASE {name};", cancellationToken);
      }
   }

   ///<summary>Clears the driver pools for <paramref name="connectionString"/>, as <see cref="ConnectionStringFor"/> made it, and the pools<br/>
   /// Compze opens with automatic enlistment disabled, including pools Compze registered for operations that commit on their own.</summary>
   internal static void ClearDriverPools(string connectionString)
   {
      using var connection = new NpgsqlConnection(connectionString);
      NpgsqlConnection.ClearPool(connection);
      IPgSqlConnectionPool.CreateInstance(connectionString).ClearPools();
   }

   internal void ResetDatabase(string databaseName, CancellationToken cancellationToken)
   {
      var pool = IPgSqlConnectionPool.CreateInstance(ConnectionStringFor(databaseName));
      pool.ClearPools();
      try
      {
         pool.ExecuteNonQuery("""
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
            """, cancellationToken);
      }
      catch
      {
         pool.ClearPools(); //The connection pool has cached the belief that this database does not exist. We must clear that.
         throw;
      }
   }
}
