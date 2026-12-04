using System.Text.Json.Serialization;
using Compze.Tessaging.Endpoints;

// ReSharper disable UnusedAutoPropertyAccessor.Global serilization requires it

namespace Compze.Tessaging._private.Transport.Advertisement;

///<summary>The answer to endpoint discovery: who the endpoint is and its one advertisement — every remotable tessage type it<br/>
/// serves, of every kind (tevent subscriptions, tommands, tueries, typermedia tommands), as canonical type-id strings.<br/>
/// A plain wire shape serialized by the fixed <see cref="EndpointInformationQuerySerializer"/> format.</summary>
class EndpointInformation
{
   [JsonConstructor]
   public EndpointInformation(string name, EndpointId id, HashSet<string> handledTessageTypes, Guid instanceId, HashSet<EndpointId> publishersOfInterest)
   {
      InstanceId = instanceId;
      PublishersOfInterest = publishersOfInterest;
      Name = name;
      Id = id;
      HandledTessageTypes = handledTessageTypes;
   }

   public Guid InstanceId { get; }
   public HashSet<EndpointId> PublishersOfInterest { get; }
   public string Name { get; private set; }
   public EndpointId Id { get; private set;}
   public HashSet<string> HandledTessageTypes { get; private set;}
}
