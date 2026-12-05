using Compze.Contracts;
using Compze.Internals.Logging;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Threading;

namespace Compze.Tessaging._private.Transport.FramedConnections;

///<summary>Serves the duplex connections the transport's <see cref="IConnectionListener"/> accepts, and groups them by<br/>
/// client instance. A reconnect shares the same execution window as work on the old connection until that work<br/>
/// actually ends, and supersedes the old connection when the server still holds it.</summary>
sealed class FramedConnectionServer : IAsyncDisposable
{
   readonly IConnectionListener _listener;
   readonly TransportRequestHandlerMap _handlers;
   readonly Dictionary<Guid, ServerPeer> _peers = new();
   readonly CancellationTokenSource _cancellationSource = new();
   readonly IMonitor _monitor = IMonitor.New();
   readonly HashSet<Task> _connectionReaders = [];
   bool _listening;

   public FramedConnectionServer(IConnectionListener listener, TransportRequestHandlerMap handlers)
   {
      _listener = listener;
      _handlers = handlers;
   }

   ///<summary>The address clients connect to. Read it once <see cref="StartAsync"/> has run: a transport whose address is<br/>
   /// decided when it starts listening has none before.</summary>
   public EndpointAddress Address => _listener.Address;

   public Task StartAsync()
   {
      State.Assert(!_listening);
      _listener.StartListening(ServeUntilDoneThenDispose);
      _listening = true;
      this.Log().Info($"Transport server listening at {Address.Uri}");
      return Task.CompletedTask;
   }

   public async Task StopAsync()
   {
      if(!_listening) return;
      //Disposal can also reach the transport after an earlier endpoint stopping phase failed.
      //bug: a stop that fails past this point, as when the listener's accept loop had failed and StopListeningAsync rethrows
      //   it, leaves _listening true. Endpoint.ReleaseResourcesOnceAsync then disposes the container, and _handlers with it,
      //   before this server, whose DisposeAsync calls StopAsync again: CloseRemoteAdmission throws ObjectDisposedException,
      //   and that is all the endpoint's disposer sees, not the failure the stop ended on. Seen 2026-12-05, before the TCP
      //   listener skipped connections reset before they were accepted.
      _handlers.CloseRemoteAdmission();
      await _handlers.AwaitRemoteExecutionsAsync().caf();
      await _cancellationSource.CancelAsync().caf();

      await _listener.StopListeningAsync().caf();

      //The listener hands over no further connection, so there can be no new readers. A reader hands outstanding reply
      //bytes to its connection's bounded write tail before signalling. Neither an endpoint resource nor stop waits on them.
      var readers = _monitor.Locked(() => _connectionReaders.ToArray());
      await Task.WhenAll(readers).caf();

      _listening = false;
      this.Log().Info($"Transport server at {Address.Uri} stopped");
   }

   public async ValueTask DisposeAsync()
   {
      await StopAsync().caf();
      await _listener.DisposeAsync().caf();
      _cancellationSource.Dispose();
   }

   void ServeUntilDoneThenDispose(Stream connection)
   {
      var readToEnd = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
      _monitor.Locked(() => _connectionReaders.Add(readToEnd.Task));
      _ = ServeConnectionThenDisposeAsync(connection, readToEnd);
   }

   async Task ServeConnectionThenDisposeAsync(Stream connection, TaskCompletionSource readToEnd)
   {
      try { await ServeConnectionAsync(connection, readToEnd).caf(); }
      finally
      {
         try { await connection.DisposeAsync().caf(); }
         finally
         {
            readToEnd.TrySetResult();
            _monitor.Locked(() => _connectionReaders.Remove(readToEnd.Task));
         }
      }
   }

   async Task ServeConnectionAsync(Stream connection, TaskCompletionSource readToEnd)
   {
      try
      {
         using var abort = _handlers.ForcedStop.Register(connection.Dispose);
         var token = _cancellationSource.Token;
         var clientsVersion = await ExchangeFraming.ReadPeersVersionAsync(connection, token).caf();
         if(clientsVersion != ExchangeFraming.Version)
         {
            await RefuseClientOfAnotherVersionAsync(clientsVersion, connection, token).caf();
            return;
         }
         var introduction = await ExchangeFraming.ReadClientIntroductionAsync(connection, token).caf();
         var peer = _monitor.Locked(() =>
         {
            if(!_peers.TryGetValue(introduction.ClientInstanceId, out var known)) _peers.Add(introduction.ClientInstanceId, known = new ServerPeer());
            known.Connections++;
            return known;
         });
         try
         {
            await ServerConnection.ServeAsync(connection, peer, introduction.ConnectionNumber, _handlers, readToEnd, token).caf();
         }
         finally
         {
            _monitor.Locked(() =>
            {
               if(--peer.Connections != 0) return;
               _peers.Remove(introduction.ClientInstanceId);
               peer.Dispose();
            });
         }
      }
      catch(Exception malformed) when(malformed is InvalidDataException or FormatException or ArgumentOutOfRangeException or System.Text.DecoderFallbackException)
      {
         this.Log().Warning(malformed, "Closed a connection with an invalid protocol frame.");
      }
      catch(OperationCanceledException) {} //Stopping: in-flight conversations are interrupted by our own cancellation token.
      catch(ObjectDisposedException) {} //A failed reply closes its connection, and so does a newer connection of its client instance.
      catch(IOException) {} //The client vanished mid-conversation: its process ended, or over TCP its machine or the network between them went away. A peer disappearing is a real runtime condition no server can prevent; the client side is the one that observes and handles the failure.
   }

   ///<summary>Logs that a client of another version of the protocol was refused, for whoever deploys the two, and tells the<br/>
   /// client which version this endpoint speaks, so that the client can say the same to its caller.</summary>
   async Task RefuseClientOfAnotherVersionAsync(byte clientsVersion, Stream connection, CancellationToken token)
   {
      this.Log().Warning($"Refused the connection of a client that speaks version {clientsVersion} of Compze's transport protocol: the endpoint listening at {Address.Uri} speaks version {ExchangeFraming.Version}. {ProtocolVersionDifference.WhichToUpgrade(thisProcessSpeaks: ExchangeFraming.Version, thePeerSpeaks: clientsVersion, thePeersProcess: "the client's process")}");
      await ExchangeFraming.RefuseClientOfAnotherVersionAsync(connection, token).caf();
   }
}
