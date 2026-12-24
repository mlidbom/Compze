using System.Text.Json.Serialization;
using Compze.Internals.Contracts;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints._private;

// ReSharper disable UnusedAutoPropertyAccessor.Global serilization requires it

namespace Compze.Tessaging._private.Transport.Advertisement;

///<summary>The endpoint discovery response: who the endpoint is and its one advertisement — every remotable tessage type it<br/>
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

   ///<summary>The instance of the endpoint that responded to discovery with this advertisement. Every endpoint that speaks this<br/>
   /// process's transport protocol version advertises it.</summary>
   internal EndpointInstance Instance => new(Id, SubscriptionNotifications._assert().NotNull().InstanceId);
   public string Name { get; private set; }
   public EndpointId Id { get; private set;}
   public HashSet<string> HandledTessageTypes { get; private set;}
}
