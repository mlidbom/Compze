using Compze.Threading.Tasks;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.TessageTypes;
using Compze.TypeIdentifiers;
using JetBrains.Annotations;
using Compze.Tessaging.Peers._internal;

using Compze.Tessaging._private.Transport.Advertisement;

namespace Compze.Tessaging.Peers._private;

///<summary>Tracks peers discovered during the lifetime of the process in <see cref="KnownPeerMap"/>.<br/>
/// An endpoint without a database discovers its peers again after a restart.</summary>
[UsedImplicitly] class ProcessLifetimePeerRegistry : IPeerRegistry
{
   readonly ITypeMap _typeMap;
   readonly IReadOnlyList<IPeerLifecycleObserver> _lifecycleObservers;
   readonly KnownPeerMap _knownPeers = new();

   internal ProcessLifetimePeerRegistry(ITypeMap typeMap, IReadOnlyList<IPeerLifecycleObserver> lifecycleObservers)
   {
      _typeMap = typeMap;
      _lifecycleObservers = lifecycleObservers;
   }

   public Task StartAsync(CancellationToken cancellationToken) => Task.CompletedTask;

   public async Task RecordAdvertisementAsync(EndpointInformation advertisement, CancellationToken cancellationToken)
   {
      var peer = new KnownPeer(advertisement.Id, advertisement.HandledTessageTypes, _typeMap);
      var previous = _knownPeers.Find(peer.Id);
      await _lifecycleObservers.NotifyAdvertisementRecordedAsync(previous, peer, cancellationToken).caf();
      _knownPeers.AddOrUpdate(peer);
      await _lifecycleObservers.NotifyAdvertisementInEffectAsync(peer, cancellationToken).caf();
   }

   public IReadOnlyList<KnownPeer> Peers => _knownPeers.Peers;

   public IReadOnlyList<EndpointId> GetSubscriberIds(IPublisherTevent<IRemotableTevent> wrappedTevent) => _knownPeers.GetSubscriberIds(wrappedTevent);

   public TeventReceivers GetTeventReceivers(IPublisherTevent<IRemotableTevent> wrappedTevent, IReadOnlySet<EndpointId> requiredPeerIds) => _knownPeers.GetTeventReceivers(wrappedTevent, requiredPeerIds);

   public IReadOnlyList<EndpointId> GetHandlerIds(Type tessageType) => _knownPeers.GetHandlerIds(tessageType);
}
