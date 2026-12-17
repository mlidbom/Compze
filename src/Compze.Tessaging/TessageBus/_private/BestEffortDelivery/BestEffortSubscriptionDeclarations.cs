using Compze.DependencyInjection.Abstractions;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints._private;

namespace Compze.Tessaging.TessageBus._private.BestEffortDelivery;

sealed class BestEffortSubscriptionDeclarations(Action assertStillComposing) : IBestEffortSubscriptionNotifications
{
   readonly Action _assertStillComposing = assertStillComposing;
   readonly List<(EndpointId Publisher, Func<IScopeResolver, CancellationToken, Task> Handler)> _registrations = [];

   public void OnDeliveryStartedOrResumedFrom(EndpointId publisher, Func<IScopeResolver, CancellationToken, Task> handler)
   {
      _assertStillComposing();
      ArgumentNullException.ThrowIfNull(publisher);
      ArgumentNullException.ThrowIfNull(handler);
      _registrations.Add((publisher, handler));
   }

   internal SubscriptionNotificationHandlers Build(IScopeFactory scopes, EndpointInstance instance, SubscriptionNotificationRetry retry) =>
      new(_registrations.ToLookup(it => it.Publisher, it => it.Handler), scopes, instance, retry);
}
