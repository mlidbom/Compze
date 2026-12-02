#:package Microsoft.Data.SqlClient@6.1.3
#:package Npgsql@9.0.4
#:package MySqlConnector@2.6.1
#:property NuGetAuditMode=direct

using System.Data.Common;
using System.Diagnostics;
using System.Globalization;
using Microsoft.Data.SqlClient;
using MySqlConnector;
using Npgsql;

using var postgres = new NpgsqlConnection(Environment.GetEnvironmentVariable("COMPOSABLE_PGSQL_DATABASE_POOL_MASTER_CONNECTIONSTRING")
                                       ?? "Host=localhost;Database=postgres;Username=postgres;Password=Development!1;");
using var mysql = new MySqlConnection(Environment.GetEnvironmentVariable("COMPOSABLE_MYSQL_DATABASE_POOL_MASTER_CONNECTIONSTRING")
                                   ?? "Server=localhost;Database=mysql;Uid=root;Pwd=Development!1;");
using var sqlServer = new SqlConnection(Environment.GetEnvironmentVariable("COMPOSABLE_MSSQL_DATABASE_POOL_MASTER_CONNECTIONSTRING")
                                     ?? "Data Source=localhost;Initial Catalog=master;Integrated Security=True;TrustServerCertificate=True;");
var observers = new[]
{
   new ServerObserver("PostgreSQL", postgres, """
      SELECT datname, CASE WHEN state LIKE 'idle%' THEN 1 ELSE 0 END FROM pg_stat_activity
      WHERE backend_type = 'client backend' AND pid <> pg_backend_pid()
      """),
   new ServerObserver("MySQL", mysql, """
      SELECT PROCESSLIST_DB, CASE WHEN PROCESSLIST_COMMAND = 'Sleep' THEN 1 ELSE 0 END FROM performance_schema.threads
      WHERE TYPE = 'FOREGROUND' AND PROCESSLIST_ID IS NOT NULL AND PROCESSLIST_ID <> CONNECTION_ID()
        AND PROCESSLIST_COMMAND <> 'Daemon'
      """),
   new ServerObserver("SQL Server", sqlServer, """
      SELECT DB_NAME(database_id), CASE WHEN status IN ('sleeping','dormant') THEN 1 ELSE 0 END
      FROM sys.dm_exec_sessions WHERE is_user_process = 1 AND session_id <> @@SPID
      """)
};
using var log = new StreamWriter(args[0]) { AutoFlush = true };
log.WriteLine("Utc,Server,Idle,Active,DbPoolIdle,DbPoolActive");
foreach(var observer in observers) observer.Open();
TakeSamples();

var intervalMilliseconds = int.Parse(args[1], CultureInfo.InvariantCulture);
var start = new ProcessStartInfo("pwsh") { UseShellExecute = false, CreateNoWindow = true };
foreach(var argument in new[] { "-NoProfile", "-NonInteractive", "-Command", args[2] }) start.ArgumentList.Add(argument);
using var workload = Process.Start(start)!;
try
{
   while(!workload.WaitForExit(intervalMilliseconds)) TakeSamples();
   TakeSamples();
}
catch(Exception failure)
{
   Console.Error.WriteLine(failure);
   workload.WaitForExit();
   return 1;
}
return workload.ExitCode;

void TakeSamples()
{
   foreach(var observer in observers) observer.Sample(log);
}

sealed class ServerObserver(string server, DbConnection connection, string query)
{
   internal void Open() => connection.Open();

   internal void Sample(TextWriter log)
   {
      var sampledAt = DateTime.UtcNow;
      using var command = connection.CreateCommand();
      command.CommandText = query;
      using var reader = command.ExecuteReader();
      int idle = 0, active = 0, dbPoolIdle = 0, dbPoolActive = 0;
      while(reader.Read())
      {
         var dbPool = !reader.IsDBNull(0) && reader.GetString(0).StartsWith("Compze_DbPool_", StringComparison.OrdinalIgnoreCase);
         if(Convert.ToBoolean(reader.GetValue(1), CultureInfo.InvariantCulture))
         {
            idle++;
            if(dbPool) dbPoolIdle++;
         } else
         {
            active++;
            if(dbPool) dbPoolActive++;
         }
      }

      log.WriteLine(FormattableString.Invariant($"{sampledAt:O},{server},{idle},{active},{dbPoolIdle},{dbPoolActive}"));
   }
}
