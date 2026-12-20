using System.Net;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tessaging.Hosting.Testing._private;
using Compze.Tessaging._internal.Transport;

namespace Compze.Tessaging.Hosting.Testing;

///<summary>Stands in for an endpoint whose connections fail, so that a test can specify what its client does then. It<br/>
/// listens on the transport the test chooses, as an endpoint of that transport does, and fails each connection a client<br/>
/// opens to it in the way the test chose: a <see cref="ConnectionFailure"/>. A client connects to its <see cref="Address"/><br/>
/// as to any endpoint's.</summary>
///<remarks>It serves nothing: no client ever gets a response from it.<br/>
/// Disposing it stops it listening, ends what it does to the connections it has, and throws what failed meanwhile, such as<br/>
/// the test's own <c>asEachClientConnects</c>. A later disposal does nothing.</remarks>
public interface IEndpointThatFailsItsConnections : IAsyncDisposable
{
   ///<summary>Where it listens: the address a client connects to, as to any endpoint's.</summary>
   EndpointAddress Address { get; }

   ///<summary>Listens on a named pipe of its own, as an endpoint of the named-pipe transport does, and fails each connection a<br/>
   /// client opens to it as <paramref name="failure"/> says.</summary>
   ///<param name="failure">How it fails each connection.</param>
   ///<param name="asEachClientConnects">Called as each client connects, before its connection fails: the moment for a test<br/>
   /// to act, such as ending the process the client would otherwise have reached. Calls for different connections can run<br/>
   /// at the same time.</param>
   static IEndpointThatFailsItsConnections ListeningOnANamedPipe(ConnectionFailure failure, Action? asEachClientConnects = null)
   {
      //review-naming: IEndpointThatFailsItsConnections, ListeningOnANamedPipe and asEachClientConnects.
      return new EndpointThatFailsItsConnections(ConnectionListenerOutsideAnyEndpoint.OnANamedPipe(), failure, asEachClientConnects);
   }

   ///<summary>Listens on <paramref name="listenOn"/>, at a port the operating system picks, as an endpoint of the TCP transport<br/>
   /// does, and fails each connection a client opens to it as <paramref name="failure"/> says.</summary>
   ///<param name="listenOn">An address of this machine that the client can connect to, such as <see cref="IPAddress.Loopback"/>.<br/>
   /// Not one that stands for every network interface, such as <see cref="IPAddress.Any"/>: the address it listens on is its<br/>
   /// <see cref="Address"/>.</param>
   ///<param name="failure">How it fails each connection.</param>
   ///<param name="asEachClientConnects">Called as each client connects, before its connection fails: the moment for a test<br/>
   /// to act, such as ending the process the client would otherwise have reached. Calls for different connections can run<br/>
   /// at the same time.</param>
   static IEndpointThatFailsItsConnections ListeningOverTcp(IPAddress listenOn, ConnectionFailure failure, Action? asEachClientConnects = null)
   {
      //review-naming: ListeningOverTcp parallels ListeningOnANamedPipe.
      return new EndpointThatFailsItsConnections(ConnectionListenerOutsideAnyEndpoint.OverTcp(listenOn), failure, asEachClientConnects);
   }
}
