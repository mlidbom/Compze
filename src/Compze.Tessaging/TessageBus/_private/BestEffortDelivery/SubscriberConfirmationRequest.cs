using Compze.Tessaging.Endpoints;
using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging.TessageBus._private.BestEffortDelivery;

///<summary>A newly started subscriber has found its publisher. If the publisher still has the previous subscriber
/// at the same address, its next registry reconciliation must fetch the advertisement again.</summary>
sealed class SubscriberConfirmationRequest(EndpointId subscriber, Guid subscriberInstance, Guid publisherInstance) : ITuery<SubscriptionAcknowledgement>
{
   public EndpointId Subscriber { get; } = subscriber;
   public Guid SubscriberInstance { get; } = subscriberInstance;
   public Guid PublisherInstance { get; } = publisherInstance;
}
