using Compze.Tessaging.TessageBus.Exceptions;
using Compze.Contracts;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging._internal.TessagesInFlight;
using Compze.Tessaging.Peers;
using Compze.Threading;
using Compze.TypeIdentifiers;

using Compze.Tessaging._private.Transport.Advertisement;

namespace Compze.Tessaging.TessageBus._private.BestEffortDelivery;

///<summary>The best-effort tier's in-memory counterpart of the outbox's storage: one ordered queue of outgoing tessages per<br/>
/// peer (<see cref="PeerQueue"/>), owned here — never by a connection — so the queue survives connection churn. The<br/>
/// <see cref="BestEffortTeventDeliveryLeg"/> enqueues into it on commit whether or not the peer is currently connected, and the<br/>
/// connection's best-effort delivery stream drains the peer's queue while one is live: a known peer that is down accumulates its<br/>
/// tessages in order and receives them on its return (see <c>src/Compze.Tessaging/dev_docs/peers.md</c>). Being memory, it<br/>
/// promises nothing across a crash of this process — that is the exactly-once tier's job.</summary>
///<remarks>Each required peer has a queue from startup. Until discovery it holds every published tevent. On first<br/>
/// connection, <see cref="GetConnectedPeerQueue"/> filters committed tevents by subscription in publication order.</remarks>
partial class BestEffortTeventQueues : IDisposable
{
   ///<summary>The bound on each peer's queue — generous: a lot of tevents, little memory on current hardware. A publish that<br/>
   /// would exceed it fails loud (<see cref="BestEffortTeventQueueOverflowException"/>): backpressure loses nothing, while<br/>
   /// silently shedding queued tevents does (see <c>src/Compze.Tessaging/dev_docs/peers.md</c>).</summary>
   internal const int MaximumQueuedTeventsPerPeer = 10_000;

   readonly ITypeMap _typeMap;
   readonly ITessagesInFlightTracker _tessagesInFlightTracker;
   readonly IMonitor _monitor = IMonitor.New();
   readonly Dictionary<EndpointId, PeerQueue> _queues = new();
   readonly HashSet<EndpointId> _peersWithOfflineQueueingDisabled;

   internal BestEffortTeventQueues(IReadOnlyList<EndpointId> requiredPeers, IReadOnlyList<EndpointId> peersWithOfflineQueueingDisabled, ITypeMap typeMap, ITessagesInFlightTracker tessagesInFlightTracker)
   {
      State.Assert(!requiredPeers.Intersect(peersWithOfflineQueueingDisabled).Any(),
                   $"Peers {string.Join(", ", requiredPeers.Intersect(peersWithOfflineQueueingDisabled))} were passed to both EndpointBuilder.RequirePeers and EndpointBuilder.DoNotQueueTeventsFor. The endpoint must queue tevents for required peers until it discovers them.");
      _typeMap = typeMap;
      _tessagesInFlightTracker = tessagesInFlightTracker;
      _peersWithOfflineQueueingDisabled = [..peersWithOfflineQueueingDisabled];
      foreach(var requiredPeer in requiredPeers.Distinct())
         _queues.Add(requiredPeer, new PeerQueue(requiredPeer, awaitingFirstContact: true));
      foreach(var peerId in _peersWithOfflineQueueingDisabled)
         _queues.Add(peerId, new PeerQueue(peerId, awaitingFirstContact: false, disableOfflineQueueing: true));
   }

   ///<summary>The queue holding what this endpoint owes <paramref name="peer"/> — created on first use and living until the<br/>
   /// endpoint does: the peer's connections come and go around it.</summary>
   internal PeerQueue GetOrCreateQueue(EndpointId peer) => _monitor.Locked(() =>
   {
      if(!_queues.TryGetValue(peer, out var queue))
         _queues.Add(peer, queue = new PeerQueue(peer, awaitingFirstContact: false, disableOfflineQueueing: _peersWithOfflineQueueingDisabled.Contains(peer)));
      return queue;
   });

   ///<summary>The required peers whose first advertisement has not arrived yet — the peers everything published is held for.</summary>
   internal IReadOnlyList<EndpointId> PeersAwaitingFirstContact =>
      _monitor.Locked(() => (IReadOnlyList<EndpointId>)[.._queues.Values.Where(queue => queue.IsAwaitingFirstContact).Select(queue => queue.PeerId)]);

   ///<summary>Returns the queue for the connected peer's delivery stream. On first discovery of a required peer,<br/>
   /// filters committed tevents using the subscriptions in <paramref name="advertisement"/>.</summary>
   internal PeerQueue GetConnectedPeerQueue(EndpointInformation advertisement)
   {
      var queue = GetOrCreateQueue(advertisement.Id);

      if(queue.IsAwaitingFirstContact)
         queue.FilterHeldTeventsOnDiscovery(new KnownPeer(advertisement.Id, advertisement.HandledTessageTypes, _typeMap), _tessagesInFlightTracker);
      return queue;
   }

   public void Dispose() => _monitor.Locked(() =>
   {
      foreach(var queue in _queues.Values)
         queue.Dispose();
      _queues.Clear();
   });
}
