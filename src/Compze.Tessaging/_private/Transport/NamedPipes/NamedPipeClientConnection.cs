using System.IO.Pipes;
using System.Threading.Channels;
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
   readonly TaskCompletionSource _ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
   readonly Channel<byte> _slots = Channel.CreateBounded<byte>(NamedPipeFraming.Window);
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
      if(!NamedPipeAddress.Exists(_pipeName)) throw new FileNotFoundException($"No version 2 pipe at {_address}.");
      using(var opening = CancellationTokenSource.CreateLinkedTokenSource(_lifetime.Token))
      {
         opening.CancelAfter(TimeSpan.FromSeconds(10));
         await _stream.ConnectAsync(opening.Token).caf();
         var window = await NamedPipeFraming.NegotiateAsClientAsync(_stream, _clientInstanceId, opening.Token).caf();
         for(var slot = 0; slot < window; slot++) _slots.Writer.TryWrite(0);
         _ready.TrySetResult();
      }
      var reading = ReadRepliesAsync();
      var writing = WriteFramesAsync();
      var first = await Task.WhenAny(reading, writing).caf();
      Close(first.Exception?.GetBaseException() ?? new EndOfStreamException());
      await Task.WhenAll(reading, writing).caf(ConfigureAwaitOptions.SuppressThrowing);
   }

   internal async Task<TransportResponse> ExchangeAsync(TransportRequest request, CancellationToken token)
   {
      await _ready.Task.WaitAsync(token).caf();
      await _slots.Reader.ReadAsync(token).caf();
      var exchange = new Exchange(request);
      using var cancellation = _state.Update(() =>
      {
         if(_closed != null)
         {
            _slots.Writer.TryWrite(0);
            throw FailureFor(_closed, mayHaveExecuted: false);
         }
         exchange.WaitingNode = _waitingToWrite.AddLast(exchange);
         return token.Register(() => Abandon(exchange, token));
      });
      return await exchange.Answer.Task.caf();
   }

   void Abandon(Exchange exchange, CancellationToken token) => _state.Update(() =>
   {
      if(exchange.Answer.Task.IsCompleted) return;
      var claimed = exchange.Id != 0;
      if(!claimed)
      {
         _waitingToWrite.Remove(exchange.WaitingNode!);
         _slots.Writer.TryWrite(0);
      }
      else if(TransportRequest.IsTypermedia(exchange.Request.Kind))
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
         if(frame.Request is null)
            await NamedPipeFraming.WriteCancellationAsync(_stream, frame.Id, token).caf();
         else
            await NamedPipeFraming.WriteRequestAsync(_stream, frame.Id, frame.Request, token).caf();
      }
   }

   (ulong Id, TransportRequest? Request) ClaimNextFrame()
   {
      if(_cancellations.TryDequeue(out var cancellation)) return (cancellation, null);
      if(_lastId == ulong.MaxValue) throw new IOException("The pipe exhausted its exchange ids and drained its outstanding replies.");
      var next = _waitingToWrite.First!.Value;
      _waitingToWrite.RemoveFirst();
      next.WaitingNode = null;
      next.Id = checked(++_lastId);
      _inFlight.Add(next.Id, next);
      return (next.Id, next.Request);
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
            _slots.Writer.TryWrite(0);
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
         _ready.TrySetException(FailureFor(cause, mayHaveExecuted: false));
         foreach(var exchange in _waitingToWrite) End(exchange, mayHaveExecuted: false);
         foreach(var exchange in _inFlight.Values) End(exchange, mayHaveExecuted: true);
         _waitingToWrite.Clear();
         _inFlight.Clear();
         _cancellations.Clear();
         return true;
      })) return;

      _retired(this);
      _lifetime.Cancel();
      _stream.Dispose();
      _closeSignaled.TrySetResult();

      void End(Exchange exchange, bool mayHaveExecuted)
      {
         exchange.Answer.TrySetException(FailureFor(cause, mayHaveExecuted));
         _slots.Writer.TryWrite(0);
      }
   }

   Exception FailureFor(Exception cause, bool mayHaveExecuted) =>
      cause is IOException or InvalidDataException or TimeoutException or OperationCanceledException or ObjectDisposedException or UnauthorizedAccessException or System.Text.DecoderFallbackException
         ? mayHaveExecuted ? PeerExchangeFailedException.Unanswered(_address, cause)
                          : PeerExchangeFailedException.BeforeSending($"Could not send to {_address}: {cause.Message}", cause)
         : cause;

   sealed class Exchange(TransportRequest request)
   {
      internal TransportRequest Request { get; } = request;
      internal TaskCompletionSource<TransportResponse> Answer { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
      internal LinkedListNode<Exchange>? WaitingNode { get; set; }
      internal ulong Id { get; set; }
   }
}
