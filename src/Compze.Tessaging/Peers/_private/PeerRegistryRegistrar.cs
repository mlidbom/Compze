using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Tessaging._internal.SqlLayer;
using Compze.TypeIdentifiers;
using Compze.Tessaging.Peers._internal;

namespace Compze.Tessaging.Peers._private;

static class PeerRegistryRegistrar
{
   ///<summary>Registers <see cref="DurablePeerRegistry"/> when the endpoint has Tessaging persistence,<br/>
   /// otherwise <see cref="ProcessLifetimePeerRegistry"/>.</summary>
   public static IComponentRegistrar PeerRegistry(this IComponentRegistrar registrar)
      => registrar.IsRegistered<ITessagingSqlLayer.IPeerRegistrySqlLayer>()
            ? registrar.Register(Singleton.For<IPeerRegistry>()
                                          .CreatedBy((ITessagingSqlLayer.IPeerRegistrySqlLayer sqlLayer, ITypeMap typeMap, IComponentSet<IPeerLifecycleObserver> lifecycleObservers) => new DurablePeerRegistry(sqlLayer, typeMap, [..lifecycleObservers])))
            : registrar.Register(Singleton.For<IPeerRegistry>()
                                          .CreatedBy((ITypeMap typeMap, IComponentSet<IPeerLifecycleObserver> lifecycleObservers) => new ProcessLifetimePeerRegistry(typeMap, [..lifecycleObservers])));
}
