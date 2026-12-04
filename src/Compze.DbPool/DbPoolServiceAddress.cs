using System.Globalization;
using System.Net;
using Compze.Contracts;

namespace Compze.DbPool;

///<summary>Where a DbPool service runs: the host and port of the registry server it runs, through which the PostgreSQL, MySQL and SQL Server<br/>
/// pools find it, such as <c>threadripper:7531</c>. A pool registered with one reserves from that service, whatever the environment variable<br/>
/// <c>COMPOSABLE_DBPOOL_SERVICE</c>, which names the service otherwise, says.</summary>
public sealed class DbPoolServiceAddress : IEquatable<DbPoolServiceAddress>
{
   const int DefaultPort = 7531;

   DbPoolServiceAddress(string host, int port)
   {
      Host = host;
      Port = port;
   }

   ///<summary>The service at port <paramref name="port"/> of the machine <paramref name="host"/>, a name or an IP address.</summary>
   public static DbPoolServiceAddress At(string host, int port)
   {
      Contract.Argument.Assert(!string.IsNullOrWhiteSpace(host), () => "A DbPool service's host is a machine's name or IP address, such as threadripper.");
      Contract.Argument.Assert(port is > IPEndPoint.MinPort and <= IPEndPoint.MaxPort, () => $"A DbPool service's port is from 1 to {IPEndPoint.MaxPort}, such as {DefaultPort}: not {port}.");
      return new DbPoolServiceAddress(host, port);
   }

   ///<summary>The address <paramref name="hostAndPort"/> names, written as <c>host:port</c>, such as <c>threadripper:7531</c>, <c>192.168.0.11:7531</c><br/>
   /// or <c>[::1]:7531</c>.</summary>
   public static DbPoolServiceAddress Parse(string hostAndPort)
   {
      Contract.Argument.NotNull(hostAndPort);
      if(IPEndPoint.TryParse(hostAndPort, out var ipEndPoint))
      {
         Contract.Argument.Assert(ipEndPoint.Port != 0, () => NoAddress(hostAndPort));
         return At(ipEndPoint.Address.ToString(), ipEndPoint.Port);
      }

      var portStartsAt = hostAndPort.LastIndexOf(':', StringComparison.Ordinal);
      Contract.Argument.Assert(portStartsAt > 0 && int.TryParse(hostAndPort[(portStartsAt + 1)..], NumberStyles.None, CultureInfo.InvariantCulture, out _), () => NoAddress(hostAndPort));
      return At(hostAndPort[..portStartsAt], int.Parse(hostAndPort[(portStartsAt + 1)..], CultureInfo.InvariantCulture));

      static string NoAddress(string hostAndPort) => $"'{hostAndPort}' is no address of a DbPool service: write it as host:port, such as threadripper:{DefaultPort}.";
   }

   ///<summary>Where a service on this machine listens unless it is configured otherwise: <c>127.0.0.1:7531</c>.</summary>
   public static DbPoolServiceAddress OnThisMachine { get; } = new(IPAddress.Loopback.ToString(), DefaultPort);

   ///<summary>The machine's name or IP address.</summary>
   public string Host { get; }

   ///<summary>The port of the service's registry server on that machine.</summary>
   public int Port { get; }

   ///<summary>Whether the address is of this machine: a loopback address, <c>localhost</c>, or this machine's name.</summary>
   internal bool IsOfThisMachine => IPAddress.TryParse(Host, out var address)
                                       ? IPAddress.IsLoopback(address)
                                       : Host.Equals("localhost", StringComparison.OrdinalIgnoreCase) || Host.Equals(Environment.MachineName, StringComparison.OrdinalIgnoreCase);

   ///<summary>The address as the networking of .NET takes it.</summary>
   internal EndPoint EndPoint => IPAddress.TryParse(Host, out var address) ? new IPEndPoint(address, Port) : new DnsEndPoint(Host, Port);

   ///<summary>The address as <c>host:port</c>, as <see cref="Parse"/> reads it.</summary>
   public override string ToString() => IPAddress.TryParse(Host, out var address) ? new IPEndPoint(address, Port).ToString() : $"{Host}:{Port.ToString(CultureInfo.InvariantCulture)}";

   ///<summary>Whether <paramref name="other"/> is the same address: the same port of the same host, its name compared ignoring case.</summary>
   public bool Equals(DbPoolServiceAddress? other) => other is not null && Port == other.Port && Host.Equals(other.Host, StringComparison.OrdinalIgnoreCase);

   public override bool Equals(object? obj) => Equals(obj as DbPoolServiceAddress);

   public override int GetHashCode() => HashCode.Combine(StringComparer.OrdinalIgnoreCase.GetHashCode(Host), Port);
}
