using System.Net.Sockets;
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
/// reader thread opens the connection, negotiates, starts the writer thread, and then reads each reply and passes it to its<br/>
/// exchange. The writer thread writes the exchanges waiting to be written, in the order they were enqueued, while fewer than<br/>
/// the window are in flight.</remarks>
///<remarks>Every caller enqueues its exchange on the one queue, under the connection's monitor. The two kinds of caller differ<br/>
/// only in how they wait for the reply: a synchronous caller (<see cref="ExchangeSynchronously"/>) with a blocking wait on the monitor,<br/>
/// which the reader's update wakes; an asynchronous one (<see cref="ExchangeAsync"/>) by awaiting a task that the same update<br/>
/// completes.</remarks>
sealed class ClientConnection : IAsyncDisposable
{
   //review: Within a second of failing in the across-machines lab on 2026-12-02, with wire version 2, while the server's acceptance
   //   waited for a superseded connection's reader. Since version 3 the acceptance no longer waits for it, but the budget deserves a look.
   static readonly TimeSpan OpenAndNegotiateTimeout = TimeSpan.FromSeconds(10);

   readonly IConnectionOpener _opener;
   readonly EndpointAddress _address;
   readonly ExchangeFraming.ClientIntroduction _introduction;
   readonly Action<ClientConnection> _retired;
   readonly IAwaitableMonitor _state = IAwaitableMonitor.New();
   readonly CancellationTokenSource _closing = new();
   readonly LinkedList<Exchange> _writeQueue = [];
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
      StartThread(RunReader, "reader");
   }

   ///<summary>A synchronous caller's exchange: enqueues <paramref name="request"/>, and waits on this thread for its reply. Null<br/>
   /// when the request was certainly never written, so a replacement connection can send it.</summary>
   internal TransportResponse? ExchangeSynchronously(TransportRequest request, CancellationToken token)
   {
      var exchange = new Exchange(ExchangeFraming.EncodeRequest(request), TransportRequest.IsTypermedia(request.Kind), isAsync: false);
      if(!TryEnqueue(exchange)) return null;
      try { _state.TryAwait(() => exchange.HasEnded, token); }
      catch(OperationCanceledException) when(token.IsCancellationRequested) { Abandon(exchange, token); }
      return _state.Read(exchange.GetOutcome);
   }

   ///<summary>An asynchronous caller's exchange: enqueues <paramref name="request"/>, and awaits its reply. Null when the request<br/>
   /// was certainly never written, so a replacement connection can send it.</summary>
   internal async Task<TransportResponse?> ExchangeAsync(TransportRequest request, CancellationToken token)
   {
      var exchange = new Exchange(ExchangeFraming.EncodeRequest(request), TransportRequest.IsTypermedia(request.Kind), isAsync: true);
      if(!TryEnqueue(exchange)) return null;
      using var cancellationRegistration = token.Register(() => Abandon(exchange, token));
      return await exchange.Completion.caf();
   }

   bool TryEnqueue(Exchange exchange) => _state.Update(() =>
   {
      if(_closed != null) return false;
      exchange.WaitingNode = _writeQueue.AddLast(exchange);
      return true;
   });

   ///<summary>Ends an exchange whose caller stopped waiting for it. One the writer hasn't claimed leaves the queue. One it has<br/>
   /// claimed retains its window slot until the reply arrives. The server receives a cancellation for a typermedia call and<br/>
   /// may stop executing.</summary>
   void Abandon(Exchange exchange, CancellationToken token) => _state.Update(() =>
   {
      if(exchange.HasEnded) return;
      var claimed = exchange.Id != 0;
      if(!claimed) _writeQueue.Remove(exchange.WaitingNode!);
      else if(exchange.IsTypermedia) _cancellations.Enqueue(exchange.Id);
      exchange.Fail(new RemoteCallCanceledException(claimed, token));
   });

   internal PeerExchangeFailedException CreatePreSendFailure() => _state.Read(() =>
   {
      var details = $"Could not send to {_address}: {_closed!.Message}";
      return IsServerUnreachable ? PeerExchangeFailedException.FromUnreachablePeer(details, _closed) : PeerExchangeFailedException.FromSendPreparationFailure(details, _closed);
   });

   PeerExchangeFailedException CreateMissingReplyFailure(Exception cause) =>
      IsServerUnreachable ? PeerExchangeFailedException.FromLostConnection(_address, cause) : PeerExchangeFailedException.FromMissingReply(_address, cause);

   ///<summary>Whether the connection ended because no server could be reached at the address: none is there, it did not respond in time, or<br/>
   /// the connection broke. Every other end has a cause that calling again does not remove, such as a server that denies access or speaks<br/>
   /// another version of the protocol, or this client's disposal.</summary>
   bool IsServerUnreachable => _closed is IOException or SocketException or TimeoutException;

   ///<summary>Whether a replacement connection to the same address could work where this one ended. Not when no server<br/>
   /// is at the address, when the server denies access, does not speak the protocol or speaks another version of it, or when<br/>
   /// this client was disposed.</summary>
   internal bool CanReconnect => _state.Read(() => _closed is not (NoServerAtAddressException or UnauthorizedAccessException or InvalidDataException or ProtocolVersionMismatchException or ObjectDisposedException));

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

   void RunReader()
   {
      var stream = OpenAndNegotiate();
      StartWriter();
      ReadReplies(stream);
   }

   Stream OpenAndNegotiate()
   {
      using var opening = CancellationTokenSource.CreateLinkedTokenSource(_closing.Token);
      using var openingTimer = DedicatedThreadTimer.Schedule(OpenAndNegotiateTimeout, opening.Cancel);
      var stream = RunWithOpeningTimeout(opening, "the connect to complete", OpenStream);
      //The stream is read and written with blocking calls, which only disposing it ends.
      using(opening.Token.Register(stream.Dispose))
      {
         var window = RunWithOpeningTimeout(opening, "the endpoint to respond to the negotiation", _ => ExchangeFraming.NegotiateAsClient(stream, _introduction));
         _state.Update(() => { _window = window; });
      }
      return stream;
   }

   ///<summary>Runs one opening <paramref name="step"/> and converts a timeout into a <see cref="TimeoutException"/><br/>
   /// identifying <paramref name="operationDescription"/>. Logs the delay even if a replacement connection succeeds.</summary>
   T RunWithOpeningTimeout<T>(CancellationTokenSource opening, string operationDescription, Func<CancellationToken, T> step)
   {
      try { return step(opening.Token); }
      catch(Exception cutShort) when(opening.IsCancellationRequested && !_closing.IsCancellationRequested)
      {
         var timeout = new TimeoutException($"Could not open and negotiate a connection to {_address} within {OpenAndNegotiateTimeout.TotalSeconds:0} seconds: it waited for {operationDescription}.", cutShort);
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

   void StartWriter()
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
            exchange.Complete(reply);
         });
      }
   }

   void WriteFrames()
   {
      var stream = _state.Read(() => _stream)._assert().NotNull();
      while(_state.UpdateWhen(() => _closed != null || HasWritableFrame, DequeueFrameIfOpen) is {} frame)
      {
         if(frame.Encoded is null) ExchangeFraming.WriteCancellation(stream, frame.Id);
         else frame.Encoded.Write(stream, frame.Id);
      }
   }

   ///<summary>Cancellations go out ahead of requests, and regardless of the window. A request goes out while fewer than the<br/>
   /// window are in flight. Once the exchange ids are exhausted, the next request waits for every reply, and then closes the<br/>
   /// connection (<see cref="DequeueFrameIfOpen"/>).</summary>
   bool HasWritableFrame => _cancellations.Count != 0 || (_writeQueue.Count != 0 && _inFlight.Count < _window && (_lastId < ulong.MaxValue || _inFlight.Count == 0));

   ///<summary>Null once the connection is closed.</summary>
   (ulong Id, ExchangeFraming.EncodedFrame? Encoded)? DequeueFrameIfOpen()
   {
      if(_closed != null) return null;
      if(_cancellations.TryDequeue(out var cancellation)) return (cancellation, null);
      if(_lastId == ulong.MaxValue) throw new IOException("The connection exhausted its exchange ids and drained its outstanding replies.");
      var next = _writeQueue.First!.Value;
      _writeQueue.RemoveFirst();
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
   /// written ends as certainly never written, and every exchange in flight as missing a reply: it may have executed. Ending an<br/>
   /// opening under way, and disposing the stream, ends the reader's and writer's blocking calls.</summary>
   void Close(Exception cause)
   {
      Stream? stream = null;
      var closedNow = _state.Update(() =>
      {
         if(_closed != null) return false;
         _closed = cause;
         stream = _stream;
         foreach(var exchange in _writeQueue) exchange.Complete(reply: null);
         foreach(var exchange in _inFlight.Values) exchange.Fail(CreateMissingReplyFailure(cause));
         _writeQueue.Clear();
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
   sealed class Exchange(ExchangeFraming.EncodedFrame frame, bool isTypermedia, bool isAsync)
   {
      readonly TaskCompletionSource<TransportResponse?>? _completion = isAsync ? new(TaskCreationOptions.RunContinuationsAsynchronously) : null;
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
      internal void Complete(TransportResponse? reply)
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
      internal TransportResponse? GetOutcome()
      {
         State.Assert(HasEnded);
         return _failure == null ? _reply : throw _failure;
      }
   }
}
