using Compze.Contracts;
using Compze.Tessaging.Endpoints;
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
   /// so the send order is the pair's stream order by construction — whatever order the outbox's numbering and the recovery<br/>
   /// backlog load happened to enqueue in, and with the one legitimate double-enqueue (a round of the numbering racing the backlog<br/>
   /// load) collapsing to a single entry. The loop delivers the run of consecutive tessages at the head of the line in one exchange, and looks past it<br/>
   /// only once it is delivered and acknowledged, retrying a failed delivery with backoff; the storage bookkeeping (delivered / failed) and the recovery at start — reloading the<br/>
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
         readonly Outbox.Numbering _numbering;

         ///<param name="tessageStorage">The outbox's storage, which backs every stream.</param>
         ///<param name="numbering">The outbox's numbering of its committed rows, which each stream asks to number.</param>
         internal Factory(Outbox.ITessageStorage tessageStorage, Outbox.Numbering numbering)
         {
            _tessageStorage = tessageStorage;
            _numbering = numbering;
         }

         internal ExactlyOnceDeliveryStream CreateFor(TessagingConnection connection) => new(connection, _tessageStorage, _numbering);
      }

      ///<summary>The most tessages one exchange delivers.</summary>
      const int MostTessagesInABatch = 100;

      ///<summary>The most characters of their bodies the tessages of one exchange have, unless its first tessage alone has more.</summary>
      const long MostBodyCharactersInABatch = 1_000_000;

      readonly TessagingConnection _connection;
      readonly Outbox.ITessageStorage _tessageStorage;
      readonly Outbox.Numbering _numbering;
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

      internal ExactlyOnceDeliveryStream(TessagingConnection connection, Outbox.ITessageStorage tessageStorage, Outbox.Numbering numbering)
      {
         _connection = connection;
         _tessageStorage = tessageStorage;
         _numbering = numbering;
         _failuresToDeliver = IFailuresReportedOncePerRunForEach.New<TessageId>(
            reportAFailure: (tessageId, failure) => this.Log().Warning(failure, $"Delivery failed for tessage {tessageId} to endpoint {_connection.EndpointInformation.Id}. It is tried again, backing off, and the log reports again only a failure that differs, and the delivery that succeeds."),
            reportTheRecovery: tessageId => this.Log().Info($"Delivered tessage {tessageId} to endpoint {_connection.EndpointInformation.Id}, after failed deliveries."));
      }

      ///<summary>Takes <paramref name="transportTessages"/> into the queue together, each unless the queue holds it already: the send<br/>
      /// loop finds them all, never the first few alone in a batch of their own. The tessages-in-flight tracker is told under the<br/>
      /// queue's lock, both here and as a delivered tessage leaves the queue, so that it counts the tessage in flight to the receiver<br/>
      /// exactly while the queue holds it.</summary>
      internal void Enqueue(IReadOnlyList<TransportTessage.OutGoing> transportTessages)
      {
         _queue.Locked(queue =>
         {
            foreach(var transportTessage in transportTessages) TakeIntoTheQueue(queue, transportTessage);
         });
         _signal.Set();
      }

      void TakeIntoTheQueue(SortedDictionary<long, TransportTessage.OutGoing> queue, TransportTessage.OutGoing transportTessage)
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
         _connection._tessagesInFlightTracker.BeganLoadingExactlyOnceBacklog();
         //Registered before the backlog loads, so that what the outbox's numbering numbers from now on reaches the queue, and what it
         //numbered before is in the backlog.
         _registeredFor = _connection.EndpointInformation.Id;
         _numbering.Register(_registeredFor, this);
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
      //including a round of the outbox's numbering racing this load, irrelevant. A row the numbering has yet to number is not in
      //the backlog: the round the registration has run hands it over. The stored body goes out as it is, never deserialized here: this
      //process may no longer read a body that its receiver reads.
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
         _connection._cancellationSource.Token.ThrowIfCancellationRequested();
         Enqueue([..undelivered.Where(it => it.DeliveryStreamSequenceNumber != null)
                               .Select(it => new TransportTessage.OutGoing(it.TypeId, it.SerializedTessage, it.TessageId, it.DeliveryStreamSequenceNumber))]);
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
               var batch = _queue.Locked(TheBatchAtTheHeadOf);

               if(batch.Count == 0)
               {
                  _step.Began("waiting to be woken for a tessage to deliver");
                  var wipWaiting = Compze.Tessaging._private.Diagnostics.WipStepTimings.Start();
                  WaitHandle.WaitAny([_signal, _connection._cancellationSource.Token.WaitHandle]);
                  Compze.Tessaging._private.Diagnostics.WipStepTimings.Stop("stream waits for a tessage", wipWaiting);
                  continue;
               }

               var attempt = TrySend(batch);
               if(attempt == DeliveryAttempt.Delivered)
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
               } else if(attempt == DeliveryAttempt.FailedToBeTriedAgainAtOnce)
               {
                  _consecutiveFailures = 0;
               } else
               {
                  _consecutiveFailures++;
                  var backoff = TimeSpan.FromSeconds(0.5 * Math.Pow(2, Math.Min(_consecutiveFailures - 1, 7)));
                  _step.Began("backing off before delivering it again, after a failed delivery", batch[0].TessageId);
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

      ///<summary>The tessages the stream delivers next, in one exchange: the lowest-sequenced waiting tessage, the head of the line in<br/>
      /// the pair's delivery stream, and each waiting tessage whose sequence number follows the previous one's, up to<br/>
      /// <see cref="MostTessagesInABatch"/> and <see cref="MostBodyCharactersInABatch"/>. A tessage not yet queued, or stranded,<br/>
      /// ends the batch: there is no row between two consecutive sequence numbers, so each tessage after the head declares the one<br/>
      /// before it as its predecessor.</summary>
      static IReadOnlyList<TransportTessage.OutGoing> TheBatchAtTheHeadOf(SortedDictionary<long, TransportTessage.OutGoing> queue)
      {
         var batch = new List<TransportTessage.OutGoing>();
         var bodyCharacters = 0L;
         foreach(var (sequenceNumber, tessage) in queue)
         {
            if(batch.Count > 0 && (sequenceNumber != batch[^1].DeliveryStreamSequenceNumber + 1
                                || batch.Count == MostTessagesInABatch
                                || bodyCharacters + tessage.Body.Length > MostBodyCharactersInABatch)) break;
            batch.Add(tessage);
            bodyCharacters += tessage.Body.Length;
         }
         return batch;
      }

      ///<summary>Delivers <paramref name="batch"/> in one exchange, and reports whether it was delivered. A delivery the peer's absence<br/>
      /// or the peer's own failure defeated is recorded on its first tessage, and tried again; a failure of this endpoint's own,<br/>
      /// such as of its storage, propagates out of the send loop, and is fatal.</summary>
      DeliveryAttempt TrySend(IReadOnlyList<TransportTessage.OutGoing> batch)
      {
         var pending = batch[0];
#pragma warning disable VSTHRD002 // On the delivery stream's own named thread (RunOnNamedThreadAsync): the waits hold no thread-pool thread.
         //Freshly computed per attempt: sender-side stranding can punch a hole below the pending tessage
         //between attempts, and a refused attempt heals exactly by redeclaring the predecessor the durable rows now name.
         _step.Began("reading the delivery stream sequence number of its predecessor", pending.TessageId);
         var wipStep = Compze.Tessaging._private.Diagnostics.WipStepTimings.Start();
         var predecessorSequenceNumber = _tessageStorage.GetDeliveryStreamPredecessorSequenceNumberAsync(_connection.EndpointInformation.Id, pending.DeliveryStreamSequenceNumber._assert().NotNull().Value, _connection._cancellationSource.Token).GetAwaiter().GetResult();
         _step.Began(batch.Count == 1 ? "posting it to the receiver" : $"posting it to the receiver, with the {batch.Count - 1} tessages after it", pending.TessageId);
         try
         {
            Compze.Tessaging._private.Diagnostics.WipStepTimings.Stop("stream reads the predecessor", wipStep); wipStep = Compze.Tessaging._private.Diagnostics.WipStepTimings.Start();
            _connection._transportMessagePoster.PostAsync(WithTheirPredecessors(batch, predecessorSequenceNumber), _connection.RemoteAddress, _connection._cancellationSource.Token).GetAwaiter().GetResult();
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

         this.Log().Debug($"Delivered {batch.Count} tessage(s), the first {pending.TessageId}, to endpoint {_connection.EndpointInformation.Id}");
         _failuresToDeliver.ARoundSucceeded(pending.TessageId);
         //The peer confirmed durable admission. Settle these exact receiver rows before retiring the stream.
         _step.Began(batch.Count == 1 ? "marking it as received" : $"marking it as received, with the {batch.Count - 1} tessages after it", pending.TessageId);
         Compze.Tessaging._private.Diagnostics.WipStepTimings.Stop("stream posts a batch", wipStep, batch.Count); wipStep = Compze.Tessaging._private.Diagnostics.WipStepTimings.Start();
         _tessageStorage.MarkAsReceivedAsync([..batch.Select(it => it.TessageId)], _connection.EndpointInformation.Id).GetAwaiter().GetResult();
         Compze.Tessaging._private.Diagnostics.WipStepTimings.Stop("stream marks received", wipStep, batch.Count);
#pragma warning restore VSTHRD002
         return DeliveryAttempt.Delivered;
      }

      ///<summary>Whether the receiver refused the delivery that <paramref name="failure"/> failed since it admitted a tessage this<br/>
      /// endpoint had not recorded as received, and then stranded: the last it admitted, <paramref name="lastAdmitted"/>, lies above<br/>
      /// the predecessor the delivery declared, <paramref name="declaredPredecessor"/>.</summary>
      ///<remarks>Every row between the declared predecessor and the tessage delivered is stranded and unreceived: that is what the<br/>
      /// declared predecessor skips. Those of them the receiver admitted were delivered in a batch whose answer was lost, as when this<br/>
      /// endpoint crashed or the connection broke, before the receiver's advertisement dropped their types and the rows were stranded.<br/>
      /// Once the last the receiver admitted is recorded as received, the next attempt declares it, and the receiver admits by the rule<br/>
      /// it always does. The other stranded rows stay as they are: this endpoint can't tell those of them that the receiver admitted<br/>
      /// from those that were never delivered.</remarks>
      static bool TheReceiverAdmittedAStrandedTessage(PeerExchangeFailedException failure, long declaredPredecessor, out long lastAdmitted)
      {
         //bug: of a batch the receiver admitted, whose answer was lost, and whose rows were then stranded, only the last is recorded as
         //   received: the others stay recorded as stranded and never delivered, though the receiver has them. The guarantee holds, since
         //   stranded rows are never delivered again, but this endpoint's record of them is wrong. Only the receiver knows which it
         //   admitted, so a fix needs it to say which of this endpoint's stranded sequence numbers it holds.
         lastAdmitted = failure.CallerException is DeliveryRefusedAwaitingItsPredecessorException refusal ? refusal.LastAdmittedSequenceNumber : 0;
         return lastAdmitted > declaredPredecessor;
      }

      ///<summary>Pairs each tessage of <paramref name="batch"/> with the predecessor it declares: the first, <paramref name="predecessorOfTheFirst"/>,<br/>
      /// read from the durable rows, and each other the one before it in the batch.</summary>
      static IReadOnlyList<(TransportTessage.OutGoing Tessage, long PredecessorSequenceNumber)> WithTheirPredecessors(IReadOnlyList<TransportTessage.OutGoing> batch, long predecessorOfTheFirst) =>
         [..batch.Select((tessage, index) => (tessage, index == 0 ? predecessorOfTheFirst : batch[index - 1].DeliveryStreamSequenceNumber._assert().NotNull().Value))];

      ///<summary>The receiver the stream registered with the outbox's numbering for, as it started: none for a stream that never started,<br/>
      /// such as one whose connection never learned who its endpoint is.</summary>
      EndpointId? _registeredFor;

      public void Dispose()
      {
         if(_registeredFor != null) _numbering.Unregister(_registeredFor, this);
         Compze.Tessaging._private.Diagnostics.WipStepTimings.Write();
         _signal.Dispose();
      }
   }
}
