using Compze.Internals.Contracts;
using Compze.Tessaging.Endpoints;

namespace Compze.Tessaging._private.Transport.Advertisement;

///<summary>The optional part of <see cref="EndpointInformation"/> that indicates to peers this instance understands
/// subscription notifications. An empty set advertises support for sending them with no handlers of its own.</summary>
sealed class SubscriptionNotificationSupport
{
   public SubscriptionNotificationSupport(Guid instanceId, HashSet<EndpointId> publishersOfInterest)
   {
      Argument.Assert(instanceId != Guid.Empty);
      Argument.NotNull(publishersOfInterest);
      InstanceId = instanceId;
      PublishersOfInterest = publishersOfInterest;
   }

   public Guid InstanceId { get; }
   public HashSet<EndpointId> PublishersOfInterest { get; }
}
