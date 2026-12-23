using Compze.Contracts;
using Compze.Tessaging.Endpoints;
using Compze.Internals.Logging;
using Compze.Tessaging.TessageBus._private.GoneTypes;
using Compze.Tessaging.TessageBus._private.Outbox;
using Compze.Threading.ResourceAccess;
using Compze.Tessaging._private.Transport;
using Compze.Tessaging._private.TessagesInFlight;


namespace Compze.Tessaging._private.Routing;

partial class TessagingConnection
{
   ///<summary>The connection's exactly-once delivery stream: the durable, head-of-line send queue backed by the outbox's storage.<br/>
   /// The queue is keyed and ordered by each tessage's delivery stream sequence number (see <see cref="Compze.Tessaging._internal.Transport.DeliveryStreamPosition"/>),<br/>
   /// so the send order is the pair's stream order by construction — whatever order the outbox's numbering and the recovery<br/>
   /// backlog load happened to enqueue in, and with the one legitimate double-enqueue (a round of the numbering racing the backlog<br/>
   /// load) collapsing to a single entry. The loop delivers the run of consecutive tessages at the head of the queue in one exchange, and looks past it<br/>
   /// only once it is delivered and acknowledged, retrying a failed delivery with backoff; the storage bookkeeping (delivered / failed) and the recovery at start — reloading the<br/>
   /// endpoint's undelivered backlog — are what make the guarantee and the ordering survive restarts<br/>
   /// (see <c>src/Compze.Tessaging/dev_docs/tevent-delivery-model.md</c>). A connection carries this stream exactly when the endpoint<br/>
   /// wires the outbox, whose registration grants the router the storage.</summary>
   internal class ExactlyOnceDeliveryStream : IDisposable
   {
      ///<summary>Creates the <see cref="ExactlyOnceDeliveryStream"/> each connection carries. Registered as a component-set member<br/>
      /// by the outbox's wiring, which owns the storage backing every stream: an empty set indicates to the router that the<br/>
      /// endpoint wires no exactly-once delivery, so its connections carry no such stream — the same wiring-supplies-the-legs idiom<br/>
      /// as the <c>IExactlyOnceTeventDeliveryLeg</c> set the <c>IUnitOfWorkTeventPublisher</c> routes through.</summary>
      internal class Factory
      {
         readonly Outbox.ITessageStorage _tessageStorage;
         readonly Outbox.Numbering _numbering;
         readonly Outbox.Cleanup _cleanup;

         ///<param name="tessageStorage">The outbox's storage, which backs every stream.</param>
         ///<param name="numbering">The outbox's numbering of its committed rows, which each stream requests.</param>
         ///<param name="cleanup">The outbox cleanup worker notified by each stream after marking a batch as received.</param>
         internal Factory(Outbox.ITessageStorage tessageStorage, Outbox.Numbering numbering, Outbox.Cleanup cleanup)
         {
            _tessageStorage = tessageStorage;
            _numbering = numbering;
            _cleanup = cleanup;
         }

         internal ExactlyOnceDeliveryStream Create(TessagingConnection connection) => new(connection, _tessageStorage, _numbering, _cleanup);
      }

      ///<summary>The most tessages one exchange delivers.<br/>
      /// Their mark as received is one update of as many rows, well below SQL Server's lock escalation threshold of 5,000 locks on a table.</summary>
      const int MaxBatchSize = 100;

      ///<summary>The most characters of their bodies the tessages of one exchange have, unless its first tessage alone has more.</summary>
      const long MaxBatchBodyCharacters = 1_000_000;

      readonly TessagingConnection _connection;
      readonly Outbox.ITessageStorage _tessageStorage;
      readonly Outbox.Numbering _numbering;
      readonly Outbox.Cleanup _cleanup;
      //Keyed by delivery stream sequence number: the send loop always leads with the lowest-sequenced undelivered tessage,
      //and a second offer of an already queued sequence number collapses into the existing entry.
      readonly IThreadShared<SortedDictionary<long, TransportTessage.Outgoing>> _queue = IThreadShared.New(new SortedDictionary<long, TransportTessage.Outgoing>());
      readonly AutoResetEvent _signal = new(false);
      Task? _sendLoop;
      int _consecutiveFailures;

      ///<summary>What the receiver has admitted that this endpoint has no tessage for, when that is what it rejected the head of the queue for: null<br/>
      /// otherwise, and again once that head is delivered.</summary>
      AdmissionWithoutTessage? _admissionWithoutTessage;

      ///<summary>What the stream is doing, for the tessages-in-flight tracker to show when the testing host's wait for no tessages in flight<br/>
      /// times out.</summary>
      readonly TessageHolderStep _step = new("waiting for its send loop to start");
      ///<summary>Reports the failed deliveries of each tessage to the log once per run of them, rather than at every attempt: the head of<br/>
      /// the queue is retried, backing off, until it is delivered.</summary>
      readonly IDeduplicatingFailureReporter<TessageId> _deliveryFailures;

      internal ExactlyOnceDeliveryStream(TessagingConnection connection, Outbox.ITessageStorage tessageStorage, Outbox.Numbering numbering, Outbox.Cleanup cleanup)
      {
         _connection = connection;
         _tessageStorage = tessageStorage;
         _numbering = numbering;
         _cleanup = cleanup;
         _deliveryFailures = IDeduplicatingFailureReporter.New<TessageId>(
            onFailure: (tessageId, failure) => this.Log().Warning(failure, $"Delivery failed for tessage {tessageId} to endpoint {_connection.EndpointInformation.Id}. It is retried, backing off, and the log reports again only a failure that differs, and the delivery that succeeds."),
            onRecovery: tessageId => this.Log().Info($"Delivered tessage {tessageId} to endpoint {_connection.EndpointInformation.Id}, after failed deliveries."));
      }

      ///<summary>Takes <paramref name="transportTessages"/> into the queue together, each unless the queue holds it already: the send<br/>
      /// loop finds them all, never the first few alone in a batch of their own. The tessages-in-flight tracker is notified under the<br/>
      /// queue's lock, both here and as a delivered tessage leaves the queue, so that it counts the tessage in flight to the receiver<br/>
      /// exactly while the queue holds it.</summary>
      internal void Enqueue(IReadOnlyList<TransportTessage.Outgoing> transportTessages)
      {
         _queue.Locked(queue =>
         {
            foreach(var transportTessage in transportTessages) EnqueueIfAbsent(queue, transportTessage);
         });
         _signal.Set();
      }

      void EnqueueIfAbsent(SortedDictionary<long, TransportTessage.Outgoing> queue, TransportTessage.Outgoing transportTessage)
      {
         var sequenceNumber = transportTessage.DeliveryStreamSequenceNumber._assert().NotNull().Value;
         if(queue.TryGetValue(sequenceNumber, out var alreadyQueued))
         {
            //One sequence number is one tessage - the outbox's numbering assigned it exactly once - so a second offer can only be
            //the same tessage arriving through the other enqueue path (a round of the numbering vs the recovery backlog load).
            State.Assert(alreadyQueued.TessageId == transportTessage.TessageId);
            return;
         }
         queue.Add(sequenceNumber, transportTessage);
         _connection._tessagesInFlightTracker.QueuedForExactlyOnceDelivery(transportTessage, _connection.EndpointInformation.Id, _step);
      }

      internal void Start()
      {
         //The router still holds its monitor. A visible route has already registered its backlog as work in flight.
         _connection._tessagesInFlightTracker.ExactlyOnceBacklogLoadStarted();
         //Registered before the backlog loads, so that what the outbox's numbering numbers from now on reaches the queue, and what it
         //numbered before is in the backlog.
         _registeredReceiverId = _connection.EndpointInformation.Id;
         _numbering.Register(_registeredReceiverId, this);
         try { _sendLoop = _connection._taskRunner.RunOnNamedThreadAsync($"ExactlyOnceDelivery-{_connection.EndpointInformation.Id.Value:N}", SendLoop, ThreadPriority.BelowNormal); }
         catch
         {
            _connection._tessagesInFlightTracker.ExactlyOnceBacklogLoadFinished();
            throw;
         }
      }

      ///<summary>Joins the actual send loop. The router bounds a connection drop and the endpoint bounds a stop attempt.</summary>
      internal Task AwaitSendLoopTerminationAsync() => _sendLoop ?? Task.CompletedTask;

      //In-order delivery survives recovery: each backlog tessage re-enters the queue at its delivery stream sequence number,
      //so the send loop leads with the oldest undelivered tessage again - the sequence-keyed queue makes the enqueue order,
      //including a round of the outbox's numbering racing this load, irrelevant. A row the numbering has yet to number is not in
      //the backlog: the next numbering round enqueues it. The stored body goes out as it is, never deserialized here: this
      //process may no longer read a body that its receiver reads.
      void LoadUndeliveredTessages()
      {
         _step.StartStep("loading the tessages to the receiver that the endpoint's earlier processes left undelivered");
         //The stream is a dedicated-thread head-of-line pump, deliberately synchronous - it bridges its storage's async calls
         //the same way it already bridges the transport post below.
#pragma warning disable VSTHRD002 // Runs on the delivery stream's own thread, before it sends its first head.
         var undelivered = _tessageStorage.GetUndeliveredTessagesForEndpointAsync(_connection.EndpointInformation.Id, _connection._cancellationSource.Token).GetAwaiter().GetResult();
#pragma warning restore VSTHRD002
         if(undelivered.Count == 0) return;

         this.Log().Info($"Loading {undelivered.Count} undelivered tessage(s) for recovery to endpoint {_connection.EndpointInformation.Id}");
         _connection._cancellationSource.Token.ThrowIfCancellationRequested();
         Enqueue([..undelivered.Where(it => it.DeliveryStreamSequenceNumber != null)
                               .Select(it => new TransportTessage.Outgoing(it.TypeId, it.SerializedTessage, it.TessageId, it.DeliveryStreamSequenceNumber))]);
      }

      void SendLoop()
      {
         this.Log().Info($"Started exactly-once delivery loop for endpoint {_connection.EndpointInformation.Id}");

         try
         {
            try { LoadUndeliveredTessages(); }
            finally { _connection._tessagesInFlightTracker.ExactlyOnceBacklogLoadFinished(); }
            while(!_connection._cancellationSource.IsCancellationRequested)
            {
               var batch = _queue.Locked(GetNextBatch);

               if(batch.Count == 0)
               {
                  _step.StartStep("waiting to be woken for a tessage to deliver");
                  WaitHandle.WaitAny([_signal, _connection._cancellationSource.Token.WaitHandle]);
                  continue;
               }

               var attempt = TrySend(batch);
               if(attempt == DeliveryAttemptResult.Delivered)
               {
                  _queue.Locked(queue =>
                  {
                     foreach(var delivered in batch)
                     {
                        queue.Remove(delivered.DeliveryStreamSequenceNumber._assert().NotNull().Value);
                        _connection._tessagesInFlightTracker.ExactlyOnceDeliveryCompleted(delivered, _connection.EndpointInformation.Id);
                     }
                  });

                  _consecutiveFailures = 0;
               } else if(attempt == DeliveryAttemptResult.RetryImmediately)
               {
                  _consecutiveFailures = 0;
               } else
               {
                  _consecutiveFailures++;
                  var backoff = TimeSpan.FromSeconds(0.5 * Math.Pow(2, Math.Min(_consecutiveFailures - 1, 7)));
                  _step.StartStep("backing off before delivering it again, after a failed delivery", batch[0].TessageId);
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

      ///<summary>What came of an attempt to deliver the tessage at the head of the queue.</summary>
      enum DeliveryAttemptResult
      {
         ///<summary>The receiver admitted it, or had it already.</summary>
         Delivered,

         ///<summary>It failed, and is retried after a wait that grows with each failure in a row.</summary>
         RetryWithBackoff,

         ///<summary>It failed, and what failed it is put right: it is retried at once.</summary>
         RetryImmediately
      }

      ///<summary>The tessages the stream delivers next, in one exchange: the lowest-sequenced waiting tessage, the head of the queue in<br/>
      /// the pair's delivery stream, and each waiting tessage whose sequence number follows the previous one's, up to<br/>
      /// <see cref="MaxBatchSize"/> and <see cref="MaxBatchBodyCharacters"/>. A tessage not yet queued, or stranded,<br/>
      /// ends the batch: there is no row between two consecutive sequence numbers, so each tessage after the head declares the one<br/>
      /// before it as its predecessor.</summary>
      static IReadOnlyList<TransportTessage.Outgoing> GetNextBatch(SortedDictionary<long, TransportTessage.Outgoing> queue)
      {
         var batch = new List<TransportTessage.Outgoing>();
         var bodyCharacters = 0L;
         foreach(var (sequenceNumber, tessage) in queue)
         {
            if(batch.Count > 0 && (sequenceNumber != batch[^1].DeliveryStreamSequenceNumber + 1
                                || batch.Count == MaxBatchSize
                                || bodyCharacters + tessage.Body.Length > MaxBatchBodyCharacters)) break;
            batch.Add(tessage);
            bodyCharacters += tessage.Body.Length;
         }
         return batch;
      }

      ///<summary>Delivers <paramref name="batch"/> in one exchange, and reports whether it was delivered. A delivery the peer's absence<br/>
      /// or the peer's own failure defeated is recorded on its first tessage, and retried; a failure of this endpoint's own,<br/>
      /// such as of its storage, propagates out of the send loop, and is fatal.</summary>
      DeliveryAttemptResult TrySend(IReadOnlyList<TransportTessage.Outgoing> batch)
      {
         var pending = batch[0];
#pragma warning disable VSTHRD002 // On the delivery stream's own named thread (RunOnNamedThreadAsync): the waits hold no thread-pool thread.
         //Stranding can change the predecessor between delivery attempts. Recompute it from storage
         //so a retry after rejection declares the current predecessor.
         _step.StartStep("reading the delivery stream sequence number of its predecessor", pending.TessageId);
         var sequenceNumber = pending.DeliveryStreamSequenceNumber._assert().NotNull().Value;
         var storedPredecessorSequenceNumber = _tessageStorage.GetDeliveryStreamPredecessorSequenceNumberAsync(_connection.EndpointInformation.Id, sequenceNumber, _connection._cancellationSource.Token).GetAwaiter().GetResult();
         var predecessorSequenceNumber = Math.Max(storedPredecessorSequenceNumber, _admissionWithoutTessage?.GetPredecessorOf(sequenceNumber) ?? 0);
         _step.StartStep(batch.Count == 1 ? "posting it to the receiver" : $"posting it to the receiver, with the {batch.Count - 1} tessages after it", pending.TessageId);
         try
         {
            _connection._transportMessagePoster.PostAsync(PairWithPredecessors(batch, predecessorSequenceNumber), _connection.RemoteAddress, _connection._cancellationSource.Token).GetAwaiter().GetResult();
         }
         //The peer isn't there, or responded with a failure of its own, such as rejecting the tessage until its predecessor has
         //arrived. Both are the peer's to resolve, and the next attempt delivers the tessage once it has: the receiver drops a
         //copy it already has.
         catch(PeerExchangeFailedException exception)
         {
            //The stop broke the in-flight send: not a delivery failure. The tessage stays undelivered in the outbox and is
            //delivered at the next start.
            _connection._cancellationSource.Token.ThrowIfCancellationRequested();
            _deliveryFailures.Report(pending.TessageId, exception);
            _step.StartStep("recording that its delivery failed", pending.TessageId);
            _tessageStorage.RecordDeliveryFailureAsync(pending.TessageId, _connection.EndpointInformation.Id, exception, _connection._cancellationSource.Token).GetAwaiter().GetResult();
            if(!HasReceiverAdmittedMoreThanDeclared(exception, predecessorSequenceNumber, out var lastAdmitted)) return DeliveryAttemptResult.RetryWithBackoff;

            State.Assert(lastAdmitted < sequenceNumber, $"Endpoint {_connection.EndpointInformation.Id} rejected the tessage at sequence number {sequenceNumber} of the delivery stream to it, and said that the last it admitted is at {lastAdmitted}: it then has this tessage already, and never rejects one that it has.");
            _step.StartStep("recording as received the stranded tessage that its receiver said it admitted", pending.TessageId);
            if(!_tessageStorage.TryMarkStrandedTessageAsReceivedAsync(_connection.EndpointInformation.Id, lastAdmitted, _connection._cancellationSource.Token).GetAwaiter().GetResult())
               AcceptAdmissionWithoutTessage(new AdmissionWithoutTessage(lastAdmitted, sequenceNumber));
            return DeliveryAttemptResult.RetryImmediately;
         }

         this.Log().Debug($"Delivered {batch.Count} tessage(s), the first {pending.TessageId}, to endpoint {_connection.EndpointInformation.Id}");
         _deliveryFailures.ReportSuccess(pending.TessageId);
         _admissionWithoutTessage = null;
         //The peer confirmed durable admission. Settle these exact receiver rows before retiring the stream.
         _step.StartStep(batch.Count == 1 ? "marking it as received" : $"marking it as received, with the {batch.Count - 1} tessages after it", pending.TessageId);
         _tessageStorage.MarkAsReceivedAsync([..batch.Select(it => it.TessageId)], _connection.EndpointInformation.Id).GetAwaiter().GetResult();
         _cleanup.RequestCleanup(_connection.EndpointInformation.Id);
#pragma warning restore VSTHRD002
         return DeliveryAttemptResult.Delivered;
      }

      ///<summary>Whether the receiver rejected the delivery that <paramref name="failure"/> failed since it admitted a tessage this<br/>
      /// endpoint has not recorded as received, and will not send again: the last it admitted, <paramref name="lastAdmitted"/>, lies above<br/>
      /// the predecessor the delivery declared, <paramref name="declaredPredecessor"/>.</summary>
      ///<remarks>
      ///<para>Every row between the declared predecessor and the tessage delivered is stranded and unreceived, or has been deleted: that is what the<br/>
      /// declared predecessor skips. Those of the tessages there that the receiver admitted were delivered in a batch whose acknowledgement was<br/>
      /// lost, as when this endpoint crashed or the connection broke. After that, the receiver's advertisement dropped their types, and the<br/>
      /// rows were stranded, or someone deleted them, as with the SQL of <see cref="PendingTessages.AssertNoTypeIsGoneAsync"/>.</para>
      ///<para>Once the last the receiver admitted is recorded as received, or accepted as an <see cref="AdmissionWithoutTessage"/>, the next attempt<br/>
      /// declares it, and the receiver admits by the rule it always does. The other stranded rows stay as they are: this endpoint can't<br/>
      /// distinguish those that the receiver admitted from those that were never delivered.</para>
      ///</remarks>
      static bool HasReceiverAdmittedMoreThanDeclared(PeerExchangeFailedException failure, long declaredPredecessor, out long lastAdmitted)
      {
         //bug: of a batch the receiver admitted, whose acknowledgement was lost, and whose rows were then stranded, only the last is recorded as
         //   received: the others stay recorded as stranded and never delivered, though the receiver has them. The guarantee holds, since
         //   stranded rows are never delivered again, but this endpoint's record of them is wrong. Only the receiver knows which it
         //   admitted, so a fix needs it to say which of this endpoint's stranded sequence numbers it holds.
         lastAdmitted = failure.CallerException is DeliveryRejectedAwaitingPredecessorException rejection ? rejection.LastAdmittedSequenceNumber : 0;
         return lastAdmitted > declaredPredecessor;
      }

      ///<summary>The last position in the pair's delivery stream that the receiver has admitted, <paramref name="lastAdmitted"/>, where this endpoint's outbox<br/>
      /// has no tessage, as after someone deleted it. The receiver said so as it rejected the tessage at <paramref name="rejected"/>, which<br/>
      /// can declare it as its predecessor: no tessage lies between them that is still to be delivered.</summary>
      ///<remarks>The order holds, since it is still the receiver's own last admitted position that the delivery declares. No tessage gets a number<br/>
      /// between the two later: the outbox's numbering only counts up.</remarks>
      sealed class AdmissionWithoutTessage(long lastAdmitted, long rejected)
      {
         readonly long _rejected = rejected;
         internal long LastAdmitted { get; } = lastAdmitted;

         ///<summary>The predecessor that the tessage at <paramref name="sequenceNumber"/> can declare: null unless it is the one that was rejected.</summary>
         internal long? GetPredecessorOf(long sequenceNumber) => sequenceNumber == _rejected ? LastAdmitted : null;
      }

      ///<summary>Has the next attempt to deliver the rejected tessage declare <paramref name="admission"/>, and logs that this endpoint has no record<br/>
      /// of what the receiver admitted there.</summary>
      void AcceptAdmissionWithoutTessage(AdmissionWithoutTessage admission)
      {
         _admissionWithoutTessage = admission;
         this.Log().Warning($"Endpoint {_connection.EndpointInformation.Id} says that it has already received the tessage numbered {admission.LastAdmitted} of those that this endpoint sends it, but this endpoint has no record of a tessage with that number, as after someone deleted it from the outbox. "
                          + "Delivery goes on with the tessages after it, once each and in order.");
      }

      ///<summary>Pairs each tessage of <paramref name="batch"/> with the predecessor it declares: the first, <paramref name="firstPredecessorSequenceNumber"/>,<br/>
      /// read from the durable rows, and each other the one before it in the batch.</summary>
      static IReadOnlyList<(TransportTessage.Outgoing Tessage, long PredecessorSequenceNumber)> PairWithPredecessors(IReadOnlyList<TransportTessage.Outgoing> batch, long firstPredecessorSequenceNumber) =>
         [..batch.Select((tessage, index) => (tessage, index == 0 ? firstPredecessorSequenceNumber : batch[index - 1].DeliveryStreamSequenceNumber._assert().NotNull().Value))];

      ///<summary>The receiver the stream registered with the outbox's numbering for, as it started: none for a stream that never started,<br/>
      /// such as one whose connection never learned who its endpoint is.</summary>
      EndpointId? _registeredReceiverId;

      public void Dispose()
      {
         if(_registeredReceiverId != null) _numbering.Unregister(_registeredReceiverId, this);
         _signal.Dispose();
      }
   }
}
