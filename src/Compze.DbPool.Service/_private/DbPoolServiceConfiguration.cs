using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Compze.DbPool.ServiceClient._internal;
using Compze.DbPool.ServiceClient._internal.Protocol;

namespace Compze.DbPool.Service._private;

///<summary>How a <see cref="DbPoolService"/> runs: where the pools on the network reach it, and which SQL instances it owns. The service<br/>
/// reads it from its configuration file when it starts (<see cref="FromFile"/>), so a change takes a restart.</summary>
sealed partial class DbPoolServiceConfiguration
{
   ///<summary>The pool of every service a configuration file describes: the one pool a SQL instance has.</summary>
   internal const string DefaultPoolName = "compze_dbpool";

   ///<summary>The IP address of this machine that the machines whose pools use the service can connect to: the one the service tells, as in<br/>
   /// its address file. A loopback address, such as 127.0.0.1, serves the pools of this machine alone: the service listens on that address<br/>
   /// alone. Any other has it listen on every address of this machine (<see cref="WhereItListens"/>).</summary>
   internal required IPAddress ListenOn { get; init; }

   ///<summary>The port the service listens at: with the machine's name, it is the one address a test process is configured with, as<br/>
   /// <c>192.168.0.11:7531</c> in a test project's build property <c>CompzeDbPoolService</c>. 7531 unless configured otherwise, where a test<br/>
   /// process finds a service on its own machine when its project names none. Port 0 has the operating system pick a free one, which<br/>
   /// <see cref="DbPoolService.Address"/> tells.</summary>
   internal int Port { get; init; } = DbPoolServiceProjectSetting.DefaultPort;

   ///<summary>Where the service listens: at <see cref="Port"/> of <see cref="ListenOn"/> when no other machine is to reach the service, else of<br/>
   /// every address of this machine, IPv6 and IPv4 alike, so that a machine's name that resolves to its IPv6 addresses first connects at once.</summary>
   internal IPEndPoint WhereItListens => new(IPAddress.IsLoopback(ListenOn) ? ListenOn
                                             : Socket.OSSupportsIPv6 ? IPAddress.IPv6Any
                                             : IPAddress.Any,
                                             Port);

   ///<summary>The name of the pool of databases the service owns on each SQL instance: its databases' names start with it, and the lock on<br/>
   /// the instance that makes it the only service lending them is named after it. Letters a-z, digits and underscores, starting with a<br/>
   /// letter, at most 40 characters.</summary>
   ///<remarks>A configuration file can't name a pool: every service a consumer starts has the <see cref="DefaultPoolName"/>, so it takes the<br/>
   /// same lock on an instance as any other, and a second service on the instance refuses to start. Only the service's own specifications<br/>
   /// name another pool, so that their services run beside the one that owns the instances, on the same servers, touching none of its<br/>
   /// databases.</remarks>
   internal string PoolName { get; init; } = DefaultPoolName;

   ///<summary>The master connection string of the PostgreSQL instance the service owns, or null for none: a login that may create and drop<br/>
   /// databases, to the <c>postgres</c> database. The pools connect to their databases with it too, so its host must be one they can reach.</summary>
   internal string? PostgreSql { get; init; }

   ///<summary>The master connection string of the MySQL instance the service owns, or null for none: see <see cref="PostgreSql"/>.</summary>
   internal string? MySql { get; init; }

   ///<summary>The master connection string of the SQL Server instance the service owns, or null for none: see <see cref="PostgreSql"/>.</summary>
   internal string? MicrosoftSql { get; init; }

   ///<summary>How many databases of its pool the service may have on each instance. Once that many exist, those it found as it started<br/>
   /// included, and none is ready, a reservation waits for one.</summary>
   internal int MaximumNumberOfDatabases { get; init; } = 100;

   ///<summary>How long a pool's request waits for the service to own the instance, and a reservation for a database to be ready, before the<br/>
   /// service refuses it: 30 seconds unless configured otherwise, and at most <see cref="LongestAPoolMayWait"/>.</summary>
   internal TimeSpan HowLongAPoolWaits { get; init; } = DefaultWait;

   static readonly TimeSpan DefaultWait = TimeSpan.FromSeconds(30);

   ///<summary>The longest a request may wait at the service: 35 seconds. A pool waits <see cref="DbPoolServiceWire.PatienceForAnAnswer"/>,<br/>
   /// 45 seconds, for the answer; a request that waited longer would have no time left to be answered.</summary>
   static readonly TimeSpan LongestAPoolMayWait = DbPoolServiceWire.PatienceForAnAnswer - TimeSpan.FromSeconds(10);

   ///<summary>The configuration in the JSON file <paramref name="file"/>, whose properties are named as this class's are, for a service of the<br/>
   /// pool <paramref name="poolName"/>: the <see cref="DefaultPoolName"/>, but for a service the specifications start.</summary>
   internal static DbPoolServiceConfiguration FromFile(FileInfo file, string poolName)
   {
      using var stream = file.OpenRead();
      var read = JsonSerializer.Deserialize<ConfigurationFile>(stream, HowTheFileIsRead) ?? throw new InvalidOperationException($"{file.FullName} holds no configuration: it is null.");
      return new DbPoolServiceConfiguration
             {
                ListenOn = IPAddress.Parse(read.ListenOn ?? throw new InvalidOperationException($"{file.FullName} names no {nameof(ListenOn)} address.")),
                Port = read.Port ?? DbPoolServiceProjectSetting.DefaultPort,
                PoolName = poolName,
                PostgreSql = read.PostgreSql,
                MySql = read.MySql,
                MicrosoftSql = read.MicrosoftSql,
                MaximumNumberOfDatabases = read.MaximumNumberOfDatabases ?? 100,
                HowLongAPoolWaits = read.HowLongAPoolWaits ?? DefaultWait
             }.AssertValid();
   }

   ///<summary>Property names in any case, and comments, which the file the service writes to be filled in has. A property the file doesn't<br/>
   /// know, such as the <c>PoolName</c> and <c>RegistryServerPort</c> that earlier versions read, is refused: it would otherwise be ignored<br/>
   /// silently.</summary>
   static readonly JsonSerializerOptions HowTheFileIsRead = new()
   {
      PropertyNameCaseInsensitive = true,
      ReadCommentHandling = JsonCommentHandling.Skip,
      AllowTrailingCommas = true,
      UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
   };

   internal DbPoolServiceConfiguration AssertValid()
   {
      if(!PoolNamePattern().IsMatch(PoolName))
         throw new ArgumentException($"The pool name '{PoolName}' isn't one: letters a-z, digits and underscores, starting with a letter, at most 40 characters.");
      if(MaximumNumberOfDatabases <= 0) throw new ArgumentException($"{nameof(MaximumNumberOfDatabases)} is {MaximumNumberOfDatabases}: a service lends at least one database.");
      if(HowLongAPoolWaits <= TimeSpan.Zero || HowLongAPoolWaits > LongestAPoolMayWait)
         throw new ArgumentException($"A pool may wait at most {LongestAPoolMayWait.TotalSeconds} seconds at the service, not {HowLongAPoolWaits.TotalSeconds}: a pool waits {DbPoolServiceWire.PatienceForAnAnswer.TotalSeconds} seconds for an answer.");
      if(Port is < 0 or > 65535) throw new ArgumentException($"{nameof(Port)} is {Port}: a port is from 0 to 65535, 0 for one the system chooses.");
      return this;
   }

   [GeneratedRegex("^[a-z][a-z0-9_]{0,39}$")]
   private static partial Regex PoolNamePattern();

   ///<summary>The configuration file as read: every property optional, so that what is missing is reported by name.</summary>
#pragma warning disable CA1812 // Instantiated by System.Text.Json, which reads the file into it.
   sealed class ConfigurationFile
   {
      public string? ListenOn { get; init; }
      public int? Port { get; init; }
      public string? PostgreSql { get; init; }
      public string? MySql { get; init; }
      public string? MicrosoftSql { get; init; }
      public int? MaximumNumberOfDatabases { get; init; }
      public TimeSpan? HowLongAPoolWaits { get; init; }
   }
#pragma warning restore CA1812
}
