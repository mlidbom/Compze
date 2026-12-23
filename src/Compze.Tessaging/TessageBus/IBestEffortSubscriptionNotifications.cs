using Compze.DependencyInjection.Abstractions;
using Compze.Tessaging.Endpoints;

namespace Compze.Tessaging.TessageBus;

///<summary>Notifications that best-effort tevent delivery from a publisher to this endpoint has started,
/// or has resumed after tevents may have been lost.</summary>
public interface IBestEffortSubscriptionNotifications
{
   ///<summary>Registers <paramref name="handler"/> for delivery starting or resuming from <paramref name="publisher"/>.
   /// The first invocation confirms that the publisher installed this endpoint instance's advertised subscriptions.
   /// Another follows each new instance of the publisher, as when it restarts: only once this endpoint has handled the last tevent
   /// of the old instance, and no tevent of the old instance is handled after it. So what a handler reads of the publisher's state
   /// is never overwritten by an older tevent.</summary>
   ///<remarks>Each invocation runs in a fresh scope outside a transaction. Compze runs one invocation at a time
   /// per registration, coalesces notifications and retries a failed handler. A notification received during an
   /// invocation leaves another pending. The handler must be safe to repeat. Endpoint shutdown cancels its token.</remarks>
   ///<remarks>A handler can start work and leave it running, such as a monitor. The work runs outside a transaction too, and<br/>
   /// the endpoint's stop doesn't wait for it: end it before the endpoint is disposed, if it uses the endpoint's container.</remarks>
   void OnDeliveryStartedOrResumedFrom(EndpointId publisher, Func<IScopeResolver, CancellationToken, Task> handler);
}
