using Compze.DependencyInjection.Abstractions;
using Compze.Tessaging.Endpoints;

namespace Compze.Tessaging.TessageBus;

///<summary>Declares how the subscriber refreshes its view of a publisher once best-effort delivery to this endpoint
/// starts and whenever it may have missed a committed tevent.</summary>
public interface IBestEffortSubscriptionNotifications
{
   //review-naming: IBestEffortSubscriptionNotifications and WhenBaselineIsRequiredFrom describe the subscriber's declaration.
   ///<summary>Runs <paramref name="readBaseline"/> in a fresh scope outside a transaction after <paramref name="publisher"/>
   /// installs this endpoint's advertised subscriptions. Later calls ask it to reread the publisher after a possible gap.
   /// Each registration runs one read at a time, coalesces requests and retries a failed read. A read must be safe to repeat.
   /// The cancellation token signals endpoint shutdown.</summary>
   void WhenBaselineIsRequiredFrom(EndpointId publisher, Func<IScopeResolver, CancellationToken, Task> readBaseline);
}
