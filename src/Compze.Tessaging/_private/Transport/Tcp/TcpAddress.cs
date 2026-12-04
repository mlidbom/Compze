using System.Net;
using Compze.Contracts;
using Compze.Tessaging.Endpoints.Discovery;

namespace Compze.Tessaging._private.Transport.Tcp;

///<summary>The TCP transport's <see cref="EndpointAddress"/> scheme: <c>compze.tcp://&lt;host&gt;:&lt;port&gt;</c>.<br/>
/// A client can give a host name or an IP address. A server announces the IP address it listens on and the port the<br/>
/// operating system picked for it.</summary>
static class TcpAddress
{
   ///<summary>The URI scheme identifying an address served by the TCP transport.</summary>
   const string Scheme = "compze.tcp";

   ///<summary>The <see cref="EndpointAddress"/> a server listening at <paramref name="listeningAt"/> publishes for clients to connect to.</summary>
   public static EndpointAddress CreateAddressOfServerListeningAt(IPEndPoint listeningAt) => new(new Uri($"{Scheme}://{listeningAt}"));

   ///<summary>The host and port to connect to for <paramref name="address"/>. A host name is resolved at connect time.</summary>
   public static EndPoint EndPointFrom(EndpointAddress address)
   {
      Argument.Assert(address.Uri.Scheme == Scheme);
      return IPAddress.TryParse(address.Uri.DnsSafeHost, out var ipAddress)
                ? new IPEndPoint(ipAddress, address.Uri.Port)
                : new DnsEndPoint(address.Uri.IdnHost, address.Uri.Port);
   }
}
