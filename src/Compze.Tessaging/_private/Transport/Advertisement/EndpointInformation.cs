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
   public EndpointInformation(string name, EndpointId id, HashSet<string> handledTessageTypes, SubscriptionNotificationSupport? subscriptionNotifications = null)
   {
      SubscriptionNotifications = subscriptionNotifications;
      Name = name;
      Id = id;
      HandledTessageTypes = handledTessageTypes;
   }

   ///<summary>Absent from an older peer's advertisement. Its ordinary subscriptions still apply.</summary>
   public SubscriptionNotificationSupport? SubscriptionNotifications { get; }

   internal bool HasSameAdvertisedIdentityAs(EndpointInformation serving) =>
      Id == serving.Id && SubscriptionNotifications?.InstanceId == serving.SubscriptionNotifications?.InstanceId;
   public string Name { get; private set; }
   public EndpointId Id { get; private set;}
   public HashSet<string> HandledTessageTypes { get; private set;}
}
