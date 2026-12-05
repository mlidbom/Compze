using Compze.DependencyInjection.Abstractions;
using Compze.Tessaging.Endpoints;

namespace Compze.Tessaging.TessageBus;

///<summary>Notifications that best-effort tevent delivery from a publisher to this endpoint has started,
/// or has resumed after tevents may have been lost.</summary>
public interface IBestEffortSubscriptionNotifications
{
   ///<summary>Registers <paramref name="handler"/> for delivery starting or resuming from <paramref name="publisher"/>.
   /// Both endpoints must support notifications. The first invocation confirms that the publisher installed this endpoint instance's advertised subscriptions.</summary>
   ///<remarks>Each invocation runs in a fresh scope outside a transaction. Compze runs one invocation at a time
   /// per registration, coalesces notifications and retries a failed handler. A notification received during an
   /// invocation leaves another pending. The handler must be safe to repeat. Endpoint shutdown cancels its token.</remarks>
   void OnDeliveryStartedOrResumedFrom(EndpointId publisher, Func<IScopeResolver, CancellationToken, Task> handler);
}
