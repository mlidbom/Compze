using System.Net;
using Compze.Internals.Testing;
using Compze.Tessaging.Hosting.Testing;

namespace Compze.Tests.Infrastructure.Matrix;

///<summary>An <see cref="IConnectionFailingEndpoint"/> on the current test's transport.</summary>
public static class CurrentTestsConnectionFailingEndpoint
{
   ///<summary>Starts listening at an address of the current test's transport: a named pipe, or a port on the loopback address.</summary>
   public static IConnectionFailingEndpoint Listening(ConnectionFailure failure, Action? onClientConnected = null) => TestEnv.Transport switch
   {
      Transport.NamedPipes => IConnectionFailingEndpoint.StartListeningOnNamedPipe(failure, onClientConnected),
      Transport.Tcp        => IConnectionFailingEndpoint.StartListeningOnTcp(IPAddress.Loopback, failure, onClientConnected),
      _                    => throw new NotSupportedException($"No endpoint that fails its connections listens on {TestEnv.Transport}.")
   };
}
