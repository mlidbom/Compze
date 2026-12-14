using Compze.Tessaging.TessageBus.Exceptions;
using Compze.Contracts;
using Compze.Internals.Logging;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging._internal.TessagesInFlight;
using Compze.Tessaging.Peers;
using Compze.Tessaging.TessageTypes;
using Compze.Threading;
using Compze.Tessaging._private.CommitOrder;
using Compze.Tessaging._private.Transport;

namespace Compze.Tessaging.TessageBus._private.BestEffortDelivery;

partial class BestEffortTeventQueues
{
   ///<summary>One peer's ordered, in-memory queue of outgoing best-effort tessages. Publishes reserve a slot inside their<br/>
   /// transaction (<see cref="TryReserveSlot"/>), turn it into a place at the end of the queue as the transaction prepares to<br/>
   /// commit (<see cref="TakeAPlace"/>), and commit the place as it commits (<see cref="Commit"/>); the peer's live connection's<br/>
   /// best-effort delivery stream dequeues one tessage at a time, keeping delivery in the order the publishes committed<br/>
   /// (<see cref="QueueInCommitOrder{TItem}"/>). The queue outlives every<br/>
   /// connection to the peer, which is what lets tessages accumulate while the peer is down and drain when its next connection's<br/>
   /// delivery starts.</summary>
   internal class PeerQueue : IDisposable
   {
      readonly IMonitor _monitor = IMonitor.New();
      readonly QueueInCommitOrder<TransportTessage.OutGoing> _queue = new();
      int _reservedSlots;
      bool _awaitingFirstContact;
      bool _drainingStreamAttached;
      readonly AutoResetEvent _readyToTake = new(false);

      internal PeerQueue(EndpointId peerId, bool awaitingFirstContact, bool queueingDeclined = false)
      {
         PeerId = peerId;
         _awaitingFirstContact = awaitingFirstContact;
         QueueingDeclined = queueingDeclined;
      }

      internal EndpointId PeerId { get; }

      ///<summary>Whether the composition declared this peer not-queued-for (<c>DoNotQueueTeventsFor</c>): tevents are delivered<br/>
      /// to it only while a connection's stream is draining the queue — published while the peer is down they are dropped, and a<br/>
      /// delivery failure drops its queued stream whole instead of pausing.</summary>
      internal bool QueueingDeclined { get; }

      ///<summary>The peer's connection's best-effort delivery stream declares that it is draining this queue — what makes a<br/>
      /// not-queued-for peer's tevents deliverable at all. Balanced by <see cref="DetachDrainingStream"/> when the connection<br/>
      /// stops being the peer's delivery path.</summary>
      ///<remarks>Attached by <see cref="Compze.Tessaging._private.Routing.TessagingConnection.BestEffortDeliveryStream.Start"/><br/>
      /// and detached by <see cref="Compze.Tessaging._private.Routing.TessagingConnection.BestEffortDeliveryStream.DetachFromThePeersQueue"/> — both synchronous with the router<br/>
      /// adding and dropping the peer's connection, neither running on the send loop's own thread. That is what gives<br/>
      /// "this peer's connection is live" a single moment of truth: a router that routes a publish to the peer has a queue that<br/>
      /// accepts it. Attaching from inside the send loop instead left a window — the whole scheduling delay of a freshly spawned<br/>
      /// thread — in which <see cref="Compze.Tessaging._private.Routing.ITessagingRouter.HasLiveConnectionTo"/> answered true<br/>
      /// while this queue silently declined every tevent published through it.</remarks>
      internal void AttachDrainingStream() => _monitor.Locked(() =>
      {
         State.Assert(!_drainingStreamAttached,
                      $"A peer is reached through one connection at a time, so its queue is drained by one stream at a time. A second stream attaching to the queue of {PeerId} means two live connections to one peer.");
         _drainingStreamAttached = true;
      });

      internal void DetachDrainingStream() => _monitor.Locked(() =>
      {
         State.Assert(_drainingStreamAttached, $"Every detach pairs with the attach its stream took when it started draining the queue of {PeerId}.");
         _drainingStreamAttached = false;
      });

      ///<summary>Whether this is a required peer's queue still awaiting its first advertisement: everything published is held<br/>
      /// for it, since which tevents it subscribes to is unknown until first contact resolves the held tevents<br/>
      /// (<see cref="FlushHeldTeventsOnFirstContact"/>).</summary>
      internal bool IsAwaitingFirstContact => _monitor.Locked(() => _awaitingFirstContact);

      ///<summary>Signaled as a tessage may have become ready to take, its place committed or one before it withdrawn — what the<br/>
      /// draining stream waits on when it has nothing to take.</summary>
      internal WaitHandle ReadyToTakeSignal => _readyToTake;

      ///<summary>First contact with this required peer: its advertisement is finally known, so the tevents held for it resolve —<br/>
      /// the subset its subscriptions match stays queued in publish order for the starting stream to deliver, and the rest,<br/>
      /// held only because the subscriptions were unknown, is discarded. (A tevent whose transaction had yet to commit when first<br/>
      /// contact came may travel unfiltered; the receiving endpoint dispatches it to its zero matching handlers — wasted wire<br/>
      /// traffic in a tiny window, never wrong behavior.)</summary>
      internal void FlushHeldTeventsOnFirstContact(RememberedPeer peer, ITessagesInFlightTracker tessagesInFlightTracker)
      {
         IReadOnlyList<TransportTessage.OutGoing> discarded = [];
         var delivered = 0;
         _monitor.Locked(() =>
         {
            if(!_awaitingFirstContact) return;
            _awaitingFirstContact = false;
            discarded = _queue.RemoveTheCommittedItemsThat(held =>
            {
               if(!peer.SubscribesTo((IPublisherTevent<IRemotableTevent>)held.Tessage)) return true;
               delivered++;
               return false;
            });
         });

         if(delivered > 0 || discarded.Count > 0)
            this.Log().Info($"First contact with required peer {PeerId}: {delivered} held tevent(s) match its subscriptions and will deliver in publish order; {discarded.Count} held tevent(s) of types it does not subscribe to are discarded.");
         foreach(var it in discarded) tessagesInFlightTracker.DroppedBeforeDelivery(it, PeerId);
      }

      ///<summary>Reserves the slot the tevent will occupy if its transaction commits — taken at publish, inside the caller's<br/>
      /// transaction, so a full queue fails the publish loud (<see cref="BestEffortTeventQueueOverflowException"/>): backpressure,<br/>
      /// never post-commit shedding. <see cref="TakeAPlace"/> converts the reservation as the transaction prepares to commit; a<br/>
      /// transaction that completes without having prepared releases it (<see cref="ReleaseReservation"/>).</summary>
      ///<returns>False for a detached peer declared not-queued-for. A successful reservation must be enqueued or released.</returns>
      internal bool TryReserveSlot() => _monitor.Locked(() =>
      {
         if(DeclinesTeventsWhileDetached) return false;
         if(_queue.Count + _reservedSlots >= MaximumQueuedTeventsPerPeer)
            throw new BestEffortTeventQueueOverflowException(PeerId);
         _reservedSlots++;
         return true;
      });

      bool DeclinesTeventsWhileDetached => QueueingDeclined && !_drainingStreamAttached;

      ///<summary>Releases a reservation whose transaction completed without committing — or whose publish failed after taking it.</summary>
      internal void ReleaseReservation() => _monitor.Locked(() =>
      {
         State.Assert(_reservedSlots > 0, () => "Every release pairs with a reservation its publish took; releasing with none reserved is a bookkeeping bug.");
         _reservedSlots--;
      });

      ///<summary>Converts the reservation the publish of <paramref name="transportTessage"/> took into its place at the end of the<br/>
      /// queue, as its transaction prepares to commit: it is delivered once the transaction has committed (<see cref="Commit"/>), and<br/>
      /// nothing behind it before. Null if the queue declines it, releasing the reservation: a not-queued-for peer's queue declines<br/>
      /// whenever no stream is draining it — such a peer's tevents exist only while it is there to receive them.</summary>
      internal QueueInCommitOrder<TransportTessage.OutGoing>.Place? TakeAPlace(TransportTessage.OutGoing transportTessage) => _monitor.Locked(() =>
      {
         State.Assert(_reservedSlots > 0, () => "Every place converts a reservation its publish took; taking one with none reserved is a bookkeeping bug.");
         _reservedSlots--;
         return DeclinesTeventsWhileDetached ? null : _queue.TakeAPlace([transportTessage]);
      });

      ///<summary>The transaction of <paramref name="place"/> committed: its tessage is delivered in its turn. False if the queue had<br/>
      /// dropped it (<see cref="DequeueAll"/>), which reported it dropped.</summary>
      internal bool Commit(QueueInCommitOrder<TransportTessage.OutGoing>.Place place)
      {
         var committed = _monitor.Locked(() => _queue.Commit(place));
         _readyToTake.Set();
         return committed;
      }

      ///<summary>The transaction of <paramref name="place"/> didn't commit: its tessage leaves the queue, and those behind it are<br/>
      /// delivered in their turn. Answers the tessages that left, none if the queue had dropped it (<see cref="DequeueAll"/>).</summary>
      internal IReadOnlyList<TransportTessage.OutGoing> Withdraw(QueueInCommitOrder<TransportTessage.OutGoing>.Place place)
      {
         var withdrawn = _monitor.Locked(() => _queue.Withdraw(place));
         _readyToTake.Set();
         return withdrawn;
      }

      ///<summary>Empties the queue, returning what was queued, places whose transactions have yet to commit included — the<br/>
      /// drop-stream-whole failure policy of a not-queued-for peer: its failed tessage and everything queued behind it are dropped<br/>
      /// together, so the subscriber's gap is one clean boundary.</summary>
      internal IReadOnlyList<TransportTessage.OutGoing> DequeueAll() => _monitor.Locked(() => _queue.Clear());

      ///<summary>Removes the oldest tessage for the attached draining stream. Returns null when the queue is empty, when the<br/>
      /// transaction of its oldest tessage has yet to commit, or when the stream has detached.</summary>
      ///<remarks>A send loop can pass its cancellation check before <see cref="DetachDrainingStream"/> and reach this method after
      /// a new tevent has been queued. Checking attachment under the same monitor as removal leaves that tevent for the next stream.
      /// The router joins the retiring stream before attaching its successor. Removal precedes the send because retrying a failed
      /// best-effort tessage could deliver it twice.</remarks>
      internal TransportTessage.OutGoing? TryDequeue() =>
         _monitor.Locked(() => _drainingStreamAttached && _queue.TryTake(out var pending) ? pending : null);

      public void Dispose() => _readyToTake.Dispose();
   }
}
