using Compze.Tessaging.TessageBus.Exceptions;
using Compze.Internals.Contracts;
using Compze.Internals.Logging;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging._internal.TessagesInFlight;
using Compze.Tessaging.Peers;
using Compze.Tessaging.TessageTypes;
using Compze.Threading;
using Compze.Tessaging._private.CommitOrder;
using Compze.Tessaging._private.Routing;
using Compze.Tessaging._private.Transport;

namespace Compze.Tessaging.TessageBus._private.BestEffortDelivery;

partial class BestEffortTeventQueues
{
   ///<summary>One peer's in-memory queue of outgoing best-effort tessages. Publication reserves capacity<br/>
   /// (<see cref="TryReserveSlot"/>), transaction preparation enqueues the tevent (<see cref="EnqueueReservedTevent"/>)<br/>
   /// and <see cref="Commit"/> allows delivery in commit order. The queue survives reconnections.</summary>
   internal class PeerQueue : IDisposable
   {
      readonly IMonitor _monitor = IMonitor.New();
      readonly CommitOrderedQueue<TransportTessage.Outgoing> _queue = new();
      int _reservedSlots;
      bool _awaitingFirstContact;
      bool _drainingStreamAttached;
      readonly AutoResetEvent _readyToDequeue = new(false);

      internal PeerQueue(EndpointId peerId, bool awaitingFirstContact, bool disableOfflineQueueing = false)
      {
         PeerId = peerId;
         _awaitingFirstContact = awaitingFirstContact;
         IsOfflineQueueingDisabled = disableOfflineQueueing;
      }

      internal EndpointId PeerId { get; }

      ///<summary>Whether <c>DoNotQueueTeventsFor</c> disables queueing while disconnected. Delivery failure then<br/>
      /// discards the failed tessage and all subsequent queued tevents.</summary>
      internal bool IsOfflineQueueingDisabled { get; }

      ///<summary>Attaches the peer's delivery stream so it can drain this queue. Paired with <see cref="DetachDrainingStream"/>.</summary>
      ///<remarks>Attached by <see cref="Compze.Tessaging._private.Routing.TessagingConnection.BestEffortDeliveryStream.Start"/><br/>
      /// and detached by <see cref="TessagingConnection.BestEffortDeliveryStream.DetachFromPeerQueue"/> — both synchronous with the router<br/>
      /// adding and dropping the peer's connection, neither running on the send loop's own thread. That is what gives<br/>
      /// "this peer's connection is live" a single moment of truth: a router that routes a publish to the peer has a queue that<br/>
      /// accepts it. Attaching from inside the send loop instead left a window — the whole scheduling delay of a freshly spawned<br/>
      /// thread — in which <see cref="Compze.Tessaging._private.Routing.ITessagingRouter.HasLiveConnectionTo"/> returned true<br/>
      /// while this queue silently rejected every tevent published through it.</remarks>
      internal void AttachDrainingStream() => _monitor.Locked(() =>
      {
         State.Assert(!_drainingStreamAttached,
                      $"A peer is reached through one connection at a time, so its queue is drained by one stream at a time. A second stream attaching to the queue of {PeerId} means two live connections to one peer.");
         _drainingStreamAttached = true;
      });

      internal void DetachDrainingStream() => _monitor.Locked(() =>
      {
         State.Assert(_drainingStreamAttached, $"Cannot detach a stream from the queue for {PeerId} without an attached stream.");
         _drainingStreamAttached = false;
      });

      ///<summary>Whether this is a required peer's queue still awaiting its first advertisement: everything published is held<br/>
      /// for it, since which tevents it subscribes to is unknown until first contact resolves the held tevents<br/>
      /// (<see cref="FilterHeldTeventsOnDiscovery"/>).</summary>
      internal bool IsAwaitingFirstContact => _monitor.Locked(() => _awaitingFirstContact);

      ///<summary>Signals the stream when a commit or withdrawal may have made the next tessage available.</summary>
      internal WaitHandle ReadyToDequeueSignal => _readyToDequeue;

      ///<summary>Filters committed tevents held for a required peer by its first advertised subscriptions.<br/>
      /// A pending tevent that commits later can still reach the peer without a matching subscription.<br/>
      /// The receiving endpoint then dispatches it to zero handlers.</summary>
      internal void FilterHeldTeventsOnDiscovery(KnownPeer peer, ITessagesInFlightTracker tessagesInFlightTracker)
      {
         IReadOnlyList<TransportTessage.Outgoing> discarded = [];
         var matchingCount = 0;
         _monitor.Locked(() =>
         {
            if(!_awaitingFirstContact) return;
            _awaitingFirstContact = false;
            discarded = _queue.RemoveCommittedItems(held =>
            {
               if(!peer.SubscribesToTeventsOf(held.Type.Type)) return true;
               matchingCount++;
               return false;
            });
         });

         if(matchingCount > 0 || discarded.Count > 0)
            this.Log().Info($"First contact with required peer {PeerId}: {matchingCount} held tevent(s) match its subscriptions and will deliver in publish order; {discarded.Count} held tevent(s) of types it does not subscribe to are discarded.");
         foreach(var it in discarded) tessagesInFlightTracker.BestEffortDeliveryEnded(it, PeerId);
      }

      ///<summary>Reserves capacity during publication so that overflow fails the transaction<br/>
      /// (<see cref="BestEffortTeventQueueOverflowException"/>). Preparation converts the reservation into a queue<br/>
      /// position. Completion without preparation releases it (<see cref="ReleaseReservation"/>).</summary>
      ///<returns>False for a disconnected peer with offline queueing disabled.</returns>
      internal bool TryReserveSlot() => _monitor.Locked(() =>
      {
         if(IsDetachedWithQueueingDisabled) return false;
         if(_queue.Count + _reservedSlots >= MaximumQueuedTeventsPerPeer)
            throw new BestEffortTeventQueueOverflowException(PeerId);
         _reservedSlots++;
         return true;
      });

      bool IsDetachedWithQueueingDisabled => IsOfflineQueueingDisabled && !_drainingStreamAttached;

      ///<summary>Releases a reservation whose transaction completed without committing — or whose publish failed after taking it.</summary>
      internal void ReleaseReservation() => _monitor.Locked(() =>
      {
         State.Assert(_reservedSlots > 0, () => "Cannot release a slot without a reservation.");
         _reservedSlots--;
      });

      ///<summary>Converts a reservation into a pending position for <paramref name="transportTessage"/> during prepare.<br/>
      /// Returns null and releases the reservation if the peer is disconnected and offline queueing is disabled.</summary>
      internal CommitOrderedQueue<TransportTessage.Outgoing>.Position? EnqueueReservedTevent(TransportTessage.Outgoing transportTessage) => _monitor.Locked(() =>
      {
         State.Assert(_reservedSlots > 0, () => "Cannot enqueue a tevent without a reservation.");
         _reservedSlots--;
         return IsDetachedWithQueueingDisabled ? null : _queue.EnqueuePending([transportTessage]);
      });

      ///<summary>The transaction of <paramref name="position"/> committed: its tessage is delivered in its turn. False if the queue had<br/>
      /// dropped it (<see cref="DequeueAll"/>), which reported it dropped.</summary>
      internal bool Commit(CommitOrderedQueue<TransportTessage.Outgoing>.Position position)
      {
         var committed = _monitor.Locked(() => _queue.Commit(position));
         _readyToDequeue.Set();
         return committed;
      }

      ///<summary>The transaction of <paramref name="position"/> didn't commit: its tessage leaves the queue, and those behind it are<br/>
      /// delivered in their turn. Returns the removed tessages, none if the queue had dropped it (<see cref="DequeueAll"/>).</summary>
      internal IReadOnlyList<TransportTessage.Outgoing> Withdraw(CommitOrderedQueue<TransportTessage.Outgoing>.Position position)
      {
         var withdrawn = _monitor.Locked(() => _queue.Withdraw(position));
         _readyToDequeue.Set();
         return withdrawn;
      }

      ///<summary>Removes and returns all tessages, including pending positions. With offline queueing disabled,<br/>
      /// a delivery failure drops the failed tessage and all subsequent queued tessages together.</summary>
      internal IReadOnlyList<TransportTessage.Outgoing> DequeueAll() => _monitor.Locked(() => _queue.Clear());

      ///<summary>Removes the oldest tessage for the attached draining stream. Returns null when the queue is empty, when the<br/>
      /// transaction of its oldest tessage has yet to commit, or when the stream has detached.</summary>
      ///<remarks>A send loop can pass its cancellation check before <see cref="DetachDrainingStream"/> and reach this method after
      /// a new tevent has been queued. Checking attachment under the same monitor as removal leaves that tevent for the next stream.
      /// The router joins the retiring stream before attaching its successor. Removal precedes the send because retrying a failed
      /// best-effort tessage could deliver it twice.</remarks>
      internal TransportTessage.Outgoing? TryDequeue() =>
         _monitor.Locked(() => _drainingStreamAttached && _queue.TryDequeue(out var pending) ? pending : null);

      public void Dispose() => _readyToDequeue.Dispose();
   }
}
