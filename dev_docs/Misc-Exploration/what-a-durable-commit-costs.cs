#:package MySqlConnector@2.6.1
#:package Npgsql@9.0.4
#:package Microsoft.Data.SqlClient@6.1.3
#:property NuGetAuditMode=direct

// What one commit costs each database engine, as the server is set up: one-row insert transactions, one after another on
// one connection, through the drivers Compze uses. It tells an engine's own commit cost apart from what Compze does with
// the engine. Its findings are in src/Compze.Tessaging/dev_docs/exactly-once-throughput-by-engine.md.
//
//    dotnet run --file what-a-durable-commit-costs.cs -- <engine> "<connection string>" [<commits>]
//
// engine:            mysql, pgsql or mssql.
// connection string: a login that may create and drop a database. The program creates commit_cost_probe, measures in it,
//                    and drops it. On SQL Server it sets the probe database's delayed durability to DISABLED, so that each
//                    commit waits for the log write, whatever the model database gives a new database.
// commits:           how many to time, 500 unless given, after 50 untimed.
//
// It prints the server's settings that decide whether a commit waits for the disk, then the commits a second and the
// commit's median and 90th percentile in microseconds.
using System.Data.Common;
using System.Diagnostics;
using Microsoft.Data.SqlClient;
using MySqlConnector;
using Npgsql;

const string ProbeDatabase = "commit_cost_probe";
const int Warmup = 50;

var engine = args[0];
var serverConnectionString = args[1];
var commits = args.Length > 2 ? int.Parse(args[2]) : 500;

Func<string, DbConnection> connect = engine switch
{
   "mysql" => connectionString => new MySqlConnection(connectionString),
   "pgsql" => connectionString => new NpgsqlConnection(connectionString),
   "mssql" => connectionString => new SqlConnection(connectionString),
   _ => throw new ArgumentException($"Unknown engine {engine}: mysql, pgsql or mssql")
};

var probeConnectionString = engine switch
{
   "mysql" => new MySqlConnectionStringBuilder(serverConnectionString) { Database = ProbeDatabase }.ConnectionString,
   "pgsql" => new NpgsqlConnectionStringBuilder(serverConnectionString) { Database = ProbeDatabase }.ConnectionString,
   _ => new SqlConnectionStringBuilder(serverConnectionString) { InitialCatalog = ProbeDatabase }.ConnectionString
};

await ExecuteOnTheServer(engine switch
{
   "mysql" => [$"DROP DATABASE IF EXISTS {ProbeDatabase}", $"CREATE DATABASE {ProbeDatabase}"],
   "pgsql" => [$"DROP DATABASE IF EXISTS {ProbeDatabase} WITH (FORCE)", $"CREATE DATABASE {ProbeDatabase}"],
   _ => [$"IF DB_ID('{ProbeDatabase}') IS NOT NULL BEGIN ALTER DATABASE [{ProbeDatabase}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{ProbeDatabase}] END",
         $"CREATE DATABASE [{ProbeDatabase}]",
         $"ALTER DATABASE [{ProbeDatabase}] SET DELAYED_DURABILITY = DISABLED"]
});

try
{
   await using var connection = connect(probeConnectionString);
   await connection.OpenAsync();
   await Execute(connection, "CREATE TABLE probe (id BIGINT NOT NULL PRIMARY KEY, payload VARCHAR(200) NOT NULL)");
   Console.WriteLine($"{engine}: {await TheSettingsThatDecideDurability(connection)}");

   var commitTimes = new List<double>(commits);
   var total = Stopwatch.StartNew();
   for(var id = 1; id <= Warmup + commits; id++)
   {
      if(id == Warmup + 1) total.Restart();
      await using var transaction = await connection.BeginTransactionAsync();
      await using(var insert = connection.CreateCommand())
      {
         insert.Transaction = transaction;
         insert.CommandText = $"INSERT INTO probe (id, payload) VALUES ({id}, 'one row of a commit cost probe')";
         await insert.ExecuteNonQueryAsync();
      }
      var commit = Stopwatch.StartNew();
      await transaction.CommitAsync();
      if(id > Warmup) commitTimes.Add(commit.Elapsed.TotalMicroseconds);
   }
   total.Stop();

   commitTimes.Sort();
   Console.WriteLine($"{engine}: {commits / total.Elapsed.TotalSeconds:F0} commits a second; commit median {Percentile(0.5):F0} us, 90th percentile {Percentile(0.9):F0} us");

   double Percentile(double fraction) => commitTimes[(int)Math.Round(fraction * (commitTimes.Count - 1))];
}
finally
{
   (engine switch { "mysql" => (Action)MySqlConnection.ClearAllPools, "pgsql" => NpgsqlConnection.ClearAllPools, _ => SqlConnection.ClearAllPools })();
   await ExecuteOnTheServer(engine switch
   {
      "mysql" => [$"DROP DATABASE IF EXISTS {ProbeDatabase}"],
      "pgsql" => [$"DROP DATABASE IF EXISTS {ProbeDatabase} WITH (FORCE)"],
      _ => [$"ALTER DATABASE [{ProbeDatabase}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE", $"DROP DATABASE [{ProbeDatabase}]"]
   });
}

async Task<string> TheSettingsThatDecideDurability(DbConnection connection) => engine switch
{
   "mysql" => await Read(connection, "SELECT CONCAT('innodb_flush_log_at_trx_commit ', @@innodb_flush_log_at_trx_commit, ', sync_binlog ', @@sync_binlog, ', log_bin ', @@log_bin, ', innodb_flush_method ', @@innodb_flush_method, ', version ', VERSION())"),
   "pgsql" => await Read(connection, "SELECT 'synchronous_commit ' || current_setting('synchronous_commit') || ', fsync ' || current_setting('fsync') || ', wal_sync_method ' || current_setting('wal_sync_method') || ', ' || version()"),
   _ => await Read(connection, $"SELECT CONCAT('delayed durability ', delayed_durability_desc, ', ', @@VERSION) FROM sys.databases WHERE name = '{ProbeDatabase}'")
};

async Task ExecuteOnTheServer(string[] statements)
{
   await using var connection = connect(serverConnectionString);
   await connection.OpenAsync();
   foreach(var statement in statements) await Execute(connection, statement);
}

static async Task Execute(DbConnection connection, string statement)
{
   await using var command = connection.CreateCommand();
   command.CommandText = statement;
   await command.ExecuteNonQueryAsync();
}

static async Task<string> Read(DbConnection connection, string query)
{
   await using var command = connection.CreateCommand();
   command.CommandText = query;
   return (string)(await command.ExecuteScalarAsync())!;
}
