using System.IO.Pipes;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tessaging._internal.Transport;
using Compze.Threading;
using Compze.Tessaging.Typermedia;

namespace Compze.Tessaging._private.Transport.NamedPipes;

///<summary>One duplex connection to a peer. A slot belongs to an exchange until its terminal reply is consumed,<br/>
/// including when its caller has already abandoned its wait.</summary>
sealed class NamedPipeClientConnection : IAsyncDisposable
{
   readonly EndpointAddress _address;
   readonly Guid _clientInstanceId;
   readonly Action<NamedPipeClientConnection> _retired;
   readonly IAwaitableMonitor _state = IAwaitableMonitor.New();
   readonly CancellationTokenSource _lifetime = new();
   readonly NamedPipeClientStream _stream;
   readonly string _pipeName;
   readonly TaskCompletionSource _closeSignaled = new(TaskCreationOptions.RunContinuationsAsynchronously);
   readonly TaskCompletionSource<bool> _ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
   SemaphoreSlim? _slots;
   //A retired pipe wakes its waiters. The last caller to leave owns disposal of the negotiated semaphore.
   int _windowUsers;
   readonly LinkedList<Exchange> _waitingToWrite = [];
   readonly Dictionary<ulong, Exchange> _inFlight = [];
   readonly Queue<ulong> _cancellations = [];
   ulong _lastId;
   Exception? _closed;

   internal NamedPipeClientConnection(EndpointAddress address, Guid clientInstanceId, Action<NamedPipeClientConnection> retired)
   {
      _address = address;
      _clientInstanceId = clientInstanceId;
      _retired = retired;
      _pipeName = NamedPipeAddress.PipeNameFrom(address);
      _stream = new NamedPipeClientStream(".", _pipeName, PipeDirection.InOut, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
   }

   Task _conversation = Task.CompletedTask;
   internal void Start() => _conversation = Task.Run(RunConnectionAsync);

   async Task RunConnectionAsync()
   {
      var conversation = OpenAndServeAsync();
      await conversation.caf(ConfigureAwaitOptions.SuppressThrowing);
      Close(conversation.Exception?.GetBaseException() ?? new EndOfStreamException());
      await _closeSignaled.Task.caf();
      await _stream.DisposeAsync().caf();
      _lifetime.Dispose();
   }

   async Task OpenAndServeAsync()
   {
      using(var opening = CancellationTokenSource.CreateLinkedTokenSource(_lifetime.Token))
      {
         opening.CancelAfter(TimeSpan.FromSeconds(10));
         while(true)
         {
            if(!NamedPipeAddress.Exists(_pipeName)) throw new FileNotFoundException($"No version 2 pipe at {_address}.");
            try { await _stream.ConnectAsync(250, opening.Token).caf(); break; }
            catch(TimeoutException) { opening.Token.ThrowIfCancellationRequested(); }
         }
         var window = await NamedPipeFraming.NegotiateAsClientAsync(_stream, _clientInstanceId, opening.Token).caf();
         _state.Update(() =>
         {
            if(_closed != null) return;
            _slots = new SemaphoreSlim(window, window);
            _ready.TrySetResult(true);
         });
      }
      var reading = ReadRepliesAsync();
      var writing = WriteFramesAsync();
      var first = await Task.WhenAny(reading, writing).caf();
      Close(first.Exception?.GetBaseException() ?? new EndOfStreamException());
      await Task.WhenAll(reading, writing).caf(ConfigureAwaitOptions.SuppressThrowing);
   }

   ///<summary>Null hands a definitely unwritten request back to the peer for a replacement connection.</summary>
   internal async Task<TransportResponse?> ExchangeAsync(TransportRequest request, CancellationToken token)
   {
      if(!await _ready.Task.WaitAsync(token).caf()) return null;
      var window = _state.Update(() =>
      {
         if(_closed != null) return null;
         _windowUsers++;
         return _slots!;
      });
      if(window == null) return null;

      try
      {
         await window.WaitAsync(token).caf();
         var transferred = false;
         try
         {
            var exchange = new Exchange(NamedPipeFraming.EncodeRequest(request), TransportRequest.IsTypermedia(request.Kind));
            using var cancellation = _state.Update(() =>
            {
               if(_closed != null) return default;
               exchange.WaitingNode = _waitingToWrite.AddLast(exchange);
               transferred = true;
               return token.Register(() => Abandon(exchange, token));
            });
            return transferred ? await exchange.Answer.Task.caf() : null;
         }
         finally { if(!transferred) window.Release(); }
      }
      finally
      {
         _state.Update(() =>
         {
            _windowUsers--;
            DisposeRetiredWindowIfUnused();
         });
      }
   }

   void DisposeRetiredWindowIfUnused()
   {
      if(_closed == null || _windowUsers != 0) return;
      _slots?.Dispose();
      _slots = null;
   }

   internal PeerExchangeFailedException BeforeSendingFailure() => _state.Read(() =>
      PeerExchangeFailedException.BeforeSending($"Could not send to {_address}: {_closed!.Message}", _closed));

   internal bool CanReconnect => _state.Read(() => _closed is not (FileNotFoundException or UnauthorizedAccessException or InvalidDataException or ObjectDisposedException));

   void Abandon(Exchange exchange, CancellationToken token) => _state.Update(() =>
   {
      if(exchange.Answer.Task.IsCompleted) return;
      var claimed = exchange.Id != 0;
      if(!claimed)
      {
         _waitingToWrite.Remove(exchange.WaitingNode!);
         _slots!.Release();
      }
      else if(exchange.IsTypermedia)
      {
         _cancellations.Enqueue(exchange.Id);
      }
      exchange.Answer.TrySetException(new RemoteCallCanceledException(claimed, token));
   });

   async Task WriteFramesAsync()
   {
      var token = _lifetime.Token;
      while(true)
      {
         var frame = await _state.UpdateWhenAsync(() => _cancellations.Count != 0 || (_waitingToWrite.Count != 0 && (_lastId < ulong.MaxValue || _inFlight.Count == 0)), ClaimNextFrame, token).caf();
         if(frame.Encoded is null)
            await NamedPipeFraming.WriteCancellationAsync(_stream, frame.Id, token).caf();
         else
            await frame.Encoded.WriteAsync(_stream, frame.Id, token).caf();
      }
   }

   (ulong Id, NamedPipeFraming.EncodedFrame? Encoded) ClaimNextFrame()
   {
      if(_cancellations.TryDequeue(out var cancellation)) return (cancellation, null);
      if(_lastId == ulong.MaxValue) throw new IOException("The pipe exhausted its exchange ids and drained its outstanding replies.");
      var next = _waitingToWrite.First!.Value;
      _waitingToWrite.RemoveFirst();
      next.WaitingNode = null;
      next.Id = checked(++_lastId);
      _inFlight.Add(next.Id, next);
      return (next.Id, next.Frame);
   }

   async Task ReadRepliesAsync()
   {
      while(true)
      {
         var (id, reply) = await NamedPipeFraming.ReadResponseAsync(_stream, _lifetime.Token).caf();
         _state.Update(() =>
         {
            if(!_inFlight.Remove(id, out var exchange)) throw new InvalidDataException($"No outstanding pipe request has exchange id {id}.");
            exchange.Answer.TrySetResult(reply);
            _slots!.Release();
         });
      }
   }

   public async ValueTask DisposeAsync()
   {
      Close(new ObjectDisposedException(nameof(NamedPipeEndpointTransportClient)));
      await _conversation.caf();
      _lifetime.Dispose();
   }

   void Close(Exception cause)
   {
      if(!_state.Update(() =>
      {
         if(_closed != null) return false;
         _closed = cause;
         _ready.TrySetResult(false);
         foreach(var exchange in _waitingToWrite) End(exchange, mayHaveExecuted: false);
         foreach(var exchange in _inFlight.Values) End(exchange, mayHaveExecuted: true);
         _waitingToWrite.Clear();
         _inFlight.Clear();
         _cancellations.Clear();
         DisposeRetiredWindowIfUnused();
         return true;
      })) return;

      _retired(this);
      _lifetime.Cancel();
      _stream.Dispose();
      _closeSignaled.TrySetResult();

      void End(Exchange exchange, bool mayHaveExecuted)
      {
         if(mayHaveExecuted) exchange.Answer.TrySetException(PeerExchangeFailedException.Unanswered(_address, cause));
         else exchange.Answer.TrySetResult(null);
         _slots!.Release();
      }
   }

   sealed class Exchange(NamedPipeFraming.EncodedFrame frame, bool isTypermedia)
   {
      internal NamedPipeFraming.EncodedFrame Frame { get; } = frame;
      internal bool IsTypermedia { get; } = isTypermedia;
      internal TaskCompletionSource<TransportResponse?> Answer { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
      internal LinkedListNode<Exchange>? WaitingNode { get; set; }
      internal ulong Id { get; set; }
   }
}
