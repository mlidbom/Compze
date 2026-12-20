using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Tessaging.Peers._internal;

namespace Compze.Tessaging.Peers._private;

static class KnownPeersRegistrar
{
   ///<summary>Registers the endpoint's read-only view of its known peers.</summary>
   public static IComponentRegistrar KnownPeers(this IComponentRegistrar registrar)
      => registrar.Register(Singleton.For<IKnownPeers>()
                                     .CreatedBy((IPeerRegistry peerRegistry) => new KnownPeers(peerRegistry)));
}

///<summary>Exposes <see cref="IPeerRegistry.Peers"/> through <see cref="IKnownPeers"/>.</summary>
class KnownPeers : IKnownPeers
{
   readonly IPeerRegistry _peerRegistry;

   internal KnownPeers(IPeerRegistry peerRegistry) => _peerRegistry = peerRegistry;

   public IReadOnlyList<KnownPeer> Peers => _peerRegistry.Peers;
}
