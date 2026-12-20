using Compze.Threading.Tasks;
using Compze.Internals.Logging;
using Compze.Threading;

namespace Compze.Tessaging._private.Transport.FramedConnections;

///<summary>The reader owns framing and starts each registered request off its thread. Completed handlers take turns<br/>
/// writing a whole reply. A slow handler never holds the reader or writer.</summary>
sealed class ServerConnection
{
   readonly ServerConnectionStream _stream;
   readonly ServerPeer _peer;
   readonly TransportRequestHandlerMap _handlers;
   readonly CancellationToken _remoteAdmissionClosed;
   readonly CancellationToken _forcedStop;
   readonly IAwaitableMonitor _state = IAwaitableMonitor.New();
   readonly SemaphoreSlim _writer;
   readonly Dictionary<ulong, Request> _requests = [];
   ulong _lastId;
   int _executing;

   ServerConnection(ServerConnectionStream stream, ServerPeer peer, TransportRequestHandlerMap handlers, SemaphoreSlim writer)
   {
      _stream = stream;
      _peer = peer;
      _handlers = handlers;
      _remoteAdmissionClosed = handlers.AdmissionClosed;
      _forcedStop = handlers.ForcedStop;
      _writer = writer;
   }

   ///<summary>Serves connection <paramref name="connectionNumber"/> of the client instance <paramref name="peer"/> stands<br/>
   /// for, until it ends. A straggler is not served at all: see <see cref="ServerPeer.TrySupersedeWith"/>.</summary>
   internal static async Task ServeAsync(ServerConnectionStream stream, ServerPeer peer, ulong connectionNumber, TransportRequestHandlerMap handlers, TaskCompletionSource readerCompletion, CancellationToken stopping)
   {
      using var writer = new SemaphoreSlim(1, 1);
      var connection = new ServerConnection(stream, peer, handlers, writer);
      if(peer.TrySupersedeWith(connection, connectionNumber))
         await connection.ReadRequestsAsync(readerCompletion, stopping).caf();
      else
         connection.Log().Info($"Did not serve connection {connectionNumber} of a client instance: the instance has opened a newer one.");
   }

   ///<summary>Closes the connection under its reader, which then stops as it does when its client is gone: it signals<br/>
   /// the connection's running typermedia calls, and releases the peer's reader slot.</summary>
   internal void Close() => _stream.Dispose();

   async Task ReadRequestsAsync(TaskCompletionSource readerCompletion, CancellationToken stopping)
   {
      using var disconnected = CancellationTokenSource.CreateLinkedTokenSource(_forcedStop);
      await _peer.Reader.WaitAsync(stopping).caf();
      try
      {
         await ExchangeFraming.AcceptAsync(_stream, stopping).caf();
         while(true)
         {
            var (id, request) = await ExchangeFraming.ReadRequestOrCancellationAsync(_stream, _peer, _handlers.Clock, stopping).caf();
            if(request == null) Cancel(id);
            else Start(id, request, disconnected.Token);
         }
      }
      finally
      {
         //Another connection may begin reading as soon as this reader ends. The retiring connection's admitted
         //work still owns its slots on the same peer until it finishes.
         var finishingReplies = stopping.IsCancellationRequested && _state.Read(() => _executing != 0);
         var cancelling = finishingReplies ? Task.CompletedTask : disconnected.CancelAsync();
         _peer.Reader.Release();
         if(finishingReplies)
         {
            //No new frame enters this connection. The endpoint has joined all admitted application executions.
            //Give their already handed-off bytes a bounded chance to finish without making stop join the writes.
            disconnected.CancelAfter(TimeSpan.FromSeconds(2));
            readerCompletion.TrySetResult();
         }
         await cancelling.caf();
         await _state.TryAwaitAsync(() => _executing == 0).caf();
      }
   }

   void Cancel(ulong id) => _state.Update(() =>
   {
      if(id > _lastId) throw new InvalidDataException("Cancellation preceded its request.");
      if(_requests.TryGetValue(id, out var request) && request.IsTypermedia) request.Cancel();
   });

   void Start(ulong id, TransportRequest request, CancellationToken disconnected)
   {
      var execution = _state.Update(() =>
      {
         if(id <= _lastId || _requests.Count >= ExchangeFraming.Window)
            throw new InvalidDataException("Invalid exchange id or outstanding request count.");
         _lastId = id;
         var pending = new Request(request, disconnected);
         _requests.Add(id, pending);
         _executing++;
         return pending;
      });
      _ = Task.Run(() => ServeRequestAsync(id, request, execution, disconnected), CancellationToken.None);
   }

   async Task ServeRequestAsync(ulong id, TransportRequest request, Request execution, CancellationToken disconnected)
   {
      try
      {
         using var admission = CancellationTokenSource.CreateLinkedTokenSource(execution.Token, _remoteAdmissionClosed);
         var dispatched = await _peer.TryExecuteAsync(request.Kind == TransportRequestKind.BestEffortTevent,
            () => _handlers.DispatchRemoteAsync(request, ReplyAsync, execution.Token), admission.Token).caf();
         if(!dispatched && !disconnected.IsCancellationRequested)
         {
            await ReplyAsync(_remoteAdmissionClosed.IsCancellationRequested ? TransportResponse.Stopping
                                : TransportResponse.Failure(TransportOutcome.RejectedBeforeExecution, "Cancelled", "The caller cancelled before dispatch.")).caf();
         }
      }
#pragma warning disable CA1031 // An unfinished exchange has no second reply path. Closing the connection settles every still-pending id.
      catch(Exception failure)
#pragma warning restore CA1031
      {
         await _stream.DisposeAsync().caf();
         if(!disconnected.IsCancellationRequested && !IsDisconnect(failure))
            this.Log().Error(failure, $"The server could not finish exchange {id}.");
      }
      finally
      {
         _state.Update(() => _requests.Remove(id));
         try { await execution.DisposeAsync().caf(); }
         finally { _state.Update(() => _executing--); }
      }

      static bool IsDisconnect(Exception failure) => failure is IOException ended && ConnectionErrors.IsDisconnect(ended);

      async Task ReplyAsync(TransportResponse response)
      {
         var frame = ExchangeFraming.EncodeResponse(response);
         await _writer.WaitAsync(disconnected).caf();
         try
         {
            //A client may send its next request the instant it receives this reply, even before WriteAsync resumes.
            _state.Update(() => _requests.Remove(id));
            await frame.WriteAsync(_stream, id, disconnected).caf();
         }
         finally { _writer.Release(); }
      }
   }

   sealed class Request(TransportRequest request, CancellationToken disconnected) : IAsyncDisposable
   {
      readonly CancellationTokenSource _source = CancellationTokenSource.CreateLinkedTokenSource(disconnected);
      Task? _cancelling;
      internal bool IsTypermedia { get; } = TransportRequest.IsTypermedia(request.Kind);
      internal CancellationToken Token => _source.Token;
      internal void Cancel() => _cancelling ??= _source.CancelAsync();
      public async ValueTask DisposeAsync()
      {
         try { if(_cancelling != null) await _cancelling.caf(); }
         finally { _source.Dispose(); }
      }
   }
}
