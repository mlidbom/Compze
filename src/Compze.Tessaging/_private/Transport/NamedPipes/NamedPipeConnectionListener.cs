using System.IO.Pipes;
using Compze.Internals.Contracts;
using Compze.Threading.Tasks;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tessaging._private.SystemBX.ThreadingBX;
using Compze.Tessaging._private.Transport.FramedConnections;

namespace Compze.Tessaging._private.Transport.NamedPipes;

///<summary>The named-pipe transport's <see cref="IConnectionListener"/>: listens on a freshly named pipe, created<br/>
/// <see cref="PipeOptions.CurrentUserOnly"/> so that only processes running as the same user can connect.</summary>
///<remarks>A fixed set of listening instances stays ready to accept: a pipe accepts one connection per instance, so each<br/>
/// instance that accepts a connection passes it to the callback and is at once replaced by a new instance. No instance ever<br/>
/// waits on a handler, so every one of them stays ready to accept even under a burst of clients.</remarks>
///<remarks>A few instances are enough (<see cref="ListeningInstanceCount"/>). A client maintains one connection to an endpoint and<br/>
/// sends all its calls over it (<see cref="FramedConnectionEndpointTransportClient"/>), so an endpoint is connected to about<br/>
/// once per client, and an instance is taken only for the moment a connection is being made. A client that finds every<br/>
/// instance taken waits until one is free (<see cref="NamedPipeConnectionOpener"/>), so a burst of clients is accepted a few<br/>
/// at a time. On systems other than Windows, .NET's pipes are Unix domain sockets: there the clients of a burst wait in the<br/>
/// listening socket's queue, as over TCP, whatever the number of instances.</remarks>
///<remarks>Each instance's loop is a task of the endpoint's <see cref="ITaskRunner"/>, so a failure that ends one other than the<br/>
/// stop is the endpoint's fatal failure (<see cref="FatalFailures"/>): the endpoint stops at once, with that failure, rather than<br/>
/// go on with one listening instance fewer, unnoticed, until it accepts no connection at all.</remarks>
sealed class NamedPipeConnectionListener : IConnectionListener
{
   ///<summary>How many listening instances wait for clients at once. Each costs an endpoint work at its start and at its<br/>
   /// stop, where each one's wait is cancelled.</summary>
   const int ListeningInstanceCount = 4;

   readonly ITaskRunner _taskRunner;
   readonly string _pipeName = NamedPipeAddress.CreateUniquePipeName();
   readonly CancellationTokenSource _cancellationSource = new();
   Task[]? _listenerLoops;

   internal NamedPipeConnectionListener(ITaskRunner taskRunner) => _taskRunner = taskRunner;

   ///<summary>Fixed at construction, although listening starts at <see cref="StartListening"/>: the pipe's name is this<br/>
   /// listener's own choice. The listening instances exist once <see cref="StartListening"/> returns, so an address<br/>
   /// published after that is one a client finds a pipe at.</summary>
   public EndpointAddress Address => NamedPipeAddress.CreateLocalAddressForPipe(_pipeName);

   public void StartListening(Action<Stream> serveConnection)
   {
      State.Assert(_listenerLoops is null);
      _listenerLoops = [..Enumerable.Range(0, ListeningInstanceCount).Select(_ => StartListenerLoopAsync(serveConnection))];
   }

   ///<summary>Opens a new listening instance, which is waiting for a client when this returns, and runs its loop until the<br/>
   /// listener stops. The task runner reports a failure that ends the loop.</summary>
   ///<remarks>The loop begins on the calling thread rather than on one of the task runner's, so that the instance's wait has<br/>
   /// begun before its address can be published. A client that connects to an instance before its wait begins, and closes<br/>
   /// at once, fails the wait.</remarks>
   Task StartListenerLoopAsync(Action<Stream> serveConnection)
   {
      var listenerLoop = ListenerLoopAsync(CreateListeningInstance(), serveConnection);
      return _taskRunner.RunAsync($"Accepting connections on the pipe {_pipeName}", () => listenerLoop);
   }

   public async Task StopListeningAsync()
   {
      if(_listenerLoops is not {} listenerLoops) return;
      _listenerLoops = null;
      await _cancellationSource.CancelAsync().caf();
      await Task.WhenAll(listenerLoops).caf();
   }

   public async ValueTask DisposeAsync()
   {
      await StopListeningAsync().caf();
      _cancellationSource.Dispose();
   }

   async Task ListenerLoopAsync(NamedPipeServerStream instance, Action<Stream> serveConnection)
   {
      //The instance not yet passed to serveConnection is the loop's to close, also when the loop ends on a failure.
      try
      {
         while(!_cancellationSource.IsCancellationRequested)
         {
            try
            {
               //Windows documents one failure of this wait that concerns one client alone: a client that connects to an instance
               //and closes its end before the instance waits, here between CreateListeningInstance and this call, fails
               //ConnectNamedPipe with ERROR_NO_DATA, which .NET throws as an IOException. It stops the endpoint, as every failure
               //that ends the loop does. Never seen. If it is, skip it as the TCP listener skips its counterpart, a connection
               //reset before it was accepted (TcpConnection.AcceptSkippingResetConnectionsAsync).
               await instance.WaitForConnectionAsync(_cancellationSource.Token).caf();
            }
#pragma warning disable CA1031 //The filter makes this narrow: only while stopping — the canceled wait / disposed listener is the shutdown signal itself, not a failure.
            catch(Exception) when(_cancellationSource.IsCancellationRequested)
#pragma warning restore CA1031
            {
               return;
            }

            //Pass the accepted connection to the callback to be served on its own task and loop back at once to accept the next: this
            //instance never blocks on a handler, so every listening instance stays ready to accept even under a burst of clients.
            var accepted = instance;
            instance = CreateListeningInstance();
            serveConnection(accepted);
         }
      }
      finally { await instance.DisposeAsync().caf(); }
   }

   NamedPipeServerStream CreateListeningInstance() =>
      new(_pipeName, PipeDirection.InOut, NamedPipeServerStream.MaxAllowedServerInstances, PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
}
