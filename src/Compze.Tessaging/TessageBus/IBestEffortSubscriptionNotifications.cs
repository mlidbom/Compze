using Compze.DependencyInjection.Abstractions;
using Compze.Tessaging.Endpoints;

namespace Compze.Tessaging.TessageBus;

///<summary>Notifications that best-effort tevent delivery from a publisher has started, or has resumed after tevents may have been<br/>
/// lost: to the endpoint, registered where it is composed (<see cref="EndpointBuilder.BestEffortSubscriptionNotifications"/>), or<br/>
/// to dynamic observers, for as long as they observe<br/>
/// (<see cref="IDynamicTeventObservers.ObserveTevents(Action{ITeventObservationRegistrar},Action{IBestEffortSubscriptionNotifications})"/>).</summary>
public interface IBestEffortSubscriptionNotifications
{
   ///<summary>Registers <paramref name="handler"/> for delivery starting or resuming from <paramref name="publisher"/>.
   /// The first invocation confirms that the publisher delivers what was subscribed to: the endpoint's subscriptions, for a
   /// registration of the endpoint's, and also those of the dynamic observers, for a registration of theirs.
   /// Another follows each new instance of the publisher, as when it restarts: only once this endpoint has handled the last tevent
   /// of the old instance, and no tevent of the old instance is handled after it. So what a handler reads of the publisher's state
   /// is never overwritten by an older tevent.</summary>
   ///<remarks>Each invocation runs in a fresh scope outside a transaction. Compze runs one invocation at a time
   /// per registration, coalesces notifications and retries a failed handler. A notification received during an
   /// invocation leaves another pending. The handler must be safe to repeat. Endpoint shutdown cancels its token, and so does
   /// the end of the dynamic observers that registered it.</remarks>
   void OnDeliveryStartedOrResumedFrom(EndpointId publisher, Func<IScopeResolver, CancellationToken, Task> handler);
}
