using Compze.Internals.SystemBX.CollectionsBX.GenericBX;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.TessageTypes;
using Compze.Threading;
using Compze.Tessaging.Peers._internal;

namespace Compze.Tessaging.Peers._private;

///<summary>Indexes known peers by endpoint id in memory, and knows which of them have advertised since this endpoint started.<br/>
/// <see cref="DurablePeerRegistry"/> loads the map at startup and updates it after each advertisement commits.</summary>
class KnownPeerMap
{
   readonly IMonitor _monitor = IMonitor.New();
   IReadOnlyDictionary<EndpointId, KnownPeer> _peers = new Dictionary<EndpointId, KnownPeer>();
   readonly HashSet<EndpointId> _advertisedPeerIds = [];

   ///<summary>Adds or replaces <paramref name="peer"/>, whose advertisement has just been recorded.</summary>
   internal void AddOrUpdate(KnownPeer peer) => _monitor.Locked(() =>
   {
      _peers = _peers.SetInCopy(peer.Id, peer);
      _advertisedPeerIds.Add(peer.Id);
   });

   ///<summary>Returns the peer with this id if its advertisement has been recorded since this endpoint started. Returns null for a<br/>
   /// peer known only from before, whose next advertisement may differ, as for an unknown one.</summary>
   internal KnownPeer? FindAdvertisedPeer(EndpointId peerId) => _monitor.Locked(() => _advertisedPeerIds.Contains(peerId) ? _peers[peerId] : null);

   ///<summary>Returns the known peer with this id, or null if the peer has not been discovered.</summary>
   internal KnownPeer? Find(EndpointId peerId) => _monitor.Locked(() => _peers.GetValueOrDefault(peerId));

   ///<summary>Loads the peers known from before this endpoint started.</summary>
   internal void Load(IEnumerable<KnownPeer> peers) => _monitor.Locked(() => _peers = peers.ToDictionary(peer => peer.Id));

   internal IReadOnlyList<KnownPeer> Peers => _monitor.Locked(() => (IReadOnlyList<KnownPeer>)[.._peers.Values]);

   internal IReadOnlyList<EndpointId> GetSubscriberIds(IPublisherTevent<IRemotableTevent> wrappedTevent) =>
      _monitor.Locked(() => (IReadOnlyList<EndpointId>)[.._peers.Values.Where(peer => peer.SubscribesTo(wrappedTevent)).Select(peer => peer.Id)]);

   internal TeventReceivers GetTeventReceivers(IPublisherTevent<IRemotableTevent> wrappedTevent, IReadOnlySet<EndpointId> requiredPeerIds) =>
      _monitor.Locked(() =>
      {
         var subscriberIds = GetSubscriberIds(wrappedTevent);
         return new TeventReceivers(subscriberIds, [..requiredPeerIds.Where(it => !_advertisedPeerIds.Contains(it) && !subscriberIds.Contains(it))]);
      });

   internal IReadOnlyList<EndpointId> GetHandlerIds(Type tessageType) =>
      _monitor.Locked(() => (IReadOnlyList<EndpointId>)[.._peers.Values.Where(peer => peer.Handles(tessageType)).Select(peer => peer.Id)]);
}
