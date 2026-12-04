using Compze.Tessaging.Endpoints;
using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging.TessageBus._private.BestEffortDelivery;

///<summary>A request by a publisher attachment to refresh the subscriber instance whose advertisement it installed.</summary>
sealed class BaselineNotice(EndpointId publisher, Guid publisherInstance, Guid subscriberInstance, long attachment, long number) : ITuery<BaselineAcknowledgement>
{
   public EndpointId Publisher { get; } = publisher;
   public Guid PublisherInstance { get; } = publisherInstance;
   public Guid SubscriberInstance { get; } = subscriberInstance;
   public long Attachment { get; } = attachment;
   public long Number { get; } = number;
}

sealed class BaselineAcknowledgement(bool accepted)
{
   public bool Accepted { get; } = accepted;
}
