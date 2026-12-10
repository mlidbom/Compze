using Compze.Contracts;
using Compze.Internals.Logging;
using Compze.Threading.Tasks;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Threading;
using Compze.Tessaging.Typermedia;

namespace Compze.Tessaging._private.Transport.FramedConnections;

///<summary>One duplex connection to a peer, opened through the transport's <see cref="IConnectionOpener"/>, carrying the<br/>
/// exchanges of every caller to that peer, synchronous and asynchronous alike. A slot of the window belongs to an exchange<br/>
/// until its terminal reply is consumed, including when its caller has already abandoned its wait.</summary>
///<remarks>It reads and writes on two threads of its own, with blocking calls only, from the connect to the close, so that it<br/>
/// needs no thread-pool thread: a synchronous caller waiting for its reply gets it even while every pool thread is busy. The<br/>
/// reader thread opens the connection, negotiates, starts the writer thread, and then reads each reply and hands it to its<br/>
/// exchange. The writer thread writes the exchanges waiting to be written, in the order they were enqueued, while fewer than<br/>
/// the window are in flight.</remarks>
///<remarks>Every caller enqueues its exchange on the one queue, under the connection's monitor. The two kinds of caller differ<br/>
/// only in how they wait for the reply: a synchronous caller (<see cref="ExchangeOnThisThread"/>) with a blocking wait on the monitor,<br/>
/// which the reader's update wakes; an asynchronous one (<see cref="ExchangeAsync"/>) by awaiting a task that the same update<br/>
/// completes.</remarks>
sealed class ClientConnection : IAsyncDisposable
{
   static readonly TimeSpan PatienceForOpeningAndNegotiating = TimeSpan.FromSeconds(10);

   readonly IConnectionOpener _opener;
   readonly EndpointAddress _address;
   readonly ExchangeFraming.ClientIntroduction _introduction;
   readonly Action<ClientConnection> _retired;
   readonly IAwaitableMonitor _state = IAwaitableMonitor.New();
   readonly CancellationTokenSource _closing = new();
   readonly LinkedList<Exchange> _waitingToWrite = [];
   readonly Dictionary<ulong, Exchange> _inFlight = [];
   readonly Queue<ulong> _cancellations = [];
   Stream? _stream;
   ///<summary>How many exchanges may be in flight at once, as negotiated: zero until then, so nothing is written before.</summary>
   int _window;
   ulong _lastId;
   Exception? _closed;
   int _threadsRunning;

   internal ClientConnection(IConnectionOpener opener, EndpointAddress address, ExchangeFraming.ClientIntroduction introduction, Action<ClientConnection> retired)
   {
      _opener = opener;
      _address = address;
      _introduction = introduction;
      _retired = retired;
   }

   internal void Start()
   {
      _state.Update(() => { _threadsRunning = 1; });
      StartThread(OpenThenReadReplies, "reader");
   }

   ///<summary>A synchronous caller's exchange: enqueues <paramref name="request"/>, and waits on this thread for its reply. Null<br/>
   /// when the request was certainly never written, which hands it back for a replacement connection.</summary>
   internal TransportResponse? ExchangeOnThisThread(TransportRequest request, CancellationToken token)
   {
      var exchange = new Exchange(ExchangeFraming.EncodeRequest(request), TransportRequest.IsTypermedia(request.Kind), hasAnAsynchronousCaller: false);
      if(!TryEnqueue(exchange)) return null;
      try { _state.TryAwait(() => exchange.HasEnded, token); }
      catch(OperationCanceledException) when(token.IsCancellationRequested) { Abandon(exchange, token); }
      return _state.Read(exchange.Outcome);
   }

   ///<summary>An asynchronous caller's exchange: enqueues <paramref name="request"/>, and awaits its reply. Null when the request<br/>
   /// was certainly never written, which hands it back for a replacement connection.</summary>
   internal async Task<TransportResponse?> ExchangeAsync(TransportRequest request, CancellationToken token)
   {
      var exchange = new Exchange(ExchangeFraming.EncodeRequest(request), TransportRequest.IsTypermedia(request.Kind), hasAnAsynchronousCaller: true);
      if(!TryEnqueue(exchange)) return null;
      using var abandoning = token.Register(() => Abandon(exchange, token));
      return await exchange.Completion.caf();
   }

   bool TryEnqueue(Exchange exchange) => _state.Update(() =>
   {
      if(_closed != null) return false;
      exchange.WaitingNode = _waitingToWrite.AddLast(exchange);
      return true;
   });

   ///<summary>Ends an exchange whose caller stopped waiting for it. One the writer hasn't claimed leaves the queue. One it has<br/>
   /// claimed keeps its slot of the window until its reply arrives, and the server is told of a typermedia one, which it<br/>
   /// may stop executing.</summary>
   void Abandon(Exchange exchange, CancellationToken token) => _state.Update(() =>
   {
      if(exchange.HasEnded) return;
      var claimed = exchange.Id != 0;
      if(!claimed) _waitingToWrite.Remove(exchange.WaitingNode!);
      else if(exchange.IsTypermedia) _cancellations.Enqueue(exchange.Id);
      exchange.Fail(new RemoteCallCanceledException(claimed, token));
   });

   internal PeerExchangeFailedException BeforeSendingFailure() => _state.Read(() =>
      PeerExchangeFailedException.BeforeSending($"Could not send to {_address}: {_closed!.Message}", _closed));

   ///<summary>Whether a replacement connection to the same address could work where this one ended. Not when no server<br/>
   /// is at the address, when the server refuses, does not speak the protocol or speaks another version of it, or when<br/>
   /// this client was disposed.</summary>
   internal bool CanReconnect => _state.Read(() => _closed is not (NoServerAtTheAddressException or UnauthorizedAccessException or InvalidDataException or EndpointSpeaksAnotherProtocolVersionException or ObjectDisposedException));

   void StartThread(Action work, string role) =>
      new Thread(() => RunUntilClosed(work)) { IsBackground = true, Name = $"Compze.Tessaging connection to {_address}: {role}" }.Start();

#pragma warning disable CA1031 // A thread's entry point: what ends its work ends the connection, and every exchange on the connection reports it to its caller.
   void RunUntilClosed(Action work)
   {
      try { work(); }
      catch(Exception ended) { Close(ended); }
      finally { _state.Update(() => { _threadsRunning--; }); }
   }
#pragma warning restore CA1031

   void OpenThenReadReplies()
   {
      var stream = OpenAndNegotiate();
      StartTheWriter();
      ReadReplies(stream);
   }

   Stream OpenAndNegotiate()
   {
      using var opening = CancellationTokenSource.CreateLinkedTokenSource(_closing.Token);
      using var patience = PoolFreeTimer.Schedule(PatienceForOpeningAndNegotiating, opening.Cancel);
      //hack: flake-hunt instrumentation, never merged.
      var started = System.Diagnostics.Stopwatch.GetTimestamp();
      this.Log().Debug($"FLAKE-HUNT opening connection {_introduction.ConnectionNumber} to {_address}");
      try
      {
         var stream = WithinThePatience(opening, "the connect to complete", OpenStream);
         //The stream is read and written with blocking calls, which only disposing it ends.
         using(opening.Token.Register(stream.Dispose))
         {
            var window = WithinThePatience(opening, "the endpoint to answer the negotiation", _ => ExchangeFraming.NegotiateAsClient(stream, _introduction));
            _state.Update(() => { _window = window; });
         }
         return stream;
      }
      finally
      {
         this.Log().Debug($"FLAKE-HUNT opening connection {_introduction.ConnectionNumber} to {_address} ended after {System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalMilliseconds:F0} ms");
      }
   }

   ///<summary>Runs <paramref name="step"/> of opening the connection, and turns its end by the patience running out into a<br/>
   /// <see cref="TimeoutException"/> that names <paramref name="waitingFor"/>, which closes the connection.</summary>
   ///<remarks>It logs the timeout too: the requests waiting for the connection are then sent over a new connection, and when that<br/>
   /// one works, nothing else would ever tell that they waited <see cref="PatienceForOpeningAndNegotiating"/> first.</remarks>
   T WithinThePatience<T>(CancellationTokenSource opening, string waitingFor, Func<CancellationToken, T> step)
   {
      try { return step(opening.Token); }
      catch(Exception cutShort) when(opening.IsCancellationRequested && !_closing.IsCancellationRequested)
      {
         var timeout = new TimeoutException($"Could not open and negotiate a connection to {_address} within {PatienceForOpeningAndNegotiating.TotalSeconds:0} seconds: it waited for {waitingFor}.", cutShort);
         this.Log().Warning(timeout, "Gave up opening a connection. The requests that waited for it are sent over a new connection.");
         throw timeout;
      }
   }

   ///<summary>Opens the stream and makes it this connection's, which disposes it from then on. A connection that was<br/>
   /// closed while its stream was being opened disposes the stream here: nothing else has seen it.</summary>
   Stream OpenStream(CancellationToken opening)
   {
      var stream = _opener.OpenConnection(_address, opening);
      var closedWhileOpening = _state.Update(() =>
      {
         if(_closed != null) return true;
         _stream = stream;
         return false;
      });
      if(!closedWhileOpening) return stream;

      stream.Dispose();
      throw new OperationCanceledException("The connection was closed while it was being opened.");
   }

   void StartTheWriter()
   {
      var start = _state.Update(() =>
      {
         if(_closed != null) return false;
         _threadsRunning++;
         return true;
      });
      if(start) StartThread(WriteFrames, "writer");
   }

   void ReadReplies(Stream stream)
   {
      while(true)
      {
         var (id, reply) = ExchangeFraming.ReadResponse(stream);
         _state.Update(() =>
         {
            if(!_inFlight.Remove(id, out var exchange)) throw new InvalidDataException($"No outstanding request has exchange id {id}.");
            exchange.Answer(reply);
         });
      }
   }

   void WriteFrames()
   {
      var stream = _state.Read(() => _stream)._assert().NotNull();
      while(_state.UpdateWhen(() => _closed != null || HasAFrameToWrite, ClaimTheNextFrameUnlessClosed) is {} frame)
      {
         if(frame.Encoded is null) ExchangeFraming.WriteCancellation(stream, frame.Id);
         else frame.Encoded.Write(stream, frame.Id);
      }
   }

   ///<summary>Cancellations go out ahead of requests, and regardless of the window. A request goes out while fewer than the<br/>
   /// window are in flight. Once the exchange ids are exhausted, the next request waits for every reply, and then closes the<br/>
   /// connection (<see cref="ClaimTheNextFrameUnlessClosed"/>).</summary>
   bool HasAFrameToWrite => _cancellations.Count != 0 || (_waitingToWrite.Count != 0 && _inFlight.Count < _window && (_lastId < ulong.MaxValue || _inFlight.Count == 0));

   ///<summary>Null once the connection is closed.</summary>
   (ulong Id, ExchangeFraming.EncodedFrame? Encoded)? ClaimTheNextFrameUnlessClosed()
   {
      if(_closed != null) return null;
      if(_cancellations.TryDequeue(out var cancellation)) return (cancellation, null);
      if(_lastId == ulong.MaxValue) throw new IOException("The connection exhausted its exchange ids and drained its outstanding replies.");
      var next = _waitingToWrite.First!.Value;
      _waitingToWrite.RemoveFirst();
      next.WaitingNode = null;
      next.Id = checked(++_lastId);
      _inFlight.Add(next.Id, next);
      return (next.Id, next.Frame);
   }

   ///<summary>Closes the connection, and waits for its two threads to end.</summary>
   public async ValueTask DisposeAsync()
   {
      Close(new ObjectDisposedException(nameof(FramedConnectionEndpointTransportClient)));
      await _state.TryAwaitAsync(() => _threadsRunning == 0).caf();
      _closing.Dispose();
   }

   ///<summary>Ends the connection for <paramref name="cause"/>, unless it has ended already. Every exchange waiting to be<br/>
   /// written ends as certainly never written, and every exchange in flight as unanswered: it may have executed. Ending an<br/>
   /// opening under way, and disposing the stream, ends the reader's and writer's blocking calls.</summary>
   void Close(Exception cause)
   {
      Stream? stream = null;
      var closedNow = _state.Update(() =>
      {
         if(_closed != null) return false;
         _closed = cause;
         stream = _stream;
         foreach(var exchange in _waitingToWrite) exchange.Answer(reply: null);
         foreach(var exchange in _inFlight.Values) exchange.Fail(PeerExchangeFailedException.Unanswered(_address, cause));
         _waitingToWrite.Clear();
         _inFlight.Clear();
         _cancellations.Clear();
         return true;
      });
      if(!closedNow) return;

      _retired(this);
      _closing.Cancel();
      stream?.Dispose();
   }

   ///<summary>One request and its outcome. It ends once, with whichever comes first: its reply, its connection's close, or its<br/>
   /// caller abandoning it. Changed only under the connection's monitor.</summary>
   sealed class Exchange(ExchangeFraming.EncodedFrame frame, bool isTypermedia, bool hasAnAsynchronousCaller)
   {
      readonly TaskCompletionSource<TransportResponse?>? _completion = hasAnAsynchronousCaller ? new(TaskCreationOptions.RunContinuationsAsynchronously) : null;
      TransportResponse? _reply;
      Exception? _failure;

      internal ExchangeFraming.EncodedFrame Frame { get; } = frame;
      internal bool IsTypermedia { get; } = isTypermedia;
      internal LinkedListNode<Exchange>? WaitingNode { get; set; }
      ///<summary>Zero until the writer claims the exchange for writing.</summary>
      internal ulong Id { get; set; }
      internal bool HasEnded { get; private set; }

      ///<summary>What an asynchronous caller awaits.</summary>
      internal Task<TransportResponse?> Completion => _completion._assert().NotNull().Task;

      ///<summary>Ends the exchange with <paramref name="reply"/>: null when the request was certainly never written.</summary>
      internal void Answer(TransportResponse? reply)
      {
         if(HasEnded) return;
         HasEnded = true;
         _reply = reply;
         _completion?.TrySetResult(reply);
      }

      internal void Fail(Exception failure)
      {
         if(HasEnded) return;
         HasEnded = true;
         _failure = failure;
         _completion?.TrySetException(failure);
      }

      ///<summary>For a synchronous caller, once the exchange has ended: its reply, or the failure that ended it, thrown.</summary>
      internal TransportResponse? Outcome()
      {
         State.Assert(HasEnded);
         return _failure == null ? _reply : throw _failure;
      }
   }
}
