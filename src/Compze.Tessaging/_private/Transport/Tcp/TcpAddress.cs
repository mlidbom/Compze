using System.Net;
using Compze.Internals.Contracts;
using Compze.Tessaging.Endpoints.Discovery;

namespace Compze.Tessaging._private.Transport.Tcp;

///<summary>The TCP transport's <see cref="EndpointAddress"/> scheme: <c>compze.tcp://&lt;host&gt;:&lt;port&gt;</c>.<br/>
/// A client can give a host name or an IP address. A server announces the IP address it listens on and the port the<br/>
/// operating system picked for it.</summary>
static class TcpAddress
{
   ///<summary>The URI scheme identifying an address served by the TCP transport.</summary>
   const string Scheme = "compze.tcp";

   ///<summary>Asserts that a server can listen on <paramref name="listenAddress"/>: the address it listens on is the address it<br/>
   /// announces, so it can't be one that stands for every network interface of this machine.</summary>
   public static void AssertValidListenAddress(IPAddress listenAddress) =>
      Argument.Assert(!listenAddress.Equals(IPAddress.Any) && !listenAddress.Equals(IPAddress.IPv6Any),
                      $"The TCP transport cannot listen on {listenAddress}: that stands for every network interface of this machine, and the address listened on is the address the endpoint announces, which nothing could connect to. Declare the one address of this machine the endpoint is to be reached at.");

   ///<summary>The <see cref="EndpointAddress"/> a server listening at <paramref name="listenAddress"/> publishes for clients to connect to.</summary>
   public static EndpointAddress CreateServerAddress(IPEndPoint listenAddress) => new(new Uri($"{Scheme}://{listenAddress}"));

   ///<summary>The host and port to connect to for <paramref name="address"/>. A host name is resolved at connect time.</summary>
   public static EndPoint GetEndPoint(EndpointAddress address)
   {
      Argument.Assert(address.Uri.Scheme == Scheme);
      return IPAddress.TryParse(address.Uri.DnsSafeHost, out var ipAddress)
                ? new IPEndPoint(ipAddress, address.Uri.Port)
                : new DnsEndPoint(address.Uri.IdnHost, address.Uri.Port);
   }
}
