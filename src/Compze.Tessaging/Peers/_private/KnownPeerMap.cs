using Compze.Internals.SystemBX.CollectionsBX.GenericBX;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.TessageTypes;
using Compze.Threading;
using Compze.Tessaging.Peers._internal;

namespace Compze.Tessaging.Peers._private;

///<summary>Indexes known peers by endpoint id in memory. <see cref="DurablePeerRegistry"/> loads the map<br/>
/// at startup and updates it after each advertisement commits.</summary>
class KnownPeerMap
{
   readonly IMonitor _monitor = IMonitor.New();
   IReadOnlyDictionary<EndpointId, KnownPeer> _peers = new Dictionary<EndpointId, KnownPeer>();

   internal void AddOrUpdate(KnownPeer peer) => _monitor.Locked(() => _peers = _peers.SetInCopy(peer.Id, peer));

   ///<summary>Returns the known peer with this id, or null if the peer has not been discovered.</summary>
   internal KnownPeer? Find(EndpointId peerId) => _monitor.Locked(() => _peers.GetValueOrDefault(peerId));

   internal void ReplaceAll(IEnumerable<KnownPeer> peers) => _monitor.Locked(() => _peers = peers.ToDictionary(peer => peer.Id));

   internal IReadOnlyList<KnownPeer> Peers => _monitor.Locked(() => (IReadOnlyList<KnownPeer>)[.._peers.Values]);

   internal IReadOnlyList<EndpointId> GetSubscriberIds(IPublisherTevent<IRemotableTevent> wrappedTevent) =>
      _monitor.Locked(() => (IReadOnlyList<EndpointId>)[.._peers.Values.Where(peer => peer.SubscribesTo(wrappedTevent)).Select(peer => peer.Id)]);

   internal IReadOnlyList<EndpointId> GetHandlerIds(Type tessageType) =>
      _monitor.Locked(() => (IReadOnlyList<EndpointId>)[.._peers.Values.Where(peer => peer.Handles(tessageType)).Select(peer => peer.Id)]);
}
