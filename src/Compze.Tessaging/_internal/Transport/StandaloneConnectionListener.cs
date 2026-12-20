using System.Net;
using Compze.Threading.Tasks;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tessaging._private.SystemBX.ThreadingBX;
using Compze.Tessaging._private.Transport.FramedConnections;
using Compze.Tessaging._private.Transport.NamedPipes;
using Compze.Tessaging._private.Transport.Tcp;

namespace Compze.Tessaging._internal.Transport;

///<summary>Listens for connections without an endpoint, using the same transport as an endpoint.<br/>
/// The testing host uses it to simulate an endpoint. Failures that would stop an endpoint are recorded in<br/>
/// <see cref="FatalAcceptFailures"/>.</summary>
sealed class StandaloneConnectionListener : IAsyncDisposable
{
   readonly FatalFailures _fatalAcceptFailures = new();
   readonly TaskRunnerRegistrar.TaskRunnerCore _taskRunner;
   readonly IConnectionListener _listener;

   StandaloneConnectionListener(Func<ITaskRunner, IConnectionListener> createListener)
   {
      _taskRunner = new TaskRunnerRegistrar.TaskRunnerCore(_fatalAcceptFailures);
      _listener = createListener(_taskRunner);
   }

   ///<summary>Listens on a named pipe of its own, as an endpoint of the named-pipe transport does.</summary>
   internal static StandaloneConnectionListener CreateNamedPipeListener() => new(taskRunner => new NamedPipeConnectionListener(taskRunner));

   ///<summary>Listens on <paramref name="listenAddress"/>, at a port the operating system picks, as an endpoint of the TCP transport does.</summary>
   internal static StandaloneConnectionListener CreateTcpListener(IPAddress listenAddress)
   {
      TcpAddress.AssertValidListenAddress(listenAddress);
      return new StandaloneConnectionListener(taskRunner => new TcpConnectionListener(listenAddress, taskRunner));
   }

   ///<summary>The address clients open connections to. Read it once listening has started.</summary>
   internal EndpointAddress Address => _listener.Address;

   ///<summary>Starts listening, and returns at once. From here on every accepted connection is passed to<br/>
   /// <paramref name="serveConnection"/>, which takes ownership of it, and must return at once: it is called where the<br/>
   /// listener accepts the next connection.</summary>
   internal void StartListening(Action<Stream> serveConnection) => _listener.StartListening(serveConnection);

   ///<summary>The failures that ended its accepting, if any, in the order they happened.</summary>
   internal IReadOnlyList<Exception> FatalAcceptFailures => _fatalAcceptFailures.Reported;

   ///<summary>Stops listening. Completes when all accepted connections have been passed to the callback.</summary>
   public async ValueTask DisposeAsync()
   {
      await _listener.DisposeAsync().caf();
      _taskRunner.Dispose();
   }
}
