using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Tessaging.Typermedia;

namespace Compze.Tessaging.Administration._private;

static class TessagingAdministrationRegistrar
{
   ///<summary>Registers the endpoint's administration: <see cref="ITessagingAdministration"/> and what it navigates on. The<br/>
   /// endpoint's tier registers the <see cref="IInboxAdministration"/> it has.</summary>
   public static IComponentRegistrar TessagingAdministration(this IComponentRegistrar registrar)
   {
      EndpointUnderAdministration.RegisterWith(registrar);
      ThisEndpointAdministrationNavigator.RegisterWith(registrar);
      return registrar.Register(Singleton.For<ITessagingAdministration>()
                                         .CreatedBy((ThisEndpointAdministrationNavigator thisEndpoint) => new TessagingAdministration(thisEndpoint)));
   }
}

class TessagingAdministration(ThisEndpointAdministrationNavigator thisEndpoint) : ITessagingAdministration
{
   public IRemoteTypermediaNavigator ThisEndpoint { get; } = thisEndpoint;
}
