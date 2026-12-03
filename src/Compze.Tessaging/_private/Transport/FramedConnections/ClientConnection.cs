using Compze.Contracts;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tessaging._internal.Transport;
using Compze.Threading;
using Compze.Tessaging.Typermedia;

namespace Compze.Tessaging._private.Transport.FramedConnections;

///<summary>One duplex connection to a peer, opened through the transport's <see cref="IConnectionOpener"/>. A slot belongs<br/>
/// to an exchange until its terminal reply is consumed, including when its caller has already abandoned its wait.</summary>
sealed class ClientConnection : IAsyncDisposable
{
   static readonly TimeSpan PatienceForOpeningAndNegotiating = TimeSpan.FromSeconds(10);

   readonly IConnectionOpener _opener;
   readonly EndpointAddress _address;
   readonly ExchangeFraming.ClientIntroduction _introduction;
   readonly Action<ClientConnection> _retired;
   readonly IAwaitableMonitor _state = IAwaitableMonitor.New();
   readonly CancellationTokenSource _lifetime = new();
   readonly TaskCompletionSource _closeSignaled = new(TaskCreationOptions.RunContinuationsAsynchronously);
   readonly TaskCompletionSource<bool> _ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
   Stream? _stream;
   SemaphoreSlim? _slots;
   //A retired connection wakes its waiters. The last caller to leave owns disposal of the negotiated semaphore.
   int _windowUsers;
   readonly LinkedList<Exchange> _waitingToWrite = [];
   readonly Dictionary<ulong, Exchange> _inFlight = [];
   readonly Queue<ulong> _cancellations = [];
   ulong _lastId;
   Exception? _closed;

   internal ClientConnection(IConnectionOpener opener, EndpointAddress address, ExchangeFraming.ClientIntroduction introduction, Action<ClientConnection> retired)
   {
      _opener = opener;
      _address = address;
      _introduction = introduction;
      _retired = retired;
   }

   Task _conversation = Task.CompletedTask;
   internal void Start() => _conversation = Task.Run(RunConnectionAsync);

   async Task RunConnectionAsync()
   {
      var conversation = OpenAndServeAsync();
      await conversation.caf(ConfigureAwaitOptions.SuppressThrowing);
      Close(conversation.Exception?.GetBaseException() ?? new EndOfStreamException());
      await _closeSignaled.Task.caf();
      if(_state.Read(() => _stream) is {} stream) await stream.DisposeAsync().caf();
      _lifetime.Dispose();
   }

   async Task OpenAndServeAsync()
   {
      using(var opening = CancellationTokenSource.CreateLinkedTokenSource(_lifetime.Token))
      {
         opening.CancelAfter(PatienceForOpeningAndNegotiating);
         var stream = await OpenStreamAsync(opening.Token).caf();
         var window = await ExchangeFraming.NegotiateAsClientAsync(stream, _introduction, opening.Token).caf();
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

   ///<summary>Opens the stream and makes it this connection's, which disposes it from then on. A connection that was<br/>
   /// closed while its stream was being opened disposes the stream here: nothing else has seen it.</summary>
   async Task<Stream> OpenStreamAsync(CancellationToken opening)
   {
      var stream = await _opener.OpenConnectionAsync(_address, opening).caf();
      var closedWhileOpening = _state.Update(() =>
      {
         if(_closed != null) return true;
         _stream = stream;
         return false;
      });
      if(!closedWhileOpening) return stream;

      await stream.DisposeAsync().caf();
      throw new OperationCanceledException("The connection was closed while it was being opened.");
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
            var exchange = new Exchange(ExchangeFraming.EncodeRequest(request), TransportRequest.IsTypermedia(request.Kind));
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

   ///<summary>Whether a replacement connection to the same address could work where this one ended. Not when no server<br/>
   /// is at the address, when the server refuses, does not speak the protocol or speaks another version of it, or when<br/>
   /// this client was disposed.</summary>
   internal bool CanReconnect => _state.Read(() => _closed is not (NoServerAtTheAddressException or UnauthorizedAccessException or InvalidDataException or EndpointSpeaksAnotherProtocolVersionException or ObjectDisposedException));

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

   ///<summary>The stream, once <see cref="OpenStreamAsync"/> has opened it: what the reader and the writer converse over.</summary>
   Stream OpenedStream => _state.Read(() => _stream)._assert().NotNull();

   async Task WriteFramesAsync()
   {
      var stream = OpenedStream;
      var token = _lifetime.Token;
      while(true)
      {
         var frame = await _state.UpdateWhenAsync(() => _cancellations.Count != 0 || (_waitingToWrite.Count != 0 && (_lastId < ulong.MaxValue || _inFlight.Count == 0)), ClaimNextFrame, token).caf();
         if(frame.Encoded is null)
            await ExchangeFraming.WriteCancellationAsync(stream, frame.Id, token).caf();
         else
            await frame.Encoded.WriteAsync(stream, frame.Id, token).caf();
      }
   }

   (ulong Id, ExchangeFraming.EncodedFrame? Encoded) ClaimNextFrame()
   {
      if(_cancellations.TryDequeue(out var cancellation)) return (cancellation, null);
      if(_lastId == ulong.MaxValue) throw new IOException("The connection exhausted its exchange ids and drained its outstanding replies.");
      var next = _waitingToWrite.First!.Value;
      _waitingToWrite.RemoveFirst();
      next.WaitingNode = null;
      next.Id = checked(++_lastId);
      _inFlight.Add(next.Id, next);
      return (next.Id, next.Frame);
   }

   async Task ReadRepliesAsync()
   {
      var stream = OpenedStream;
      while(true)
      {
         var (id, reply) = await ExchangeFraming.ReadResponseAsync(stream, _lifetime.Token).caf();
         _state.Update(() =>
         {
            if(!_inFlight.Remove(id, out var exchange)) throw new InvalidDataException($"No outstanding request has exchange id {id}.");
            exchange.Answer.TrySetResult(reply);
            _slots!.Release();
         });
      }
   }

   public async ValueTask DisposeAsync()
   {
      Close(new ObjectDisposedException(nameof(FramedConnectionEndpointTransportClient)));
      await _conversation.caf();
      _lifetime.Dispose();
   }

   void Close(Exception cause)
   {
      Stream? stream = null;
      if(!_state.Update(() =>
      {
         if(_closed != null) return false;
         _closed = cause;
         stream = _stream;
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
      stream?.Dispose();
      _closeSignaled.TrySetResult();

      void End(Exchange exchange, bool mayHaveExecuted)
      {
         if(mayHaveExecuted) exchange.Answer.TrySetException(PeerExchangeFailedException.Unanswered(_address, cause));
         else exchange.Answer.TrySetResult(null);
         _slots!.Release();
      }
   }

   sealed class Exchange(ExchangeFraming.EncodedFrame frame, bool isTypermedia)
   {
      internal ExchangeFraming.EncodedFrame Frame { get; } = frame;
      internal bool IsTypermedia { get; } = isTypermedia;
      internal TaskCompletionSource<TransportResponse?> Answer { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
      internal LinkedListNode<Exchange>? WaitingNode { get; set; }
      internal ulong Id { get; set; }
   }
}
