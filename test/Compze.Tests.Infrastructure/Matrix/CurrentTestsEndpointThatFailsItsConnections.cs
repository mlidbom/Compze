using System.Net;
using Compze.Internals.Testing;
using Compze.Tessaging.Hosting.Testing;

namespace Compze.Tests.Infrastructure.Matrix;

///<summary>An <see cref="IEndpointThatFailsItsConnections"/> on the current test's transport.</summary>
public static class CurrentTestsEndpointThatFailsItsConnections
{
   ///<summary>Starts listening at an address of the current test's transport: a named pipe, or a port on the loopback address.</summary>
   public static IEndpointThatFailsItsConnections Listening(ConnectionFailure failure, Action? asEachClientConnects = null) => TestEnv.Transport switch
   {
      Transport.NamedPipes => IEndpointThatFailsItsConnections.ListeningOnANamedPipe(failure, asEachClientConnects),
      Transport.Tcp        => IEndpointThatFailsItsConnections.ListeningOverTcp(IPAddress.Loopback, failure, asEachClientConnects),
      _                    => throw new NotSupportedException($"No endpoint that fails its connections listens on {TestEnv.Transport}.")
   };
}
