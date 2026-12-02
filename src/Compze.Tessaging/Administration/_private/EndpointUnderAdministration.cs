using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.TessageBus._internal;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging._internal.SqlLayer;

namespace Compze.Tessaging.Administration._private;

///<summary>The endpoint as the administration API's tueries and tommands see it, in the endpoint's own process: what they answer<br/>
/// from and act on.</summary>
class EndpointUnderAdministration(EndpointId id, IInboxAdministration inbox, ITessagingSerializer serializer)
{
   internal static void RegisterWith(IComponentRegistrar registrar) =>
      registrar.Register(Singleton.For<EndpointUnderAdministration>()
                                  .CreatedBy((EndpointId id, IInboxAdministration inbox, ITessagingSerializer serializer) => new EndpointUnderAdministration(id, inbox, serializer)));

   readonly ITessagingSerializer _serializer = serializer;

   internal TTessage Deserialize<TTessage>(ITessagingSqlLayer.FailedTessage failed) where TTessage : ITessage
   {
      var stored = _serializer.DeserializeTessage(failed.TypeId.Type, failed.SerializedTessage);
      return (TTessage)(stored is IPublisherTevent<ITevent> wrapper ? wrapper.Tevent : stored);
   }

   internal EndpointId Id { get; } = id;
   internal IInboxAdministration Inbox { get; } = inbox;
}
