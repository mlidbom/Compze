using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Tessaging.Peers._internal;

namespace Compze.Tessaging.Peers._private;

static class KnownPeersRegistrar
{
   ///<summary>Registers the endpoint's one <see cref="IKnownPeers"/> — the public read-only view of the peer memory every<br/>
   /// transport-speaking endpoint keeps.</summary>
   public static IComponentRegistrar KnownPeers(this IComponentRegistrar registrar)
      => registrar.Register(Singleton.For<IKnownPeers>()
                                     .CreatedBy((IPeerRegistry peerRegistry) => new KnownPeers(peerRegistry)));
}

///<summary>The <see cref="IKnownPeers"/>: the <see cref="IPeerRegistry"/>'s remembered peers, exposed read-only.</summary>
class KnownPeers : IKnownPeers
{
   readonly IPeerRegistry _peerRegistry;

   internal KnownPeers(IPeerRegistry peerRegistry) => _peerRegistry = peerRegistry;

   public IReadOnlyList<KnownPeer> Peers => _peerRegistry.Peers;
}
