#:package Microsoft.Data.SqlClient@6.1.3
#:package Npgsql@9.0.4
#:package MySqlConnector@2.6.1
#:property NuGetAuditMode=direct
#:property PublishAot=false
// Not published, so it needs no NativeAOT, whose packs a file-based program restores by default: two runs restoring them at once, on an
// empty package cache, fail on each other's files.

// Arguments: <log.csv> <interval ms> <workload> <the DbPool service's address> [--count-server-work]
// Samples into the CSV, while the workload runs, the clients on each SQL server that the DbPool service at the address owns, as its
// status command names them. With --count-server-work it also writes <log>.summary.json and prints <log>.summary.md: the physical
// connections each server started, the most clients it had at once, and, for a server on this machine, the processor time its
// processes used, PostgreSQL's by the kind of process: a client's connection, an autovacuum worker or another. A server on another
// machine gets no figures of its processes, and the summary says so: this machine can't read them.

using System.ComponentModel;
using System.Data.Common;
using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;
using MySqlConnector;
using Npgsql;

var dbPoolService = ServersOfADbPoolService.Read(args[3]);
var observers = dbPoolService.Owned.Select(ServerObserver.Of).ToArray();
var countServerWork = args.Contains("--count-server-work");
using var log = new StreamWriter(args[0]) { AutoFlush = true };
log.WriteLine("Utc,Server,Idle,Active,DbPoolIdle,DbPoolActive,ServerAddress,Machine");
foreach(var observer in observers) observer.Open();

var serversOnThisMachine = observers.Where(it => it.Server.Machine.IsThisMachine).ToArray();
var postgreSqlOnThisMachine = serversOnThisMachine.SingleOrDefault(it => it.Server.Engine == SqlEngine.PostgreSql);
using var postgresProcessKinds = countServerWork && postgreSqlOnThisMachine != null ? new PostgreSqlProcessKinds(postgreSqlOnThisMachine.Server.MasterConnectionString) : null;
using var processors = countServerWork && serversOnThisMachine.Length != 0 ? new ServerProcessesProcessorTime(serversOnThisMachine.Select(it => it.ProgramName)) : null;
var machineBusyAtStart = MachineProcessorTime.Busy();
var startedAt = DateTime.UtcNow;
if(countServerWork)
   foreach(var observer in observers) observer.ReadConnectionsStartedAtStart();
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

if(countServerWork) WriteTheSummary();
return workload.ExitCode;

void TakeSamples()
{
   foreach(var observer in observers) observer.Sample(log);
}

void WriteTheSummary()
{
   var endedAt = DateTime.UtcNow;
   var machineBusy = MachineProcessorTime.Busy() - machineBusyAtStart;
   processors?.Stop();
   postgresProcessKinds?.Stop();
   var measurement = new DatabaseServerMeasurement((endedAt - startedAt).TotalSeconds, workload.ExitCode, dbPoolService.Address, Environment.MachineName,
      observers.Select(it => it.MeasureWork(processors)).ToArray());
   var summary = new StringWriter(CultureInfo.InvariantCulture);
   summary.WriteLine(FormattableString.Invariant($"Measured {startedAt:yyyy-MM-dd HH:mm:ss} to {endedAt:HH:mm:ss} UTC, {measurement.RunSeconds:0} s; the workload exited with {measurement.ExitCode}."));
   summary.WriteLine($"The servers measured are those the DbPool service at {dbPoolService.Address} owns, as its status named them.");
   foreach(var notOwned in dbPoolService.NotOwned) summary.WriteLine($"It doesn't own {notOwned}, so it lends nothing there: not measured.");
   summary.WriteLine();
   summary.WriteLine("| Server | Machine | Physical connections started | On DbPool databases | Most clients at once (idle + active) | Most on DbPool databases at once | Server processes started | Server processor-s | Durable writes |");
   summary.WriteLine("|---|---|---:|---:|---:|---:|---:|---:|---:|");
   foreach(var server in measurement.Servers) summary.WriteLine(server.TableRow());
   WritePostgreSqlsProcessesByKind(summary);
   summary.WriteLine();
   WhatThisMachinesProcessorsDid(summary, machineBusy);
   summary.WriteLine("PostgreSQL's connections are pg_stat_database's sessions, which forget a database dropped during the run; MySQL's are its Connections status, every attempt by any client; SQL Server's are its logins, by any client.");
   summary.WriteLine("Durable writes are the whole server's, by every client and its own background work: PostgreSQL's WAL written, MySQL's fsyncs of InnoDB's files and the binary log, SQL Server's log flushes.");

   var path = Path.ChangeExtension(args[0], ".summary.md");
   File.WriteAllText(path, summary.ToString());
   File.WriteAllText(Path.ChangeExtension(args[0], ".summary.json"), JsonSerializer.Serialize(measurement, MeasurementJsonContext.Default.DatabaseServerMeasurement));
   Console.WriteLine(summary.ToString());
}

void WhatThisMachinesProcessorsDid(TextWriter summary, TimeSpan machineBusy)
{
   var serversElsewhere = observers.Except(serversOnThisMachine).Select(it => it.Server.ToString()).ToArray();
   summary.WriteLine(FormattableString.Invariant($"This machine, {Environment.MachineName}, kept its processors busy for {machineBusy.TotalSeconds:0} processor-s, the workload's included")
                   + (serversOnThisMachine.Length != 0 ? $", and that of {string.Join(" and ", serversOnThisMachine.Select(it => it.Server))}." : "."));
   if(serversElsewhere.Length != 0)
      summary.WriteLine($"It doesn't include the work of {string.Join(" and ", serversElsewhere)}, on other machines, whose processes this machine can't read.");
   if(processors != null)
      summary.WriteLine(FormattableString.Invariant(
         $"Server processes on this machine were read {processors.Reads} times, every {processors.MeanMillisecondsBetweenReads:0.0} ms on average: each process's time is what it had used when last read, so a process that exited counts without its last few milliseconds."));
}

void WritePostgreSqlsProcessesByKind(TextWriter summary)
{
   if(postgresProcessKinds == null) return;
   var processes = processors!.ProcessesOf("postgres.exe");
   if(processes.Count == 0) return;
   summary.WriteLine();
   summary.WriteLine($"| The processes of {postgreSqlOnThisMachine!.Server}, by kind | Processes | Processor-s |");
   summary.WriteLine("|---|---:|---:|");
   var sampled = processes.Select(process => (process, backend: process.ExistedAtStart ? null : postgresProcessKinds!.BackendOf(process.ProcessId, process.CreatedUtc))).ToArray();
   var byKind = sampled.GroupBy(it => it.process.ExistedAtStart ? "running before the workload: the postmaster, its background processes, the measurement's own connections"
                                                               : it.backend?.Kind ?? "never in pg_stat_activity", it => it.process);
   foreach(var kind in byKind.OrderByDescending(it => it.Sum(process => process.ProcessorTime.Ticks)))
      summary.WriteLine(FormattableString.Invariant($"| {kind.Key} | {kind.Count()} | {TimeSpan.FromTicks(kind.Sum(it => it.ProcessorTime.Ticks)).TotalSeconds:0.0} |"));
   summary.WriteLine(FormattableString.Invariant(
      $"PostgreSQL's pg_stat_activity was read {postgresProcessKinds!.Reads} times, every {postgresProcessKinds.MeanMillisecondsBetweenReads:0.0} ms on average. It gives each backend's type and application. A short-lived process can exit between reads."));
   PostgreSqlBackend.WriteLockRelatedStatements(summary, sampled.Select(it => it.backend).OfType<PostgreSqlBackend>());
}

///<summary>The SQL servers a DbPool service lends from, as its <c>status</c> command names them: those it owns, which a workload that<br/>
/// borrows from it uses, and those its configuration names that it doesn't own, where it lends nothing.</summary>
sealed class ServersOfADbPoolService
{
   ServersOfADbPoolService(string address, IReadOnlyList<MeasuredServer> owned, IReadOnlyList<string> notOwned)
   {
      Address = address;
      Owned = owned;
      NotOwned = notOwned;
   }

   ///<summary>Where its pools reach the service, as a test project's build property <c>CompzeDbPoolService</c> names it, such as<br/>
   /// <c>threadripper:7531</c>.</summary>
   internal string Address { get; }

   internal IReadOnlyList<MeasuredServer> Owned { get; }

   ///<summary>Each server the service's configuration names and it doesn't own, as the service names it, such as <c>MySQL at localhost:3306</c>.</summary>
   internal IReadOnlyList<string> NotOwned { get; }

   ///<summary>Asks the service at <paramref name="address"/>, by the DbPool service tool that this checkout's tool manifest pins, for its<br/>
   /// status as JSON.</summary>
   internal static ServersOfADbPoolService Read(string address)
   {
      var json = DbPoolServiceTool("status", "--service", address, "--json");
      var status = JsonSerializer.Deserialize(json, StatusJsonContext.Default.StatusOfADbPoolService)
                ?? throw new InvalidOperationException($"The DbPool service at {address} printed no status:{Environment.NewLine}{json}");
      if(status.Instances.Count == 0) throw new InvalidOperationException($"The DbPool service at {address} named no SQL instance in its status:{Environment.NewLine}{json}");
      return new ServersOfADbPoolService(address,
         [..status.Instances.Where(it => it.IsOwned).Select(it => it.AsMeasuredServer(address))],
         [..status.Instances.Where(it => !it.IsOwned).Select(it => it.Server)]);
   }

   static string DbPoolServiceTool(params string[] arguments)
   {
      RunInThisCheckout("dotnet", "tool", "restore");
      return RunInThisCheckout(["dotnet", "tool", "run", "compze-dbpool-service", ..arguments]);
   }

   ///<summary>Runs a command in the folder of this program's source file, where <c>dotnet tool</c> finds the checkout's tool manifest,<br/>
   /// and returns what it printed.</summary>
   static string RunInThisCheckout(params string[] commandLine)
   {
      var start = new ProcessStartInfo(commandLine[0])
      {
         UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true,
         WorkingDirectory = (string)AppContext.GetData("EntryPointFileDirectoryPath")!
      };
      foreach(var argument in commandLine.Skip(1)) start.ArgumentList.Add(argument);
      using var process = Process.Start(start)!;
      var errors = process.StandardError.ReadToEndAsync();
      var output = process.StandardOutput.ReadToEnd();
      process.WaitForExit();
      if(process.ExitCode != 0)
         throw new InvalidOperationException($"'{string.Join(' ', commandLine)}' failed with exit code {process.ExitCode}:{Environment.NewLine}{output}{errors.Result}");
      return output;
   }
}

///<summary>What the measurement reads of the JSON that a DbPool service's <c>status --json</c> prints: its SQL instances. The JSON has much<br/>
/// more, which the service's README lists.</summary>
sealed class StatusOfADbPoolService
{
   public required IReadOnlyList<SqlInstanceOfADbPoolService> Instances { get; init; }
}

///<summary>Reads <see cref="StatusOfADbPoolService"/>, its engines by name, as the service writes them.</summary>
[JsonSourceGenerationOptions(UseStringEnumConverter = true)]
[JsonSerializable(typeof(StatusOfADbPoolService))]
sealed partial class StatusJsonContext : JsonSerializerContext;

///<summary>A SQL instance a DbPool service's configuration names, as its <c>status --json</c> prints it.</summary>
sealed class SqlInstanceOfADbPoolService
{
   public required SqlEngine Engine { get; init; }

   ///<summary>The instance as the service names it, such as <c>MySQL at localhost:3306</c>.</summary>
   public required string Server { get; init; }

   ///<summary>Where the service reaches the instance: <c>host:port</c> for PostgreSQL and MySQL, SQL Server's data source. Null from a service<br/>
   /// of DbPool 0.28.1-alpha or earlier, which doesn't say.</summary>
   public string? Address { get; init; }

   ///<summary>Why the service doesn't own the instance, or null when it does.</summary>
   public string? WhyNotOwned { get; init; }

   internal bool IsOwned => WhyNotOwned is null;

   ///<summary>The instance as the measurement measures it, of the service at <paramref name="serviceAddress"/>.</summary>
   internal MeasuredServer AsMeasuredServer(string serviceAddress) =>
      new(Engine, Address ?? throw new InvalidOperationException($"The DbPool service at {serviceAddress} doesn't say where it reaches {Server}, as a service of DbPool 0.28.1-alpha or earlier doesn't: upgrade it."));
}

enum SqlEngine { PostgreSql, MySql, MicrosoftSql }

static class SqlEngines
{
   internal static string Name(this SqlEngine engine) => engine switch
   {
      SqlEngine.PostgreSql   => "PostgreSQL",
      SqlEngine.MySql        => "MySQL",
      SqlEngine.MicrosoftSql => "SQL Server",
      _                      => throw new ArgumentOutOfRangeException(nameof(engine), engine, "A DbPool service lends on three engines.")
   };
}

///<summary>A SQL server that a DbPool service owns, where the measurement logs in with the development credentials, those CI's servers have<br/>
/// too: <c>postgres</c>, <c>root</c> and <c>sa</c>, each with the password <c>Development!1</c>, and the Windows account of whoever<br/>
/// measures at a SQL Server on this machine, as the DbPool service's own configuration does by default.</summary>
sealed class MeasuredServer
{
   const string DevelopmentPassword = "Development!1";

   internal MeasuredServer(SqlEngine engine, string address)
   {
      Engine = engine;
      Address = address;
      Machine = ServerMachine.OfHost(HostOf(engine, address));
   }

   internal SqlEngine Engine { get; }

   ///<summary>Where the service reaches the server, as it names it: <c>host:port</c> for PostgreSQL and MySQL, SQL Server's data source,<br/>
   /// such as <c>localhost</c>.</summary>
   internal string Address { get; }

   internal ServerMachine Machine { get; }

   internal string MasterConnectionString => Engine switch
   {
      SqlEngine.PostgreSql => new NpgsqlConnectionStringBuilder { Host = HostOf(Engine, Address), Port = PortOf(Address), Database = "postgres", Username = "postgres", Password = DevelopmentPassword }.ConnectionString,
      SqlEngine.MySql => new MySqlConnectionStringBuilder { Server = HostOf(Engine, Address), Port = (uint)PortOf(Address), Database = "mysql", UserID = "root", Password = DevelopmentPassword }.ConnectionString,
      SqlEngine.MicrosoftSql when Machine.IsThisMachine => new SqlConnectionStringBuilder { DataSource = Address, InitialCatalog = "master", IntegratedSecurity = true, TrustServerCertificate = true }.ConnectionString,
      SqlEngine.MicrosoftSql => new SqlConnectionStringBuilder { DataSource = Address, InitialCatalog = "master", UserID = "sa", Password = DevelopmentPassword, TrustServerCertificate = true }.ConnectionString,
      _ => throw new ArgumentOutOfRangeException(nameof(Engine), Engine, "A DbPool service lends on three engines.")
   };

   ///<summary>The server as the DbPool service names it, such as <c>PostgreSQL at 192.168.0.11:5432</c>.</summary>
   public override string ToString() => $"{Engine.Name()} at {Address}";

   static string HostOf(SqlEngine engine, string address) => engine == SqlEngine.MicrosoftSql ? HostOfDataSource(address) : address[..address.LastIndexOf(':')];

   static int PortOf(string address) => int.Parse(address[(address.LastIndexOf(':') + 1)..], CultureInfo.InvariantCulture);

   ///<summary>The machine of a SQL Server data source, such as <c>tcp:192.168.0.11,1433</c> or <c>.\SQLEXPRESS</c>.</summary>
   static string HostOfDataSource(string dataSource)
   {
      var host = Regex.Replace(dataSource, "^(tcp|np|lpc):", "", RegexOptions.IgnoreCase).Split('\\', ',')[0];
      return host is "." or "(local)" or "(localdb)" ? "localhost" : host;
   }
}

///<summary>The machine a <see cref="MeasuredServer"/> runs on: this one, whose processes the measurement can read, or another.</summary>
sealed class ServerMachine
{
   ServerMachine(string name, bool isThisMachine)
   {
      Name = name;
      IsThisMachine = isThisMachine;
   }

   ///<summary>This machine's name, or the host the DbPool service reaches the other machine at, such as <c>192.168.0.11</c>.</summary>
   internal string Name { get; }

   internal bool IsThisMachine { get; }

   ///<summary>This machine when <paramref name="host"/> resolves to a loopback address or to one of this machine's own addresses.</summary>
   internal static ServerMachine OfHost(string host)
   {
      var thisMachinesAddresses = NetworkInterface.GetAllNetworkInterfaces().SelectMany(it => it.GetIPProperties().UnicastAddresses).Select(it => it.Address).ToHashSet();
      return Dns.GetHostAddresses(host).Any(it => IPAddress.IsLoopback(it) || thisMachinesAddresses.Contains(it))
                ? new ServerMachine(Environment.MachineName, isThisMachine: true)
                : new ServerMachine(host, isThisMachine: false);
   }
}

///<summary>What a server's own counter says of the writes it made durable, the cost that bounds a server on a slow disk.</summary>
sealed class DurableWrites
{
   internal DurableWrites(string counterQuery, string unit, long counterUnitsPerReportedUnit = 1)
   {
      CounterQuery = counterQuery;
      Unit = unit;
      CounterUnitsPerReportedUnit = counterUnitsPerReportedUnit;
   }

   internal string CounterQuery { get; }
   internal string Unit { get; }
   internal long CounterUnitsPerReportedUnit { get; }
}

sealed class DatabaseServerMeasurement(double runSeconds, int exitCode, string dbPoolService, string measuredOn, ServerWork[] servers)
{
   public double RunSeconds { get; } = runSeconds;
   public int ExitCode { get; } = exitCode;

   ///<summary>The address of the DbPool service whose servers were measured, such as <c>threadripper:7531</c>.</summary>
   public string DbPoolService { get; } = dbPoolService;

   ///<summary>The name of the machine the measurement ran on, whose processes it could read.</summary>
   public string MeasuredOn { get; } = measuredOn;

   public ServerWork[] Servers { get; } = servers;
}

[JsonSerializable(typeof(DatabaseServerMeasurement))]
sealed partial class MeasurementJsonContext : JsonSerializerContext;

///<summary>One server's counters and sampled peaks during a workload, before rounding them for display.</summary>
sealed class ServerWork
{
   ///<summary>The server's engine, such as <c>PostgreSQL</c>.</summary>
   public required string Server { get; init; }

   ///<summary>Where the DbPool service reaches the server, as it names it, such as <c>192.168.0.11:5432</c>.</summary>
   public required string ServerAddress { get; init; }

   ///<summary>The name of the machine that measured, when the server runs on it; else the host the server is reached at.</summary>
   public required string Machine { get; init; }

   public required bool OnThisMachine { get; init; }
   public long ConnectionsStarted { get; init; }
   public long? ConnectionsStartedOnDbPoolDatabases { get; init; }
   public int MostClients { get; init; }
   public int IdleAtMostClients { get; init; }
   public int ActiveAtMostClients { get; init; }
   public int MostDbPoolClients { get; init; }
   public int? ServerProcessesStarted { get; init; }
   public double? ServerProcessorSeconds { get; init; }

   ///<summary>Why <see cref="ServerProcessesStarted"/> and <see cref="ServerProcessorSeconds"/> weren't measured, or null when they were.</summary>
   public string? WhyServerProcessesWerentMeasured { get; init; }

   public double DurableWrites { get; init; }
   public required string DurableWriteUnit { get; init; }

   internal string TableRow() => FormattableString.Invariant(
      $"| {Server} at {ServerAddress} | {(OnThisMachine ? "this one" : "another")}, {Machine} | {ConnectionsStarted} | {ConnectionsStartedOnDbPoolDatabases?.ToString(CultureInfo.InvariantCulture) ?? "not counted"} | {MostClients} ({IdleAtMostClients} + {ActiveAtMostClients}) | {MostDbPoolClients} | {ServerProcessesStarted?.ToString(CultureInfo.InvariantCulture) ?? $"not measured: {WhyServerProcessesWerentMeasured}"} | {ServerProcessorSeconds?.ToString("0", CultureInfo.InvariantCulture) ?? "not measured"} | {DurableWrites:0} {DurableWriteUnit} |");
}

///<summary>One database server: samples its clients, and counts the physical connections it starts and the writes it makes durable.</summary>
sealed class ServerObserver
{
   readonly DbConnection _connection;
   readonly string _clientsQuery;
   readonly string _connectionsStartedQuery;
   readonly DurableWrites _durableWrites;
   long _connectionsStartedAtStart;
   long? _connectionsStartedOnDbPoolDatabasesAtStart;
   long _durableWritesAtStart;

   ServerObserver(MeasuredServer server, string programName, DbConnection connection, string clientsQuery, string connectionsStartedQuery, DurableWrites durableWrites)
   {
      Server = server;
      ProgramName = programName;
      _connection = connection;
      _clientsQuery = clientsQuery;
      _connectionsStartedQuery = connectionsStartedQuery;
      _durableWrites = durableWrites;
   }

   internal static ServerObserver Of(MeasuredServer server) => server.Engine switch
   {
      SqlEngine.PostgreSql => new ServerObserver(server, "postgres.exe", new NpgsqlConnection(server.MasterConnectionString), """
         SELECT datname, CASE WHEN state LIKE 'idle%' THEN 1 ELSE 0 END FROM pg_stat_activity
         WHERE backend_type = 'client backend' AND pid <> pg_backend_pid()
         """,
         //Each session established: pg_stat_database forgets the sessions of a database dropped since.
         """
         SELECT coalesce(sum(sessions), 0)::bigint, coalesce(sum(sessions) FILTER (WHERE datname ILIKE 'compze_dbpool_%'), 0)::bigint
         FROM pg_stat_database
         """,
         //On Windows, PostgreSQL writes its WAL with each write durable (wal_sync_method = open_datasync), so its fsyncs tell nothing.
         new DurableWrites("SELECT wal_bytes::bigint FROM pg_stat_wal", "MB of WAL", 1048576)),
      SqlEngine.MySql => new ServerObserver(server, "mysqld.exe", new MySqlConnection(server.MasterConnectionString), """
         SELECT PROCESSLIST_DB, CASE WHEN PROCESSLIST_COMMAND = 'Sleep' THEN 1 ELSE 0 END FROM performance_schema.threads
         WHERE TYPE = 'FOREGROUND' AND PROCESSLIST_ID IS NOT NULL AND PROCESSLIST_ID <> CONNECTION_ID()
           AND PROCESSLIST_COMMAND <> 'Daemon'
         """,
         //Each connection attempt, by any client to any database.
         "SELECT CAST(VARIABLE_VALUE AS SIGNED), NULL FROM performance_schema.global_status WHERE VARIABLE_NAME = 'Connections'",
         //What bounds MySQL in the tests: each fsync of InnoDB's data files and redo log, and of the binary log.
         new DurableWrites("""
            SELECT CAST(SUM(COUNT_MISC) AS SIGNED) FROM performance_schema.file_summary_by_event_name
            WHERE EVENT_NAME IN ('wait/io/file/innodb/innodb_data_file', 'wait/io/file/innodb/innodb_log_file', 'wait/io/file/sql/binlog')
            """, "fsyncs")),
      SqlEngine.MicrosoftSql => new ServerObserver(server, "sqlservr.exe", new SqlConnection(server.MasterConnectionString), """
         SELECT DB_NAME(database_id), CASE WHEN status IN ('sleeping','dormant') THEN 1 ELSE 0 END
         FROM sys.dm_exec_sessions WHERE is_user_process = 1 AND session_id <> @@SPID
         """,
         //Each login, by any client to any database: a connection taken from a client's pool logs in no more.
         """
         SELECT cntr_value, NULL FROM sys.dm_os_performance_counters
         WHERE counter_name = 'Logins/sec' AND object_name LIKE '%General Statistics%'
         """,
         new DurableWrites("SELECT cntr_value FROM sys.dm_os_performance_counters WHERE counter_name = 'Log Flushes/sec' AND instance_name = '_Total'",
                           "log flushes")),
      _ => throw new ArgumentOutOfRangeException(nameof(server), server.Engine, "A DbPool service lends on three engines.")
   };

   internal MeasuredServer Server { get; }

   ///<summary>The file name of the server's program, whose processes do its work on the machine it runs on.</summary>
   internal string ProgramName { get; }

   internal int MostClients { get; private set; }
   internal int IdleAtMostClients { get; private set; }
   internal int ActiveAtMostClients { get; private set; }
   internal int MostDbPoolClients { get; private set; }

   internal void Open() => _connection.Open();

   internal void ReadConnectionsStartedAtStart()
   {
      (_connectionsStartedAtStart, _connectionsStartedOnDbPoolDatabasesAtStart) = ReadConnectionsStarted();
      _durableWritesAtStart = ReadDurableWrites();
   }

   ///<summary>The server's work since <see cref="ReadConnectionsStartedAtStart"/>; with its processes' when it runs on this machine, whose<br/>
   /// server processes <paramref name="processors"/> read.</summary>
   internal ServerWork MeasureWork(ServerProcessesProcessorTime? processors)
   {
      var connections = ReadConnectionsStarted();
      var processes = Server.Machine.IsThisMachine ? processors!.Of(ProgramName) : default;
      return new ServerWork
      {
         Server = Server.Engine.Name(),
         ServerAddress = Server.Address,
         Machine = Server.Machine.Name,
         OnThisMachine = Server.Machine.IsThisMachine,
         ConnectionsStarted = connections.All - _connectionsStartedAtStart,
         ConnectionsStartedOnDbPoolDatabases = connections.OnDbPoolDatabases - _connectionsStartedOnDbPoolDatabasesAtStart,
         MostClients = MostClients,
         IdleAtMostClients = IdleAtMostClients,
         ActiveAtMostClients = ActiveAtMostClients,
         MostDbPoolClients = MostDbPoolClients,
         ServerProcessesStarted = processes.Seen ? processes.Started : null,
         ServerProcessorSeconds = processes.Seen ? processes.ProcessorTime.TotalSeconds : null,
         WhyServerProcessesWerentMeasured = !Server.Machine.IsThisMachine ? "on another machine"
                                          : !processes.Seen ? $"no {ProgramName} ran in session 0, where services run"
                                          : null,
         DurableWrites = (double)(ReadDurableWrites() - _durableWritesAtStart) / _durableWrites.CounterUnitsPerReportedUnit,
         DurableWriteUnit = _durableWrites.Unit
      };
   }

   long ReadDurableWrites()
   {
      using var command = _connection.CreateCommand();
      command.CommandText = _durableWrites.CounterQuery;
      return Convert.ToInt64(command.ExecuteScalar(), CultureInfo.InvariantCulture);
   }

   (long All, long? OnDbPoolDatabases) ReadConnectionsStarted()
   {
      using var command = _connection.CreateCommand();
      command.CommandText = _connectionsStartedQuery;
      using var reader = command.ExecuteReader();
      reader.Read();
      return (Convert.ToInt64(reader.GetValue(0), CultureInfo.InvariantCulture), reader.IsDBNull(1) ? null : Convert.ToInt64(reader.GetValue(1), CultureInfo.InvariantCulture));
   }

   internal void Sample(TextWriter log)
   {
      var sampledAt = DateTime.UtcNow;
      using var command = _connection.CreateCommand();
      command.CommandText = _clientsQuery;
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

      if(idle + active > MostClients) (MostClients, IdleAtMostClients, ActiveAtMostClients) = (idle + active, idle, active);
      MostDbPoolClients = Math.Max(MostDbPoolClients, dbPoolIdle + dbPoolActive);
      log.WriteLine(FormattableString.Invariant($"{sampledAt:O},{Server.Engine.Name()},{idle},{active},{dbPoolIdle},{dbPoolActive},{Server.Address},{Server.Machine.Name}"));
   }
}

///<summary>How long the whole machine's processors were busy, from <c>GetSystemTimes</c>: kernel and user time less idle time.</summary>
static class MachineProcessorTime
{
   internal static TimeSpan Busy()
   {
      if(!GetSystemTimes(out var idle, out var kernel, out var user)) throw new Win32Exception();
      return TimeSpan.FromTicks(kernel + user - idle); //The kernel time includes the idle time.
   }

   [DllImport("kernel32.dll", SetLastError = true)]
   static extern bool GetSystemTimes(out long idleTime, out long kernelTime, out long userTime);
}

///<summary>The processor time the processes of the servers' programs use while it runs, on this machine, those that start and<br/>
/// exit meanwhile included: PostgreSQL on Windows serves each connection in a process of its own. It reads the times of the<br/>
/// processes of session 0, where services run, from Windows' list of processes, <c>NtQuerySystemInformation</c>, which needs no<br/>
/// access to the processes themselves, as a service's are to a user who isn't an administrator, every few milliseconds on a<br/>
/// thread of its own. Reading session 0 alone takes under a millisecond, where every session's processes can take 30.</summary>
sealed class ServerProcessesProcessorTime : IDisposable
{
   readonly HashSet<string> _programNames;
   readonly Dictionary<(long ProcessId, long CreateTime), SeenProcess> _seen = [];
   readonly Thread _reader;
   volatile bool _stopping;
   IntPtr _buffer = Marshal.AllocHGlobal(BufferStartSize);
   int _bufferSize = BufferStartSize;
   ///<summary>SYSTEM_SESSION_PROCESS_INFORMATION: the session's id, the buffer's size and the buffer.</summary>
   readonly IntPtr _request = Marshal.AllocHGlobal(16);
   readonly Stopwatch _readingFor = Stopwatch.StartNew();

   const int BufferStartSize = 8 * 1024 * 1024;
   const int SystemSessionProcessInformation = 53;
   const int ServicesSession = 0;
   const uint StatusInfoLengthMismatch = 0xC0000004;
   const int MillisecondsBetweenReads = 5;

   internal int Reads { get; private set; }
   internal double MeanMillisecondsBetweenReads => _readingFor.Elapsed.TotalMilliseconds / Math.Max(1, Reads - 1);

   internal ServerProcessesProcessorTime(IEnumerable<string> programNames)
   {
      _programNames = new HashSet<string>(programNames, StringComparer.OrdinalIgnoreCase);
      Read(existedAtStart: true);
      _reader = new Thread(ReadUntilStopped) { IsBackground = true, Priority = ThreadPriority.AboveNormal, Name = "Reads the server processes' times" };
      _ = timeBeginPeriod(1);
      _reader.Start();
   }

   internal void Stop()
   {
      _stopping = true;
      _reader.Join();
      Read(existedAtStart: false);
   }

   internal IReadOnlyList<(long ProcessId, DateTime CreatedUtc, bool ExistedAtStart, TimeSpan ProcessorTime)> ProcessesOf(string programName) =>
      [.._seen.Where(it => string.Equals(it.Value.ProgramName, programName, StringComparison.OrdinalIgnoreCase))
              .Select(it => (it.Key.ProcessId, DateTime.FromFileTimeUtc(it.Key.CreateTime), it.Value.ExistedAtStart,
                             TimeSpan.FromTicks(it.Value.LastProcessorTime - it.Value.ProcessorTimeAtFirstRead)))];

   internal (bool Seen, int Started, TimeSpan ProcessorTime) Of(string programName)
   {
      var processes = _seen.Values.Where(it => string.Equals(it.ProgramName, programName, StringComparison.OrdinalIgnoreCase)).ToList();
      return (processes.Count != 0,
              processes.Count(it => !it.ExistedAtStart),
              TimeSpan.FromTicks(processes.Sum(it => it.LastProcessorTime - it.ProcessorTimeAtFirstRead)));
   }

   void ReadUntilStopped()
   {
      while(!_stopping)
      {
         Read(existedAtStart: false);
         Thread.Sleep(MillisecondsBetweenReads);
      }
   }

   void Read(bool existedAtStart)
   {
      uint status;
      while((status = QueryTheServicesSession()) == StatusInfoLengthMismatch)
      {
         Marshal.FreeHGlobal(_buffer);
         _bufferSize *= 2;
         _buffer = Marshal.AllocHGlobal(_bufferSize);
      }
      if(status != 0) throw new Win32Exception($"NtQuerySystemInformation failed with 0x{status:X8}");
      Reads++;

      var offset = 0;
      while(true)
      {
         var entry = _buffer + offset;
         //SYSTEM_PROCESS_INFORMATION on 64-bit Windows: CreateTime at 32, UserTime at 40, KernelTime at 48,
         //ImageName (a UNICODE_STRING: its length in bytes at 56, its buffer at 64) and UniqueProcessId at 80.
         var nameLength = (ushort)Marshal.ReadInt16(entry, 56);
         var namePointer = Marshal.ReadIntPtr(entry, 64);
         if(nameLength != 0 && namePointer != IntPtr.Zero)
         {
            var name = Marshal.PtrToStringUni(namePointer, nameLength / 2);
            if(_programNames.Contains(name))
            {
               var key = ((long)Marshal.ReadIntPtr(entry, 80), Marshal.ReadInt64(entry, 32));
               var processorTime = Marshal.ReadInt64(entry, 40) + Marshal.ReadInt64(entry, 48);
               if(_seen.TryGetValue(key, out var seen)) seen.LastProcessorTime = processorTime;
               else _seen[key] = new SeenProcess(name, existedAtStart, processorTimeAtFirstRead: existedAtStart ? processorTime : 0, processorTime);
            }
         }

         var next = Marshal.ReadInt32(entry, 0);
         if(next == 0) break;
         offset += next;
      }
   }

   uint QueryTheServicesSession()
   {
      Marshal.WriteInt32(_request, 0, ServicesSession);
      Marshal.WriteInt32(_request, 4, _bufferSize);
      Marshal.WriteIntPtr(_request, 8, _buffer);
      return NtQuerySystemInformation(SystemSessionProcessInformation, _request, 16, out _);
   }

   public void Dispose()
   {
      if(!_stopping) Stop();
      _ = timeEndPeriod(1);
      Marshal.FreeHGlobal(_buffer);
      Marshal.FreeHGlobal(_request);
   }

   sealed class SeenProcess(string programName, bool existedAtStart, long processorTimeAtFirstRead, long lastProcessorTime)
   {
      internal string ProgramName { get; } = programName;
      internal bool ExistedAtStart { get; } = existedAtStart;

      ///<summary>Zero for a process that started after the first read: all of its time counts.</summary>
      internal long ProcessorTimeAtFirstRead { get; } = processorTimeAtFirstRead;

      internal long LastProcessorTime { get; set; } = lastProcessorTime;
   }

   [DllImport("ntdll.dll")]
   static extern uint NtQuerySystemInformation(int informationClass, IntPtr information, int informationLength, out int returnLength);

   [DllImport("winmm.dll")]
   static extern uint timeBeginPeriod(uint milliseconds);

   [DllImport("winmm.dll")]
   static extern uint timeEndPeriod(uint milliseconds);
}

///<summary>Samples <c>pg_stat_activity</c> on a dedicated connection to identify the backends seen by the Windows process sampler.</summary>
sealed class PostgreSqlProcessKinds : IDisposable
{
   readonly NpgsqlConnection _connection;
   readonly Dictionary<long, List<PostgreSqlBackend>> _backendsByProcessId = [];
   readonly Thread _reader;
   readonly Stopwatch _readingFor = Stopwatch.StartNew();
   volatile bool _stopping;

   const int MillisecondsBetweenReads = 5;

   internal int Reads { get; private set; }
   internal double MeanMillisecondsBetweenReads => _readingFor.Elapsed.TotalMilliseconds / Math.Max(1, Reads - 1);

   internal PostgreSqlProcessKinds(string connectionString)
   {
      _connection = new NpgsqlConnection(connectionString);
      _connection.Open();
      _reader = new Thread(ReadUntilStopped) { IsBackground = true, Priority = ThreadPriority.AboveNormal, Name = "Reads PostgreSQL's kinds of processes" };
      _reader.Start();
   }

   ///<summary>Windows may reuse a pid. Match the closest backend start within one second of the process's creation.</summary>
   internal PostgreSqlBackend? BackendOf(long processId, DateTime createdUtc) =>
      _backendsByProcessId.TryGetValue(processId, out var backends)
         ? backends.Where(it => Math.Abs((it.StartedUtc - createdUtc).TotalSeconds) < 1).MinBy(it => (it.StartedUtc - createdUtc).Duration())
         : null;

   internal void Stop()
   {
      _stopping = true;
      _reader.Join();
   }

   void ReadUntilStopped()
   {
      using var command = new NpgsqlCommand("""
                                            SELECT pid, backend_type, backend_start, COALESCE(application_name, ''), COALESCE(left(query, 200), '')
                                            FROM pg_stat_activity WHERE backend_start IS NOT NULL AND backend_type IS NOT NULL
                                            """, _connection);
      command.Prepare();
      while(!_stopping)
      {
         using(var reader = command.ExecuteReader())
            while(reader.Read())
            {
               var processId = (long)reader.GetInt32(0);
               var startedUtc = reader.GetFieldValue<DateTime>(2).ToUniversalTime();
               if(!_backendsByProcessId.TryGetValue(processId, out var backends)) _backendsByProcessId[processId] = backends = [];
               var backend = backends.Find(it => it.StartedUtc == startedUtc);
               if(backend == null) backends.Add(backend = new PostgreSqlBackend(startedUtc, reader.GetString(1)));
               backend.Observe(reader.GetString(3), reader.GetString(4));
            }
         Reads++;
         Thread.Sleep(MillisecondsBetweenReads);
      }
   }

   public void Dispose()
   {
      if(!_stopping) Stop();
      _connection.Dispose();
   }
}

///<summary>A backend's identity across samples. PostgreSQL gives the current statement for an active client and the last one for an idle client.</summary>
sealed class PostgreSqlBackend(DateTime startedUtc, string backendType)
{
   const string ClientBackend = "client backend";
   readonly string _backendType = backendType;
   string _application = "";
   string _lastStatement = "";
   readonly HashSet<string> _lockStatements = [];
   readonly HashSet<string> _otherStatements = [];

   internal DateTime StartedUtc { get; } = startedUtc;

   bool IsUnnamedClient => _backendType == ClientBackend && _application.Length == 0;
   internal string Kind => _backendType != ClientBackend ? _backendType
                         : !IsUnnamedClient ? $"{ClientBackend}: {_application}"
                         : _lockStatements.Count > 0 ? "unnamed client, sampled lock-related SQL"
                         : "unnamed client, no lock-related SQL sampled";

   internal void Observe(string application, string statement)
   {
      if(application.Length != 0 && _application.Length == 0) _application = application;
      if(!IsUnnamedClient || statement == _lastStatement) return;
      _lastStatement = statement;
      if(string.IsNullOrWhiteSpace(statement)) return;
      var statements = MentionsALock(statement) ? _lockStatements : _otherStatements;
      statements.Add(AbbreviatedSql(statement));
   }

   static bool MentionsALock(string statement) =>
      statement.Contains("advisory", StringComparison.OrdinalIgnoreCase)
      || statement.Contains("DatabaseProcessLockHolder", StringComparison.OrdinalIgnoreCase)
      || statement.Contains("pg_locks", StringComparison.OrdinalIgnoreCase);

   static string AbbreviatedSql(string statement)
   {
      var withoutValues = Regex.Replace(statement, @"'(?:''|[^'])*(?:'|$)|(?<![\w$])-?\b\d+\b", "?");
      return Regex.Replace(withoutValues, @"\s+", " ").Trim();
   }

   internal static void WriteLockRelatedStatements(TextWriter summary, IEnumerable<PostgreSqlBackend> backends)
   {
      var clients = backends.Where(it => it.IsUnnamedClient && it._lockStatements.Count > 0).ToArray();
      if(clients.Length == 0) return;
      summary.WriteLine();
      summary.WriteLine($"SQL sampled on the {clients.Length} unnamed clients with lock-related SQL. Each row counts distinct clients. A client may appear on several rows.");
      summary.WriteLine("| SQL | Most common statements (up to five per group, first 200 characters sampled) | Clients |");
      summary.WriteLine("|---|---|---:|");
      WriteMostCommon("Lock-related", clients.SelectMany(it => it._lockStatements));
      WriteMostCommon("Other", clients.SelectMany(it => it._otherStatements));

      void WriteMostCommon(string group, IEnumerable<string> statements)
      {
         foreach(var (sql, clientsSeen) in statements.CountBy(it => it).OrderByDescending(it => it.Value).ThenBy(it => it.Key, StringComparer.Ordinal).Take(5))
            summary.WriteLine($"| {group} | `{sql.Replace("|", "\\|").Replace("`", "'")}` | {clientsSeen} |");
      }
   }
}
