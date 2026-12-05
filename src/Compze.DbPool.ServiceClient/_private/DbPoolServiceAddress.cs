using System.Globalization;
using System.Net;
using Compze.DbPool.ServiceClient._internal;

namespace Compze.DbPool.ServiceClient._private;

///<summary>Where a DbPool service runs: the host and port it listens at, where the PostgreSQL, MySQL and SQL Server pools reach it, such as<br/>
/// <c>192.168.0.11:7531</c>: what a <see cref="ConfiguredDbPoolService"/> names.</summary>
sealed class DbPoolServiceAddress : IEquatable<DbPoolServiceAddress>
{
   DbPoolServiceAddress(string host, int port)
   {
      Host = host;
      Port = port;
   }

   ///<summary>The service at port <paramref name="port"/> of the machine <paramref name="host"/>, a name or an IP address.</summary>
   internal static DbPoolServiceAddress At(string host, int port)
   {
      if(string.IsNullOrWhiteSpace(host)) throw new ArgumentException("A DbPool service's host is a machine's name or IP address, such as threadripper.", nameof(host));
      if(port is <= IPEndPoint.MinPort or > IPEndPoint.MaxPort) throw new ArgumentOutOfRangeException(nameof(port), port, $"A DbPool service's port is from 1 to {IPEndPoint.MaxPort}, such as {DbPoolServiceProjectSetting.DefaultPort}: not {port}.");
      return new DbPoolServiceAddress(host, port);
   }

   ///<summary>The address <paramref name="hostAndPort"/> names, written as <c>host:port</c>, such as <c>threadripper:7531</c>, <c>192.168.0.11:7531</c><br/>
   /// or <c>[::1]:7531</c>.</summary>
   internal static DbPoolServiceAddress Parse(string hostAndPort)
   {
      ArgumentNullException.ThrowIfNull(hostAndPort);
      if(IPEndPoint.TryParse(hostAndPort, out var ipEndPoint))
      {
         if(ipEndPoint.Port == 0) throw new ArgumentException(NoAddress(hostAndPort), nameof(hostAndPort));
         return At(ipEndPoint.Address.ToString(), ipEndPoint.Port);
      }

      var portStartsAt = hostAndPort.LastIndexOf(':', StringComparison.Ordinal);
      if(portStartsAt <= 0 || !int.TryParse(hostAndPort[(portStartsAt + 1)..], NumberStyles.None, CultureInfo.InvariantCulture, out _)) throw new ArgumentException(NoAddress(hostAndPort), nameof(hostAndPort));
      return At(hostAndPort[..portStartsAt], int.Parse(hostAndPort[(portStartsAt + 1)..], CultureInfo.InvariantCulture));

      static string NoAddress(string hostAndPort) => $"'{hostAndPort}' is no address of a DbPool service: write it as host:port, such as 192.168.0.11:{DbPoolServiceProjectSetting.DefaultPort}.";
   }

   ///<summary>Where a service on this machine listens unless it is configured otherwise: <c>127.0.0.1:7531</c>.</summary>
   internal static DbPoolServiceAddress OnThisMachine { get; } = new(IPAddress.Loopback.ToString(), DbPoolServiceProjectSetting.DefaultPort);

   ///<summary>The machine's name or IP address.</summary>
   internal string Host { get; }

   ///<summary>The port the service listens at on that machine.</summary>
   internal int Port { get; }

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
