using Compze.Threading.Tasks;
using Compze.Internals.TransactionsBX;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging._internal.SqlLayer;
using Compze.Tessaging.TessageTypes;
using Compze.TypeIdentifiers;
using JetBrains.Annotations;
using Compze.Tessaging.Peers._internal;

using Compze.Tessaging._private.Transport.Advertisement;

namespace Compze.Tessaging.Peers._private;

///<summary>Stores the latest advertisement of each known peer in the domain database.<br/>
/// <see cref="KnownPeerMap"/> serves reads from memory.</summary>
[UsedImplicitly] class DurablePeerRegistry : IPeerRegistry
{
   readonly ITessagingSqlLayer.IPeerRegistrySqlLayer _sqlLayer;
   readonly ITypeMap _typeMap;
   readonly IReadOnlyList<IPeerLifecycleObserver> _lifecycleObservers;
   readonly KnownPeerMap _knownPeers;

   internal DurablePeerRegistry(ITessagingSqlLayer.IPeerRegistrySqlLayer sqlLayer, ITypeMap typeMap, KnownPeerMap knownPeers, IReadOnlyList<IPeerLifecycleObserver> lifecycleObservers)
   {
      _knownPeers = knownPeers;
      _sqlLayer = sqlLayer;
      _typeMap = typeMap;
      _lifecycleObservers = lifecycleObservers;
   }

   public async Task StartAsync(CancellationToken cancellationToken)
   {
      await _sqlLayer.InitAsync().caf();
      _knownPeers.Load((await _sqlLayer.GetPeersAsync(cancellationToken).caf()).Select(peer => new KnownPeer(peer.Id, peer.HandledTessageTypes, _typeMap)));
   }

   public async Task RecordAdvertisementAsync(EndpointInformation advertisement, CancellationToken cancellationToken)
   {
      var peer = new KnownPeer(advertisement.Id, advertisement.HandledTessageTypes, _typeMap);
      var previous = _knownPeers.Find(peer.Id);
      //Store the advertisement independently of the caller's transaction. Observers first reconcile pending
      //deliveries with changed subscriptions in their own transactions. Only expose the peer for binding
      //after its advertisement commits. If the process crashes between steps, the next fetch repeats
      //the reconciliation and records the advertisement again. What the outbox holds for the peer is resolved last: publications
      //and the outbox's numbering go by the advertisement by then, and the connection to the peer is installed only afterwards.
      await TransactionScopeBX.SuppressAmbientAsync(async () =>
      {
         var advertisementCancellationToken = await _lifecycleObservers.NotifyAdvertisementRecordedAsync(previous, peer, cancellationToken).caf();
         await TransactionScopeBX.ExecuteAsync(async () =>
         {
            await _sqlLayer.SaveAdvertisementAsync(advertisement.Id, advertisement.HandledTessageTypes, advertisementCancellationToken).caf();
            advertisementCancellationToken.ThrowIfCancellationRequested();
         }).caf();
      }).caf();
      _knownPeers.AddOrUpdate(peer);
      await TransactionScopeBX.SuppressAmbientAsync(async () => await _lifecycleObservers.NotifyAdvertisementInEffectAsync(peer, cancellationToken).caf()).caf();
   }

   public IReadOnlyList<KnownPeer> Peers => _knownPeers.Peers;

   public IReadOnlyList<EndpointId> GetSubscriberIds(IPublisherTevent<IRemotableTevent> wrappedTevent) => _knownPeers.GetSubscriberIds(wrappedTevent);

   public TeventReceivers GetTeventReceivers(IPublisherTevent<IRemotableTevent> wrappedTevent, IReadOnlySet<EndpointId> requiredPeerIds) => _knownPeers.GetTeventReceivers(wrappedTevent, requiredPeerIds);

   public IReadOnlyList<EndpointId> GetHandlerIds(Type tessageType) => _knownPeers.GetHandlerIds(tessageType);
}
