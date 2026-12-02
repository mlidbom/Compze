using System.IO.Pipes;
using Compze.Contracts;
using Compze.Internals.Logging;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Threading;
using Compze.Tessaging._internal.Transport;

namespace Compze.Tessaging._private.Transport.NamedPipes;

///<summary>Accepts duplex pipes and groups their connections by client instance. A reconnect shares the same execution<br/>
/// window as work on the old connection until that work actually ends.</summary>
sealed class NamedPipeTransportServer : IAsyncDisposable
{
   static readonly int ListeningInstanceCount = Math.Max(Environment.ProcessorCount * 2, 8);

   readonly TransportRequestHandlerMap _handlers;
   readonly Dictionary<Guid, NamedPipeServerPeer> _peers = new();
   readonly string _pipeName = NamedPipeAddress.NewUniquePipeName();
   readonly CancellationTokenSource _cancellationSource = new();
   readonly IMonitor _monitor = IMonitor.New();
   readonly HashSet<Task> _connectionReaders = [];
   Task[]? _listenerLoops;

   public NamedPipeTransportServer(TransportRequestHandlerMap handlers) => _handlers = handlers;

   ///<summary>The address clients connect to; fixed at construction, listening starts at <see cref="StartAsync"/>.</summary>
   public EndpointAddress Address => NamedPipeAddress.CreateLocalAddressForPipe(_pipeName);

   public Task StartAsync()
   {
      State.Assert(_listenerLoops is null);
      _listenerLoops = Enumerable.Range(0, ListeningInstanceCount).Select(_ => ListenerLoopAsync(CreateListeningInstance())).ToArray();
      this.Log().Info($"Named-pipe transport server listening at {Address.Uri}");
      return Task.CompletedTask;
   }

   public async Task StopAsync()
   {
      if(_listenerLoops is null) return;
      //Disposal can also reach the transport after an earlier endpoint stopping phase failed.
      _handlers.CloseRemoteAdmission();
      await _handlers.AwaitRemoteExecutionsAsync().caf();
      await _cancellationSource.CancelAsync().caf();

      await Task.WhenAll(_listenerLoops).caf();

      //Every accept loop has ended, so there can be no new readers. A reader hands outstanding reply bytes to
      //its connection's bounded write tail before signalling. Neither an endpoint resource nor stop waits on them.
      var readers = _monitor.Locked(() => _connectionReaders.ToArray());
      await Task.WhenAll(readers).caf();

      _listenerLoops = null;
      this.Log().Info($"Named-pipe transport server at {Address.Uri} stopped");
   }

   public async ValueTask DisposeAsync()
   {
      await StopAsync().caf();
      _cancellationSource.Dispose();
   }

   async Task ListenerLoopAsync(NamedPipeServerStream stream)
   {
      while(!_cancellationSource.IsCancellationRequested)
      {
         try
         {
            await stream.WaitForConnectionAsync(_cancellationSource.Token).caf();
         }
#pragma warning disable CA1031 //The filter makes this narrow: only while stopping — the canceled wait / disposed listener is the shutdown signal itself, not a failure.
         catch(Exception) when(_cancellationSource.IsCancellationRequested)
#pragma warning restore CA1031
         {
            await stream.DisposeAsync().caf();
            return;
         }

         //Hand the accepted connection off to be served on its own task and loop back at once to accept the next: this
         //instance never blocks on a handler, so every listening instance stays ready to accept even under a burst of clients.
         var accepted = stream;
         stream = CreateListeningInstance();
         ServeUntilDoneThenDispose(accepted);
      }
      await stream.DisposeAsync().caf();
   }

   NamedPipeServerStream CreateListeningInstance() =>
      new(_pipeName, PipeDirection.InOut, NamedPipeServerStream.MaxAllowedServerInstances, PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);

   void ServeUntilDoneThenDispose(NamedPipeServerStream stream)
   {
      var readToEnd = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
      _monitor.Locked(() => _connectionReaders.Add(readToEnd.Task));
      _ = ServeConnectionThenDisposeAsync(stream, readToEnd);
   }

   async Task ServeConnectionThenDisposeAsync(NamedPipeServerStream stream, TaskCompletionSource readToEnd)
   {
      try { await ServeConnectionAsync(stream, readToEnd).caf(); }
      finally
      {
         try { await stream.DisposeAsync().caf(); }
         finally
         {
            readToEnd.TrySetResult();
            _monitor.Locked(() => _connectionReaders.Remove(readToEnd.Task));
         }
      }
   }

   async Task ServeConnectionAsync(NamedPipeServerStream connection, TaskCompletionSource readToEnd)
   {
      try
      {
         using var abort = _handlers.ForcedStop.Register(connection.Dispose);
         var token = _cancellationSource.Token;
         var identity = await NamedPipeFraming.ReadClientIdentityAsync(connection, token).caf();
         var peer = _monitor.Locked(() =>
         {
            if(!_peers.TryGetValue(identity, out var known)) _peers.Add(identity, known = new NamedPipeServerPeer());
            known.Connections++;
            return known;
         });
         try
         {
            await NamedPipeServerConnection.ServeAsync(connection, peer, _handlers, readToEnd, token).caf();
         }
         finally
         {
            _monitor.Locked(() =>
            {
               if(--peer.Connections != 0) return;
               _peers.Remove(identity);
               peer.Dispose();
            });
         }
      }
      catch(Exception malformed) when(malformed is InvalidDataException or FormatException or ArgumentOutOfRangeException or System.Text.DecoderFallbackException)
      {
         this.Log().Warning(malformed, "Closed a pipe with an invalid protocol frame.");
      }
      catch(OperationCanceledException) {} //Stopping: in-flight conversations are interrupted by our own cancellation token.
      catch(ObjectDisposedException) {} //A failed reply closes its connection.
      catch(IOException) {} //The client process vanished mid-conversation. A pipe peer disappearing is a real runtime condition no server can prevent; the client side is the one that observes and handles the failure.
   }
}
