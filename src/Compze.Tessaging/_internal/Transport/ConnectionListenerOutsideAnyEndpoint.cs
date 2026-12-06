using System.Net;
using Compze.Threading.Tasks;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tessaging._private.SystemCE.ThreadingCE;
using Compze.Tessaging._private.Transport.FramedConnections;
using Compze.Tessaging._private.Transport.NamedPipes;
using Compze.Tessaging._private.Transport.Tcp;

namespace Compze.Tessaging._internal.Transport;

///<summary>A transport's <see cref="IConnectionListener"/>, outside any endpoint: it listens as an endpoint of that transport<br/>
/// does, at an address of its own, and hands each connection a client opens to it to whoever started it. What<br/>
/// Compze.Tessaging.Hosting.Testing's stand-ins for an endpoint listen through, so that a client reaches them as it would<br/>
/// reach an endpoint, which is why this is shared with that library.</summary>
///<remarks>A failure that ends its accepting would stop an endpoint, as its fatal failure (<see cref="FatalFailures"/>).<br/>
/// Here there is no endpoint to stop: the failure is kept, for <see cref="FailuresThatEndedItsAccepting"/>.</remarks>
sealed class ConnectionListenerOutsideAnyEndpoint : IAsyncDisposable
{
   readonly FatalFailures _failuresThatEndedItsAccepting = new();
   readonly TaskRunnerRegistrar.TaskRunnerCore _taskRunner;
   readonly IConnectionListener _listener;

   ConnectionListenerOutsideAnyEndpoint(Func<ITaskRunner, IConnectionListener> createListener)
   {
      _taskRunner = new TaskRunnerRegistrar.TaskRunnerCore(_failuresThatEndedItsAccepting);
      _listener = createListener(_taskRunner);
   }

   ///<summary>Listens on a named pipe of its own, as an endpoint of the named-pipe transport does.</summary>
   internal static ConnectionListenerOutsideAnyEndpoint OnANamedPipe() => new(taskRunner => new NamedPipeConnectionListener(taskRunner));

   ///<summary>Listens on <paramref name="listenOn"/>, at a port the operating system picks, as an endpoint of the TCP transport does.</summary>
   internal static ConnectionListenerOutsideAnyEndpoint OverTcp(IPAddress listenOn)
   {
      TcpAddress.AssertAServerCanListenOn(listenOn);
      return new ConnectionListenerOutsideAnyEndpoint(taskRunner => new TcpConnectionListener(listenOn, taskRunner));
   }

   ///<summary>The address clients open connections to. Read it once listening has started.</summary>
   internal EndpointAddress Address => _listener.Address;

   ///<summary>Starts listening, and returns at once. From here on every accepted connection is handed to<br/>
   /// <paramref name="serveConnection"/>, which takes ownership of it, and must return at once: it is called where the<br/>
   /// listener accepts the next connection.</summary>
   internal void StartListening(Action<Stream> serveConnection) => _listener.StartListening(serveConnection);

   ///<summary>The failures that ended its accepting, if any, in the order they happened.</summary>
   internal IReadOnlyList<Exception> FailuresThatEndedItsAccepting => _failuresThatEndedItsAccepting.Reported;

   ///<summary>Stops listening. Completes when no further connection will be handed over.</summary>
   public async ValueTask DisposeAsync()
   {
      await _listener.DisposeAsync().caf();
      _taskRunner.Dispose();
   }
}
