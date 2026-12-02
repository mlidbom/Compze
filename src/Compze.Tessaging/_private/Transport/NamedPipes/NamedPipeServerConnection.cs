using System.IO.Pipes;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Internals.Logging;
using Compze.Tessaging._internal.Transport;
using Compze.Threading;

namespace Compze.Tessaging._private.Transport.NamedPipes;

///<summary>The reader owns framing and starts each registered request off its thread. Completed handlers take turns<br/>
/// writing a whole reply. A slow handler never holds the reader or writer.</summary>
sealed class NamedPipeServerConnection
{
   readonly NamedPipeServerStream _stream;
   readonly NamedPipeServerPeer _peer;
   readonly TransportRequestHandlerMap _handlers;
   readonly IAwaitableMonitor _state = IAwaitableMonitor.New();
   readonly SemaphoreSlim _writer;
   readonly Dictionary<ulong, Request> _requests = [];
   ulong _lastId;
   int _executing;

   NamedPipeServerConnection(NamedPipeServerStream stream, NamedPipeServerPeer peer, TransportRequestHandlerMap handlers, SemaphoreSlim writer)
   {
      _stream = stream;
      _peer = peer;
      _handlers = handlers;
      _writer = writer;
   }

   internal static async Task ServeAsync(NamedPipeServerStream stream, NamedPipeServerPeer peer, TransportRequestHandlerMap handlers, CancellationToken stopping)
   {
      using var writer = new SemaphoreSlim(1, 1);
      await new NamedPipeServerConnection(stream, peer, handlers, writer).ReadRequestsAsync(stopping).caf();
   }

   async Task ReadRequestsAsync(CancellationToken stopping)
   {
      using var disconnected = CancellationTokenSource.CreateLinkedTokenSource(stopping);
      await _peer.Reader.WaitAsync(stopping).caf();
      try
      {
         await NamedPipeFraming.AcceptAsync(_stream, stopping).caf();
         while(true)
         {
            var (id, request) = await NamedPipeFraming.ReadRequestOrCancellationAsync(_stream, stopping).caf();
            if(request == null) Cancel(id);
            else Start(id, request, disconnected.Token);
         }
      }
      finally
      {
         //Another connection may begin reading as soon as this reader ends. The retiring connection's admitted
         //work still owns its slots on the same peer until it finishes.
         var cancelling = disconnected.CancelAsync();
         _peer.Reader.Release();
         try { await cancelling.caf(); }
         finally
         {
            await _state.TryAwaitAsync(() => _executing == 0).caf();
         }
      }
   }

   void Cancel(ulong id) => _state.Update(() =>
   {
      if(id > _lastId) throw new InvalidDataException("Cancellation preceded its pipe request.");
      if(_requests.TryGetValue(id, out var request) && request.IsTypermedia) request.Cancel();
   });

   void Start(ulong id, TransportRequest request, CancellationToken disconnected)
   {
      var execution = _state.Update(() =>
      {
         if(id <= _lastId || _requests.Count >= NamedPipeFraming.Window)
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
         using var admission = CancellationTokenSource.CreateLinkedTokenSource(execution.Token, _handlers.AdmissionClosed);
         var dispatched = await _peer.TryExecuteAsync(request.Kind == TransportRequestKind.BestEffortTevent,
            () => _handlers.DispatchRemoteAsync(request, ReplyAsync, execution.Token), admission.Token).caf();
         if(!dispatched && !disconnected.IsCancellationRequested)
         {
            await ReplyAsync(_handlers.AdmissionClosed.IsCancellationRequested ? TransportResponse.Stopping
                                : TransportResponse.Failure(TransportOutcome.RefusedBeforeExecution, "Cancelled", "The caller cancelled before dispatch.")).caf();
         }
      }
#pragma warning disable CA1031 // An unfinished exchange has no second reply path. Closing the pipe settles every still-pending id.
      catch(Exception failure)
#pragma warning restore CA1031
      {
         await _stream.DisposeAsync().caf();
         if(failure is not (IOException or ObjectDisposedException) && !disconnected.IsCancellationRequested)
            this.Log().Error(failure, $"The server could not finish pipe exchange {id}.");
      }
      finally
      {
         _state.Update(() => _requests.Remove(id));
         try { await execution.DisposeAsync().caf(); }
         finally { _state.Update(() => _executing--); }
      }

      async Task ReplyAsync(TransportResponse response)
      {
         var frame = NamedPipeFraming.EncodeResponse(response);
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
