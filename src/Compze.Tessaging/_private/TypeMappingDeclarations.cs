using Compze.TypeIdentifiers;
using Compze.Tessaging.TessageBus.AtLeastOnce;
using Compze.Tessaging.TessageBus._private.Inbox;
using Compze.Tessaging.TessageBus._private.BestEffortDelivery;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tessaging._private.Transport.Advertisement;

[assembly: AssemblyTypeMapper(typeof(Compze.Tessaging._private.TessagingAssemblyTypeMapper))]

namespace Compze.Tessaging._private;

//The conventional name AssemblyTypeMapper belongs to Compze.Tessaging.Abstractions, which shares this root namespace and is
//visible here through InternalsVisibleTo, so this assembly's mapper carries its assembly's name.
#pragma warning disable CA1812 // Instantiated via reflection through the [assembly: AssemblyTypeMapper(typeof(...))] attribute.
class TessagingAssemblyTypeMapper : IAssemblyTypeMapper
{
   public void Map(IAssemblyTypeMappingRegistrar map)
      => map.Map<EndpointInformationQuery>("e441c4e2-cc09-4331-9dd9-c9790e72987a")
            .Map<TommandHandlingAttemptId>("2d41d1a2-c240-4432-9448-600a3a062cc7")
            .Map<ScheduledTeventPublication>("b8670b2f-ecd0-419e-887f-b31d06df2fb2")
            .Map<DeliveryStartedOrResumedNotice>("d25a885a-b70e-48f8-92a5-26a959890986")
            .Map<SubscriberConfirmationRequest>("d50306ec-267e-4af3-bb13-579fab51bfc9")
            .Map<EndpointAddress>("f2a3b4c5-d6e7-4f80-91a2-b3c4d5e6f7a8");
}
