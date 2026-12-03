using System.Globalization;
using System.Net;
using Compze.Contracts;
using Compze.DbPool.ServiceClient._internal;

namespace Compze.DbPool.ServiceClient._private;

///<summary>Where the pools of this process find the DbPool service they reserve their databases from: the address of the registry server the<br/>
/// service runs, from the environment variable <see cref="EnvironmentVariable"/>, such as <c>threadripper:7531</c>, or<br/>
/// <see cref="OnThisMachine"/> when it isn't set.</summary>
static class DbPoolServiceAddress
{
   internal const string EnvironmentVariable = "COMPOSABLE_DBPOOL_SERVICE";

   ///<summary>Where a service on this machine listens with the default port.</summary>
   static EndPoint OnThisMachine => new IPEndPoint(IPAddress.Loopback, DbPoolServiceRegistry.DefaultPort);

   ///<summary>The address of the registry server of the service this process reserves from.</summary>
   internal static EndPoint OfThisProcess() =>
      Environment.GetEnvironmentVariable(EnvironmentVariable) is { Length: > 0 } address ? Parse(address) : OnThisMachine;

   ///<summary>An address as <c>host:port</c>, where the host is a name or an IP address.</summary>
   internal static EndPoint Parse(string address)
   {
      if(IPEndPoint.TryParse(address, out var ipEndPoint) && ipEndPoint.Port != 0) return ipEndPoint;
      var portStartsAt = address.LastIndexOf(':', StringComparison.Ordinal);
      Contract.Argument.Assert(portStartsAt > 0 && int.TryParse(address[(portStartsAt + 1)..], NumberStyles.None, CultureInfo.InvariantCulture, out _),
                      () => $"{EnvironmentVariable} is '{address}', which is no address of a DbPool service's registry server: write it as host:port, such as threadripper:7531.");
      return new DnsEndPoint(address[..portStartsAt], int.Parse(address[(portStartsAt + 1)..], CultureInfo.InvariantCulture));
   }
}
