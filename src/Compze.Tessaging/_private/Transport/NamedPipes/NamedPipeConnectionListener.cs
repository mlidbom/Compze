using System.IO.Pipes;
using Compze.Contracts;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tessaging._private.Transport.FramedConnections;

namespace Compze.Tessaging._private.Transport.NamedPipes;

///<summary>The named-pipe transport's <see cref="IConnectionListener"/>: listens on a freshly named pipe, created<br/>
/// <see cref="PipeOptions.CurrentUserOnly"/> so that only processes running as the same user can connect.</summary>
///<remarks>A fixed set of listening instances stays ready to accept: a pipe accepts one connection per instance, so each<br/>
/// instance that accepts a connection hands it off to be served and is at once replaced by a new instance. No instance ever<br/>
/// waits on a handler, so every one of them stays ready to accept even under a burst of clients.</remarks>
sealed class NamedPipeConnectionListener : IConnectionListener
{
   static readonly int ListeningInstanceCount = Math.Max(Environment.ProcessorCount * 2, 8);

   readonly string _pipeName = NamedPipeAddress.NewUniquePipeName();
   readonly CancellationTokenSource _cancellationSource = new();
   Task[]? _listenerLoops;

   ///<summary>Fixed at construction, although listening starts at <see cref="StartListening"/>: the pipe's name is this<br/>
   /// listener's own choice. The listening instances exist once <see cref="StartListening"/> returns, so an address<br/>
   /// published after that is one a client finds a pipe at.</summary>
   public EndpointAddress Address => NamedPipeAddress.CreateLocalAddressForPipe(_pipeName);

   public void StartListening(Action<Stream> serveConnection)
   {
      State.Assert(_listenerLoops is null);
      _listenerLoops = Enumerable.Range(0, ListeningInstanceCount).Select(_ => ListenerLoopAsync(CreateListeningInstance(), serveConnection)).ToArray();
   }

   public async Task StopListeningAsync()
   {
      if(_listenerLoops is null) return;
      await _cancellationSource.CancelAsync().caf();
      await Task.WhenAll(_listenerLoops).caf();
      _listenerLoops = null;
   }

   public async ValueTask DisposeAsync()
   {
      await StopListeningAsync().caf();
      _cancellationSource.Dispose();
   }

   async Task ListenerLoopAsync(NamedPipeServerStream instance, Action<Stream> serveConnection)
   {
      while(!_cancellationSource.IsCancellationRequested)
      {
         try
         {
            await instance.WaitForConnectionAsync(_cancellationSource.Token).caf();
         }
#pragma warning disable CA1031 //The filter makes this narrow: only while stopping — the canceled wait / disposed listener is the shutdown signal itself, not a failure.
         catch(Exception) when(_cancellationSource.IsCancellationRequested)
#pragma warning restore CA1031
         {
            await instance.DisposeAsync().caf();
            return;
         }

         //Hand the accepted connection off to be served on its own task and loop back at once to accept the next: this
         //instance never blocks on a handler, so every listening instance stays ready to accept even under a burst of clients.
         var accepted = instance;
         instance = CreateListeningInstance();
         serveConnection(accepted);
      }
      await instance.DisposeAsync().caf();
   }

   NamedPipeServerStream CreateListeningInstance() =>
      new(_pipeName, PipeDirection.InOut, NamedPipeServerStream.MaxAllowedServerInstances, PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
}
