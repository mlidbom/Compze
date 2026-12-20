using Compze.Internals.SystemBX.CollectionsBX.GenericBX;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.TessageTypes;
using Compze.Threading;
using Compze.Tessaging.Peers._internal;

namespace Compze.Tessaging.Peers._private;

///<summary>The in-memory peer memory behind every <see cref="IPeerRegistry"/> flavor: a monitor-guarded map of<br/>
/// <see cref="KnownPeer"/>s that reads never leave. <see cref="DurablePeerRegistry"/> loads it from its storage at start<br/>
/// and updates it alongside every persisted advertisement; <see cref="ProcessLifetimePeerRegistry"/> has nothing else.</summary>
class RememberedPeers
{
   readonly IMonitor _monitor = IMonitor.New();
   IReadOnlyDictionary<EndpointId, KnownPeer> _peers = new Dictionary<EndpointId, KnownPeer>();

   internal void Remember(KnownPeer peer) => _monitor.Locked(() => _peers = _peers.SetInCopy(peer.Id, peer));

   ///<summary>The remembered peer with this identity — null when no peer with it has been remembered.</summary>
   internal KnownPeer? Find(EndpointId peerId) => _monitor.Locked(() => _peers.GetValueOrDefault(peerId));

   internal void ReplaceAllWith(IEnumerable<KnownPeer> peers) => _monitor.Locked(() => _peers = peers.ToDictionary(peer => peer.Id));

   internal IReadOnlyList<KnownPeer> Peers => _monitor.Locked(() => (IReadOnlyList<KnownPeer>)[.._peers.Values]);

   internal IReadOnlyList<EndpointId> SubscriberIdsFor(IPublisherTevent<IRemotableTevent> wrappedTevent) =>
      _monitor.Locked(() => (IReadOnlyList<EndpointId>)[.._peers.Values.Where(peer => peer.SubscribesTo(wrappedTevent)).Select(peer => peer.Id)]);

   internal IReadOnlyList<EndpointId> HandlerIdsFor(Type tessageType) =>
      _monitor.Locked(() => (IReadOnlyList<EndpointId>)[.._peers.Values.Where(peer => peer.Handles(tessageType)).Select(peer => peer.Id)]);
}
