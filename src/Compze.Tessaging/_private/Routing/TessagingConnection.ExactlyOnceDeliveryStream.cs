using Compze.Contracts;
using Compze.Internals.Logging;
using Compze.Tessaging.TessageBus._private.Outbox;
using Compze.Threading.ResourceAccess;
using Compze.Tessaging._private.Transport;
using Compze.Tessaging._private.TessagesInFlight;


namespace Compze.Tessaging._private.Routing;

partial class TessagingConnection
{
   ///<summary>The connection's exactly-once delivery stream: the durable, head-of-line send queue backed by the outbox's storage.<br/>
   /// The queue is keyed and ordered by each tessage's delivery stream sequence number (see <see cref="Compze.Tessaging._internal.Transport.DeliveryStreamPosition"/>),<br/>
   /// so the send order is the pair's stream order by construction — whatever order commit hooks and the recovery backlog load<br/>
   /// happened to enqueue in, and with the one legitimate double-enqueue (a commit hook racing the backlog load) collapsing to a<br/>
   /// single entry. The loop does not look past the lowest-sequenced tessage until it is delivered and acknowledged, retrying a<br/>
   /// failed delivery with backoff; the storage bookkeeping (delivered / failed) and the recovery at start — reloading the<br/>
   /// endpoint's undelivered backlog — are what make the guarantee and the ordering survive restarts<br/>
   /// (see <c>src/Compze.Tessaging/dev_docs/tevent-delivery-model.md</c>). A connection carries this stream exactly when the endpoint<br/>
   /// wires the outbox, whose registration grants the router the storage.</summary>
   internal class ExactlyOnceDeliveryStream : IDisposable
   {
      ///<summary>Creates the <see cref="ExactlyOnceDeliveryStream"/> each connection carries. Registered as a component-set member<br/>
      /// by the outbox's wiring, which owns the storage backing every stream: the set's emptiness is what tells the router that the<br/>
      /// endpoint wires no exactly-once delivery, so its connections carry no such stream — the same wiring-supplies-the-legs idiom<br/>
      /// as the <c>IExactlyOnceTeventDeliveryLeg</c> set the <c>IUnitOfWorkTeventPublisher</c> routes through.</summary>
      internal class Factory
      {
         readonly Outbox.ITessageStorage _tessageStorage;

         internal Factory(Outbox.ITessageStorage tessageStorage) => _tessageStorage = tessageStorage;

         internal ExactlyOnceDeliveryStream CreateFor(TessagingConnection connection) => new(connection, _tessageStorage);
      }

      readonly TessagingConnection _connection;
      readonly Outbox.ITessageStorage _tessageStorage;
      //Keyed by delivery stream sequence number: the send loop always leads with the lowest-sequenced undelivered tessage,
      //and a second offer of an already queued sequence number collapses into the existing entry.
      readonly IThreadShared<SortedDictionary<long, TransportTessage.OutGoing>> _queue = IThreadShared.New(new SortedDictionary<long, TransportTessage.OutGoing>());
      readonly AutoResetEvent _signal = new(false);
      Task? _sendLoop;
      int _consecutiveFailures;
      ///<summary>What the stream is doing, for the tessages-in-flight tracker to show when the testing host's wait for no tessages in flight<br/>
      /// times out.</summary>
      readonly TessageHolderStep _step = new("waiting for its send loop to start");
      ///<summary>Reports the failed deliveries of each tessage to the log once per run of them, rather than at every attempt: the head of<br/>
      /// the line is tried again, backing off, until it is delivered.</summary>
      readonly IFailuresReportedOncePerRunForEach<TessageId> _failuresToDeliver;

      internal ExactlyOnceDeliveryStream(TessagingConnection connection, Outbox.ITessageStorage tessageStorage)
      {
         _connection = connection;
         _tessageStorage = tessageStorage;
         _failuresToDeliver = IFailuresReportedOncePerRunForEach.New<TessageId>(
            reportAFailure: (tessageId, failure) => this.Log().Warning(failure, $"Delivery failed for tessage {tessageId} to endpoint {_connection.EndpointInformation.Id}. It is tried again, backing off, and the log reports again only a failure that differs, and the delivery that succeeds."),
            reportTheRecovery: tessageId => this.Log().Info($"Delivered tessage {tessageId} to endpoint {_connection.EndpointInformation.Id}, after failed deliveries."));
      }

      ///<summary>Takes <paramref name="transportTessage"/> into the queue, unless the queue holds it already. The<br/>
      /// tessages-in-flight tracker is told under the queue's lock, both here and as a delivered tessage leaves the queue, so<br/>
      /// that it counts the tessage in flight to the receiver exactly while the queue holds it.</summary>
      internal void Enqueue(TransportTessage.OutGoing transportTessage)
      {
         var sequenceNumber = transportTessage.DeliveryStreamSequenceNumber._assert().NotNull().Value;
         _queue.Locked(queue =>
         {
            if(queue.TryGetValue(sequenceNumber, out var alreadyQueued))
            {
               //One sequence number is one tessage - the outbox save assigned it exactly once - so a second offer can only be
               //the same tessage arriving through the other enqueue path (commit hook vs recovery backlog load).
               State.Assert(alreadyQueued.TessageId == transportTessage.TessageId);
               return;
            }
            queue.Add(sequenceNumber, transportTessage);
            _connection._tessagesInFlightTracker.QueuedForExactlyOnceDelivery(transportTessage, _connection.EndpointInformation.Id, _step);
         });
         _signal.Set();
      }

      internal void Start()
      {
         //The router still holds its monitor. A visible route has already registered its backlog as work in flight.
         _connection._tessagesInFlightTracker.BeganLoadingExactlyOnceBacklog();
         try { _sendLoop = _connection._taskRunner.RunOnNamedThreadAsync($"ExactlyOnceDelivery-{_connection.EndpointInformation.Id.Value:N}", SendLoop, ThreadPriority.BelowNormal); }
         catch
         {
            _connection._tessagesInFlightTracker.FinishedLoadingExactlyOnceBacklog();
            throw;
         }
      }

      ///<summary>Joins the actual send loop. The router bounds a connection drop and the endpoint bounds a stop attempt.</summary>
      internal Task AwaitSendLoopTerminationAsync() => _sendLoop ?? Task.CompletedTask;

      //In-order delivery survives recovery: each backlog tessage re-enters the queue at its delivery stream sequence number,
      //so the send loop leads with the oldest undelivered tessage again - the sequence-keyed queue makes the enqueue order,
      //including a commit hook racing this load, irrelevant.
      void LoadUndeliveredTessages()
      {
         _step.Began("loading the tessages to the receiver that the endpoint's earlier processes left undelivered");
         //The stream is a dedicated-thread head-of-line pump, deliberately synchronous - it bridges its storage's async calls
         //the same way it already bridges the transport post below.
#pragma warning disable VSTHRD002 // Runs on the delivery stream's own thread, before it sends its first head.
         var undelivered = _tessageStorage.GetUndeliveredTessagesForEndpointAsync(_connection.EndpointInformation.Id, _connection._cancellationSource.Token).GetAwaiter().GetResult();
#pragma warning restore VSTHRD002
         if(undelivered.Count == 0) return;

         this.Log().Info($"Loading {undelivered.Count} undelivered tessage(s) for recovery to endpoint {_connection.EndpointInformation.Id}");
         foreach(var undeliveredTessage in undelivered)
         {
            _connection._cancellationSource.Token.ThrowIfCancellationRequested();
            var tessageType = undeliveredTessage.TypeId.Type;
            var tessage = _connection._serializer.DeserializeTessage(tessageType, undeliveredTessage.SerializedTessage);
            _connection.EnqueueForExactlyOnceDelivery(new TransportTessage.OutGoing(undeliveredTessage.TypeId, undeliveredTessage.SerializedTessage, tessage, undeliveredTessage.TessageId, undeliveredTessage.DeliveryStreamSequenceNumber));
         }
      }

      void SendLoop()
      {
         this.Log().Info($"Started exactly-once delivery loop for endpoint {_connection.EndpointInformation.Id}");

         try
         {
            try { LoadUndeliveredTessages(); }
            finally { _connection._tessagesInFlightTracker.FinishedLoadingExactlyOnceBacklog(); }
            while(!_connection._cancellationSource.IsCancellationRequested)
            {
               //The lowest-sequenced undelivered tessage: head-of-line in the pair's delivery stream order.
               var pending = _queue.Locked(queue => queue.Count > 0 ? queue.First().Value : null);

               if(pending == null)
               {
                  _step.Began("waiting to be woken for a tessage to deliver");
                  WaitHandle.WaitAny([_signal, _connection._cancellationSource.Token.WaitHandle]);
                  continue;
               }

               var attempt = TrySend(pending);
               if(attempt == DeliveryAttempt.Delivered)
               {
                  _queue.Locked(queue =>
                  {
                     queue.Remove(pending.DeliveryStreamSequenceNumber._assert().NotNull().Value);
                     _connection._tessagesInFlightTracker.ExactlyOnceDeliveryCompleted(pending, _connection.EndpointInformation.Id);
                  });

                  _consecutiveFailures = 0;
               } else if(attempt == DeliveryAttempt.FailedToBeTriedAgainAtOnce)
               {
                  _consecutiveFailures = 0;
               } else
               {
                  _consecutiveFailures++;
                  var backoff = TimeSpan.FromSeconds(0.5 * Math.Pow(2, Math.Min(_consecutiveFailures - 1, 7)));
                  _step.Began("backing off before delivering it again, after a failed delivery", pending.TessageId);
                  this.Log().Debug($"Backing off exactly-once delivery to endpoint {_connection.EndpointInformation.Id} for {backoff.TotalSeconds:F1}s (consecutive failures: {_consecutiveFailures})");
                  WaitHandle.WaitAny([_signal, _connection._cancellationSource.Token.WaitHandle], backoff);
               }
            }
         }
         //The stop cancelled an in-flight send, or disposed what it used. Any other such exception is a failure, and fatal.
         catch(OperationCanceledException) when(_connection._cancellationSource.IsCancellationRequested) {}
         catch(ObjectDisposedException) when(_connection._cancellationSource.IsCancellationRequested) {}

         this.Log().Info($"Stopped exactly-once delivery loop for endpoint {_connection.EndpointInformation.Id}");
      }

      ///<summary>What came of an attempt to deliver the tessage at the head of the line.</summary>
      enum DeliveryAttempt
      {
         ///<summary>The receiver admitted it, or had it already.</summary>
         Delivered,

         ///<summary>It failed, and is tried again after a wait that grows with each failure in a row.</summary>
         FailedToBeTriedAgainLater,

         ///<summary>It failed, and what failed it is put right: it is tried again at once.</summary>
         FailedToBeTriedAgainAtOnce
      }

      ///<summary>Delivers <paramref name="pending"/>, and reports what came of it. A delivery the peer's absence or the peer's own<br/>
      /// failure defeated is recorded and tried again; a failure of this endpoint's own, such as of its storage, propagates out of<br/>
      /// the send loop, and is fatal.</summary>
      DeliveryAttempt TrySend(TransportTessage.OutGoing pending)
      {
#pragma warning disable VSTHRD002 // On the delivery stream's own named thread (RunOnNamedThreadAsync): the waits hold no thread-pool thread.
         //Freshly computed per attempt: sender-side stranding can punch a hole below the pending tessage
         //between attempts, and a refused attempt heals exactly by redeclaring the predecessor the durable rows now name.
         _step.Began("reading the delivery stream sequence number of its predecessor", pending.TessageId);
         var predecessorSequenceNumber = _tessageStorage.GetDeliveryStreamPredecessorSequenceNumberAsync(_connection.EndpointInformation.Id, pending.DeliveryStreamSequenceNumber._assert().NotNull().Value, _connection._cancellationSource.Token).GetAwaiter().GetResult();
         _step.Began("posting it to the receiver", pending.TessageId);
         try
         {
            _connection._transportMessagePoster.PostAsync(pending, _connection.RemoteAddress, predecessorSequenceNumber, _connection._cancellationSource.Token).GetAwaiter().GetResult();
         }
         //The peer isn't there, or answered with a failure of its own, such as refusing the tessage until its predecessor has
         //arrived. Both are the peer's to resolve, and the next attempt delivers the tessage once it has: the receiver drops a
         //copy it already has.
         catch(PeerExchangeFailedException exception)
         {
            //The stop broke the in-flight send: not a delivery failure. The tessage stays undelivered in the outbox and is
            //delivered at the next start.
            _connection._cancellationSource.Token.ThrowIfCancellationRequested();
            _failuresToDeliver.Report(pending.TessageId, exception);
            _step.Began("recording that its delivery failed", pending.TessageId);
            _tessageStorage.RecordDeliveryFailureAsync(pending.TessageId, _connection.EndpointInformation.Id, exception, _connection._cancellationSource.Token).GetAwaiter().GetResult();
            if(!TheReceiverAdmittedAStrandedTessage(exception, predecessorSequenceNumber, out var lastAdmitted)) return DeliveryAttempt.FailedToBeTriedAgainLater;

            _step.Began("recording as received the stranded tessage that its receiver said it admitted", pending.TessageId);
            _tessageStorage.RecordTheStrandedTessageAtAsReceivedAsync(_connection.EndpointInformation.Id, lastAdmitted, _connection._cancellationSource.Token).GetAwaiter().GetResult();
            return DeliveryAttempt.FailedToBeTriedAgainAtOnce;
         }

         this.Log().Debug($"Delivered tessage {pending.TessageId} to endpoint {_connection.EndpointInformation.Id}");
         _failuresToDeliver.ARoundSucceeded(pending.TessageId);
         //The peer confirmed durable admission. Settle this exact receiver row before retiring the stream.
         _step.Began("marking it as received", pending.TessageId);
         _tessageStorage.MarkAsReceivedAsync(pending.TessageId, _connection.EndpointInformation.Id).GetAwaiter().GetResult();
#pragma warning restore VSTHRD002
         return DeliveryAttempt.Delivered;
      }

      ///<summary>Whether the receiver refused the delivery that <paramref name="failure"/> failed since it admitted a tessage this<br/>
      /// endpoint had not recorded as received, and then stranded: the last it admitted, <paramref name="lastAdmitted"/>, lies above<br/>
      /// the predecessor the delivery declared, <paramref name="declaredPredecessor"/>.</summary>
      ///<remarks>Every row between the declared predecessor and the tessage delivered is stranded and unreceived: that is what the<br/>
      /// declared predecessor skips. One of them admitted by the receiver was delivered, and its answer lost, as when this endpoint<br/>
      /// crashed or the connection broke, before the receiver's advertisement dropped its type and the row was stranded. The stream<br/>
      /// delivers one tessage at a time, and each once the one before it is recorded as received, so the only one admitted and not<br/>
      /// recorded is the last the receiver admitted. Once it is recorded as received, the next attempt declares it, and the receiver<br/>
      /// admits by the rule it always does. The rows between that were never delivered stay stranded.</remarks>
      static bool TheReceiverAdmittedAStrandedTessage(PeerExchangeFailedException failure, long declaredPredecessor, out long lastAdmitted)
      {
         lastAdmitted = failure.CallerException is DeliveryRefusedAwaitingItsPredecessorException refusal ? refusal.LastAdmittedSequenceNumber : 0;
         return lastAdmitted > declaredPredecessor;
      }

      public void Dispose() => _signal.Dispose();
   }
}
