#:package Microsoft.Data.SqlClient@6.1.3
#:package Npgsql@9.0.4
#:package MySqlConnector@2.6.1

// What happens to a warm pooled connection when DbPool resets its database without clearing the pool first: one probe
// database per server, created and dropped here, never a DbPool database. Run against the servers the DbPool's master
// connection string variables name: dotnet run --file what-a-dbpool-reset-does-to-a-warm-connection.cs -- sqlserver postgresql mysql
// Its findings are in src/Compze.DbPool/dev_docs/what-clearing-the-connection-pools-is-for.md.
using System.Diagnostics;
using Microsoft.Data.SqlClient;
using MySqlConnector;
using Npgsql;

const string ProbeDatabase = "dbpool_clears_probe";
const string Reset = """
   DO $$
   DECLARE
      dbRecord RECORD;
   BEGIN
      FOR dbRecord IN (SELECT nspname FROM pg_catalog.pg_namespace WHERE nspname NOT IN ('information_schema', 'pg_catalog', 'pg_toast'))
      LOOP
         EXECUTE format('DROP SCHEMA %I CASCADE;', dbRecord.nspname);
      END LOOP;
      CREATE SCHEMA public AUTHORIZATION postgres;
      GRANT ALL ON SCHEMA public TO PUBLIC;
   END; $$;
   """;

if(args.Contains("sqlserver")) await ProbeSqlServer();
if(args.Contains("postgresql")) await ProbePostgreSql();
if(args.Contains("mysql")) await ProbeMySql();
if(args.Contains("drop-postgresql")) await Execute(new NpgsqlConnection(Environment.GetEnvironmentVariable("COMPOSABLE_PGSQL_DATABASE_POOL_MASTER_CONNECTIONSTRING")!), $"DROP DATABASE IF EXISTS {ProbeDatabase} WITH (FORCE)", commandTimeoutSeconds: 600);

async Task ProbeSqlServer()
{
   Console.WriteLine("== SQL Server");
   var master = Environment.GetEnvironmentVariable("COMPOSABLE_MSSQL_DATABASE_POOL_MASTER_CONNECTIONSTRING")!;
   await Execute(new SqlConnection(master), $"IF DB_ID('{ProbeDatabase}') IS NOT NULL BEGIN ALTER DATABASE [{ProbeDatabase}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{ProbeDatabase}] END; CREATE DATABASE [{ProbeDatabase}]; ALTER DATABASE [{ProbeDatabase}] SET READ_COMMITTED_SNAPSHOT ON;");
   var database = new SqlConnectionStringBuilder(master) { InitialCatalog = ProbeDatabase, MaxPoolSize = 10 }.ConnectionString;
   var otherPool = new SqlConnectionStringBuilder(database) { ApplicationName = "probe other pool" }.ConnectionString;

   await Execute(new SqlConnection(database), "CREATE TABLE t(a int); INSERT t VALUES (1); SELECT * FROM t;");
   Console.WriteLine("  an idle pooled session is in the database; the reset's ALTER DATABASE SET READ_COMMITTED_SNAPSHOT ON, already ON, from another pool:");
   await Timed(() => Execute(new SqlConnection(otherPool), $"ALTER DATABASE [{ProbeDatabase}] SET READ_COMMITTED_SNAPSHOT ON", commandTimeoutSeconds: 15));
   Console.WriteLine("  the same from the same pool (the reset reuses the idle session):");
   await Timed(() => Execute(new SqlConnection(database), $"DROP TABLE t; ALTER DATABASE [{ProbeDatabase}] SET READ_COMMITTED_SNAPSHOT ON", commandTimeoutSeconds: 15));
   Console.WriteLine("  the warm session after the reset:");
   await Timed(() => Execute(new SqlConnection(database), "CREATE TABLE t(a int, b int); INSERT t VALUES (1, 2); SELECT * FROM t;"));

   Console.WriteLine("  ALTER DATABASE SET READ_COMMITTED_SNAPSHOT OFF while the idle session is there:");
   await Timed(() => Execute(new SqlConnection(otherPool), $"ALTER DATABASE [{ProbeDatabase}] SET READ_COMMITTED_SNAPSHOT OFF", commandTimeoutSeconds: 15));

   SqlConnection.ClearAllPools();
   await Execute(new SqlConnection(master), $"ALTER DATABASE [{ProbeDatabase}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{ProbeDatabase}]");
}

async Task ProbePostgreSql()
{
   Console.WriteLine("== PostgreSQL");
   var master = Environment.GetEnvironmentVariable("COMPOSABLE_PGSQL_DATABASE_POOL_MASTER_CONNECTIONSTRING")!;
   await Execute(new NpgsqlConnection(master), $"DROP DATABASE IF EXISTS {ProbeDatabase} WITH (FORCE)", commandTimeoutSeconds: 600);
   await Execute(new NpgsqlConnection(master), $"CREATE DATABASE {ProbeDatabase}");
   var database = new NpgsqlConnectionStringBuilder(master) { Database = ProbeDatabase, MinPoolSize = 1, MaxPoolSize = 10, ConnectionIdleLifetime = 10 }.ConnectionString;

   await Execute(new NpgsqlConnection(database), "CREATE TABLE t(a int, b text); INSERT INTO t VALUES (1, 'x');");
   Console.WriteLine("  explicitly prepared SELECT * on a warm connection:");
   await Timed(() => ExecutePrepared(new NpgsqlConnection(database), "SELECT * FROM t"));
   await Timed(() => ExecutePrepared(new NpgsqlConnection(database), "SELECT a, b FROM t"));
   Console.WriteLine("  the reset, dropping every schema, on the same warm connection:");
   await Timed(() => Execute(new NpgsqlConnection(database), Reset));
   Console.WriteLine("  the same table again, then the prepared statements on the warm connection:");
   await Execute(new NpgsqlConnection(database), "CREATE TABLE t(a int, b text); INSERT INTO t VALUES (1, 'x');");
   await Timed(() => ExecutePrepared(new NpgsqlConnection(database), "SELECT a, b FROM t"));
   Console.WriteLine("  a table of another shape, then the prepared SELECT * on the warm connection:");
   await Execute(new NpgsqlConnection(database), Reset);
   await Execute(new NpgsqlConnection(database), "CREATE TABLE t(a int, b text, c int); INSERT INTO t VALUES (1, 'x', 3);");
   await Timed(() => ExecutePrepared(new NpgsqlConnection(database), "SELECT * FROM t"));
   await Timed(() => ExecutePrepared(new NpgsqlConnection(database), "SELECT * FROM t"));
   Console.WriteLine($"  physical connections the pool opened: {await PhysicalSessions(master)}");

   NpgsqlConnection.ClearAllPools();
   await Execute(new NpgsqlConnection(master), $"DROP DATABASE IF EXISTS {ProbeDatabase} WITH (FORCE)", commandTimeoutSeconds: 600);
}

async Task<long> PhysicalSessions(string master)
{
   await using var connection = new NpgsqlConnection(master);
   await connection.OpenAsync();
   await using var command = new NpgsqlCommand($"SELECT sessions FROM pg_stat_database WHERE datname = '{ProbeDatabase}'", connection);
   return (long)(await command.ExecuteScalarAsync())!;
}

async Task ProbeMySql()
{
   Console.WriteLine("== MySQL");
   var master = Environment.GetEnvironmentVariable("COMPOSABLE_MYSQL_DATABASE_POOL_MASTER_CONNECTIONSTRING")!;
   await Execute(new MySqlConnection(master), $"DROP DATABASE IF EXISTS {ProbeDatabase}; CREATE DATABASE {ProbeDatabase};");
   var database = new MySqlConnectionStringBuilder(master) { Database = ProbeDatabase, MinimumPoolSize = 1, MaximumPoolSize = 10 }.ConnectionString;

   await Execute(new MySqlConnection(database), "CREATE TABLE t(a int); INSERT INTO t VALUES (1);");
   Console.WriteLine("  the reset, DROP DATABASE and CREATE DATABASE on the master connection, while a pooled session idles in the database:");
   await Timed(() => Execute(new MySqlConnection(master), $"DROP DATABASE {ProbeDatabase}; CREATE DATABASE {ProbeDatabase};", commandTimeoutSeconds: 15));
   Console.WriteLine("  the warm session after the reset:");
   await Timed(() => Execute(new MySqlConnection(database), "SELECT DATABASE(); CREATE TABLE t(a int, b int); INSERT INTO t VALUES (1, 2); SELECT * FROM t;"));

   MySqlConnection.ClearAllPools();
   await Execute(new MySqlConnection(master), $"DROP DATABASE IF EXISTS {ProbeDatabase}");
}

static async Task Execute(System.Data.Common.DbConnection connection, string sql, int commandTimeoutSeconds = 30)
{
   await using(connection)
   {
      await connection.OpenAsync();
      await using var command = connection.CreateCommand();
      command.CommandText = sql;
      command.CommandTimeout = commandTimeoutSeconds;
      await using var reader = await command.ExecuteReaderAsync();
      do { while(await reader.ReadAsync()) { } } while(await reader.NextResultAsync());
   }
}

static async Task ExecutePrepared(NpgsqlConnection connection, string sql)
{
   await using(connection)
   {
      await connection.OpenAsync();
      await using var command = new NpgsqlCommand(sql, connection);
      await command.PrepareAsync();
      await using var reader = await command.ExecuteReaderAsync();
      while(await reader.ReadAsync()) { }
   }
}

static async Task Timed(Func<Task> action)
{
   var watch = Stopwatch.StartNew();
   try
   {
      await action();
      Console.WriteLine($"    ok in {watch.ElapsedMilliseconds} ms");
   }
   catch(Exception failure)
   {
      Console.WriteLine($"    FAILED after {watch.ElapsedMilliseconds} ms: {failure.GetType().Name}: {failure.Message.Split('\n')[0]}");
   }
}

