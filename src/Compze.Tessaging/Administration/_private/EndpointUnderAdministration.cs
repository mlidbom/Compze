using Compze.TypeIdentifiers;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.TessageBus._internal;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging._internal.SqlLayer;

namespace Compze.Tessaging.Administration._private;

///<summary>The endpoint as the administration API's tueries and tommands see it, in the endpoint's own process: what they answer<br/>
/// from and act on.</summary>
class EndpointUnderAdministration(EndpointId id, IInboxAdministration inbox, ITessagingSerializer serializer, ITypeMap typeMap)
{
   internal static void RegisterWith(IComponentRegistrar registrar) =>
      registrar.Register(Singleton.For<EndpointUnderAdministration>()
                                  .CreatedBy((EndpointId id, IInboxAdministration inbox, ITessagingSerializer serializer, ITypeMap typeMap) => new EndpointUnderAdministration(id, inbox, serializer, typeMap)));

   readonly ITypeMap _typeMap = typeMap;
   readonly ITessagingSerializer _serializer = serializer;

   internal TTessage Deserialize<TTessage>(ITessagingSqlLayer.FailedTessage failed) where TTessage : ITessage =>
      (TTessage)failed.DeserializeApplicationTessage(_typeMap, _serializer);

   internal EndpointId Id { get; } = id;
   internal IInboxAdministration Inbox { get; } = inbox;
}
