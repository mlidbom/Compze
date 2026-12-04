namespace Compze.Tessaging.TessageBus._private.BestEffortDelivery;

sealed class SubscriptionAcknowledgement(bool accepted)
{
   public bool Accepted { get; } = accepted;
}
