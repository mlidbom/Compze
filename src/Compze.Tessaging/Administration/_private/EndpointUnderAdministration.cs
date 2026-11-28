using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Tessaging.Endpoints;

namespace Compze.Tessaging.Administration._private;

///<summary>The endpoint as the administration API's tueries and tommands see it, in the endpoint's own process: what they answer<br/>
/// from and act on.</summary>
class EndpointUnderAdministration(EndpointId id, IInboxAdministration inbox)
{
   internal static void RegisterWith(IComponentRegistrar registrar) =>
      registrar.Register(Singleton.For<EndpointUnderAdministration>()
                                  .CreatedBy((EndpointId id, IInboxAdministration inbox) => new EndpointUnderAdministration(id, inbox)));

   internal EndpointId Id { get; } = id;
   internal IInboxAdministration Inbox { get; } = inbox;
}
