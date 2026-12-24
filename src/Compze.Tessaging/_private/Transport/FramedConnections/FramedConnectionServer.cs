using Compze.Internals.Contracts;
using Compze.Internals.Logging;
using Compze.Threading.Tasks;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tessaging._private.SystemBX.ThreadingBX;
using Compze.Threading;

namespace Compze.Tessaging._private.Transport.FramedConnections;

///<summary>Serves the duplex connections the transport's <see cref="IConnectionListener"/> accepts, and groups them by<br/>
/// client instance. A reconnect shares the same execution window as work on the old connection until that work<br/>
/// actually ends, and supersedes the old connection when the server still holds it.</summary>
///<remarks>Each connection is served by a task of the endpoint's <see cref="ITaskRunner"/>, so a failure that ends serving it,<br/>
/// other than the stop, the connection's own end (<see cref="ConnectionErrors"/>) and a malformed frame, is the endpoint's fatal<br/>
/// failure (<see cref="FatalFailures"/>): the endpoint stops on it, rather than go on with the failure seen by no one. The<br/>
/// server's own close of a connection is one of its ends, whatever exception it makes a read or a write fail with<br/>
/// (<see cref="ServerConnectionStream"/>).</remarks>
sealed class FramedConnectionServer : IAsyncDisposable
{
   readonly IConnectionListener _listener;
   readonly TransportRequestHandlerMap _handlers;
   readonly ITaskRunner _taskRunner;
   readonly Dictionary<Guid, ServerPeer> _peers = new();
   readonly CancellationTokenSource _cancellationSource = new();
   readonly IMonitor _monitor = IMonitor.New();
   readonly HashSet<Task> _connectionReaders = [];
   bool _listening;

   public FramedConnectionServer(IConnectionListener listener, TransportRequestHandlerMap handlers, ITaskRunner taskRunner)
   {
      _listener = listener;
      _handlers = handlers;
      _taskRunner = taskRunner;
   }

   ///<summary>The address clients connect to. Read it once <see cref="StartAsync"/> has run: a transport whose address is<br/>
   /// decided when it starts listening has none before.</summary>
   public EndpointAddress Address => _listener.Address;

   public Task StartAsync()
   {
      State.Assert(!_listening);
      _listener.StartListening(StartConnectionHandler);
      _listening = true;
      this.Log().Info($"Transport server listening at {Address.Uri}");
      return Task.CompletedTask;
   }

   ///<summary>Stops accepting connections and ends the conversations on those it serves. A stop runs once, also when it fails:<br/>
   /// a later stop, such as disposal's, does nothing, so it never touches the <see cref="TransportRequestHandlerMap"/> the<br/>
   /// endpoint's container may have disposed by then.</summary>
   public async Task StopAsync()
   {
      //todo: A client that writes a request just as its connection closes gets a TessageOutcomeUnknownException, although the server
      //   executed nothing after it closed its admission. So posting a tommand to an endpoint that is restarting can fail, by a race.
      //   Magnus wants it fixed (2026-12-24): cloyt:topic?id=f6b403f37107473d8486c37c3652bfb3. A last frame that names the last request the
      //   server took, as HTTP/2's GOAWAY does, would let the client report a TessageNotExecutedException, so that the tommand is sent again.
      //   The server must then close the connection only once the client has read that frame, or after a short timeout: over TCP, closing a
      //   connection that holds unread requests can discard what the client hasn't read yet. It changes the wire protocol's version.
      //   Seen in CI run 51509770372.
      if(!_listening) return;
      _listening = false;
      _handlers.CloseRemoteAdmission();
      await _handlers.AwaitRemoteExecutionsAsync().caf();
      await _cancellationSource.CancelAsync().caf();

      await _listener.StopListeningAsync().caf();
      //No new reader can start. Readers signal completion after passing outstanding replies to the connection's
      //bounded write queue. Shutdown does not wait for those writes.
      await Task.WhenAll(_monitor.Locked(() => _connectionReaders.ToArray())).caf();

      this.Log().Info($"Transport server at {Address.Uri} stopped");
   }

   public async ValueTask DisposeAsync()
   {
      await StopAsync().caf();
      await _listener.DisposeAsync().caf();
      _cancellationSource.Dispose();
   }

   void StartConnectionHandler(Stream accepted)
   {
      var readerCompletion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
      _monitor.Locked(() => _connectionReaders.Add(readerCompletion.Task));
      _taskRunner.Run($"Serving a connection at {Address.Uri}", () => ServeAndDisposeConnectionAsync(accepted, readerCompletion));
   }

   async Task ServeAndDisposeConnectionAsync(Stream accepted, TaskCompletionSource readerCompletion)
   {
      var connection = new ServerConnectionStream(accepted);
      try { await ServeConnectionAsync(connection, readerCompletion).caf(); }
      finally
      {
         try { await connection.DisposeAsync().caf(); }
         finally
         {
            readerCompletion.TrySetResult();
            _monitor.Locked(() => _connectionReaders.Remove(readerCompletion.Task));
         }
      }
   }

   async Task ServeConnectionAsync(ServerConnectionStream connection, TaskCompletionSource readerCompletion)
   {
      try
      {
         using var abort = _handlers.ForcedStop.Register(connection.Dispose);
         var token = _cancellationSource.Token;
         var clientProtocolVersion = await ExchangeFraming.ReadPeerProtocolVersionAsync(connection, token).caf();
         if(clientProtocolVersion != ExchangeFraming.Version)
         {
            await RejectIncompatibleClientAsync(clientProtocolVersion, connection, token).caf();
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
            await ServerConnection.ServeAsync(connection, peer, introduction.ConnectionNumber, _handlers, readerCompletion, token).caf();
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
      catch(OperationCanceledException) when(_cancellationSource.IsCancellationRequested) {} //Stopping interrupts in-flight conversations through our own cancellation token.
      catch(IOException ended) when(ConnectionErrors.IsDisconnect(ended)) {} //The server closed the connection, or the client closed its end or vanished mid-conversation. The client side is the one that observes and handles the failure.
   }

   ///<summary>Logs the protocol version mismatch and sends the endpoint's version to the client.</summary>
   async Task RejectIncompatibleClientAsync(byte clientProtocolVersion, Stream connection, CancellationToken token)
   {
      this.Log().Warning($"Rejected the connection of a client that speaks version {clientProtocolVersion} of Compze's transport protocol: the endpoint listening at {Address.Uri} speaks version {ExchangeFraming.Version}. {ProtocolVersionDifference.GetUpgradeGuidance(localProtocolVersion: ExchangeFraming.Version, peerProtocolVersion: clientProtocolVersion, peerProcessDescription: "the client's process")}");
      await ExchangeFraming.RejectIncompatibleClientAsync(connection, token).caf();
   }
}
