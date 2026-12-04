using Compze.Tessaging.Endpoints;
using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging.TessageBus._private.BestEffortDelivery;

///<summary>A publisher attachment's notice that delivery to the subscriber instance whose advertisement it installed has started or resumed.</summary>
sealed class DeliveryStartedOrResumedNotice(EndpointId publisher, Guid publisherInstance, Guid subscriberInstance, long attachment, long number) : ITuery<SubscriptionAcknowledgement>
{
   public EndpointId Publisher { get; } = publisher;
   public Guid PublisherInstance { get; } = publisherInstance;
   public Guid SubscriberInstance { get; } = subscriberInstance;
   public long Attachment { get; } = attachment;
   public long Number { get; } = number;
}
