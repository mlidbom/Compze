using Compze.Tests.Infrastructure.Matrix;
using System.Net;
using Compze.Internals.Testing;
using Compze.Tessaging.Hosting.Testing;

namespace Compze.Tessaging.Tests.Infrastructure.Matrix;

///<summary>An <see cref="IConnectionFailingEndpoint"/> on the current test's transport.</summary>
public static class MatrixConnectionFailingEndpoint
{
   ///<summary>Starts listening at an address of the current test's transport: a named pipe, or a port on the loopback address.</summary>
   public static IConnectionFailingEndpoint StartListening(ConnectionFailure failure, Action? onClientConnected = null) => TestEnv.Transport switch
   {
      MatrixTransport.NamedPipes => IConnectionFailingEndpoint.StartListeningOnNamedPipe(failure, onClientConnected),
      MatrixTransport.Tcp        => IConnectionFailingEndpoint.StartListeningOnTcp(IPAddress.Loopback, failure, onClientConnected),
      _                    => throw new NotSupportedException($"No endpoint that fails its connections listens on {TestEnv.Transport}.")
   };
}
