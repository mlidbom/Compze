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
   readonly HashSet<NamedPipeServerStream> _openStreams = [];
   readonly HashSet<Task> _connectionsBeingServed = [];
   Task[]? _listenerLoops;

   public NamedPipeTransportServer(TransportRequestHandlerMap handlers) => _handlers = handlers;

   ///<summary>The address clients connect to; fixed at construction, listening starts at <see cref="StartAsync"/>.</summary>
   public EndpointAddress Address => NamedPipeAddress.CreateLocalAddressForPipe(_pipeName);

   public Task StartAsync()
   {
      State.Assert(_listenerLoops is null);
      _listenerLoops = Enumerable.Range(0, ListeningInstanceCount).Select(_ => ListenerLoopAsync(CreateAndTrackListeningInstance())).ToArray();
      this.Log().Info($"Named-pipe transport server listening at {Address.Uri}");
      return Task.CompletedTask;
   }

   public async Task StopAsync()
   {
      if(_listenerLoops is null) return;
      await _cancellationSource.CancelAsync().caf();

      //Disposing the open streams interrupts both the listener instances waiting for a connection and the reads of any
      //connections currently being served, so both the loops and the serve tasks unwind on the cancellation.
      NamedPipeServerStream[] openStreams = [];
      _monitor.Locked(() => openStreams = _openStreams.ToArray());
      foreach(var stream in openStreams) await stream.DisposeAsync().caf();

      await Task.WhenAll(_listenerLoops).caf();

      Task[] connectionsBeingServed = [];
      _monitor.Locked(() => connectionsBeingServed = _connectionsBeingServed.ToArray());
      await Task.WhenAll(connectionsBeingServed).caf();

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
            DisposeAndUntrack(stream);
            return;
         }

         //Hand the accepted connection off to be served on its own task and loop back at once to accept the next: this
         //instance never blocks on a handler, so every listening instance stays ready to accept even under a burst of clients.
         var accepted = stream;
         stream = CreateAndTrackListeningInstance();
         ServeUntilDoneThenDispose(accepted);
      }
      DisposeAndUntrack(stream);
   }

   NamedPipeServerStream CreateAndTrackListeningInstance()
   {
#pragma warning disable CA2000 //Ownership is tracked: the stream is disposed by ServeUntilDoneThenDispose, or, if we are stopping, by StopAsync / the loop's cancellation catch.
      var stream = new NamedPipeServerStream(_pipeName, PipeDirection.InOut, NamedPipeServerStream.MaxAllowedServerInstances, PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
#pragma warning restore CA2000
      _monitor.Locked(() => _openStreams.Add(stream));
      return stream;
   }

   void ServeUntilDoneThenDispose(NamedPipeServerStream stream)
   {
      var serving = ServeConnectionThenDisposeAsync(stream);
      //Tracked so StopAsync can wait for in-flight serves to unwind; the continuation removes it whether it completed before
      //or after this add, so the set never leaks a finished serve nor grows without bound under sustained load.
      _monitor.Locked(() => _connectionsBeingServed.Add(serving));
      _ = serving.ContinueWithAsync(_ => _monitor.Locked(() => _connectionsBeingServed.Remove(serving)));
   }

   async Task ServeConnectionThenDisposeAsync(NamedPipeServerStream stream)
   {
      try
      {
         await ServeConnectionAsync(stream).caf();
      }
      finally
      {
         DisposeAndUntrack(stream);
      }
   }

   void DisposeAndUntrack(NamedPipeServerStream stream)
   {
      _monitor.Locked(() => _openStreams.Remove(stream));
      stream.Dispose();
   }

   async Task ServeConnectionAsync(NamedPipeServerStream connection)
   {
      try
      {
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
            await NamedPipeServerConnection.ServeAsync(connection, peer, _handlers, token).caf();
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
      catch(ObjectDisposedException) {} //Stopping: StopAsync disposes open streams to interrupt whatever the token has not yet reached.
      catch(IOException) {} //The client process vanished mid-conversation. A pipe peer disappearing is a real runtime condition no server can prevent; the client side is the one that observes and handles the failure.
   }
}
