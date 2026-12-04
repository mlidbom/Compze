using Compze.DependencyInjection.Abstractions;
using Compze.Tessaging.Endpoints;

namespace Compze.Tessaging.TessageBus._private.BestEffortDelivery;

sealed class BestEffortSubscriptionDeclarations(Action assertStillComposing) : IBestEffortSubscriptionNotifications
{
   readonly Action _assertStillComposing = assertStillComposing;
   readonly List<(EndpointId Publisher, Func<IScopeResolver, CancellationToken, Task> Read)> _registrations = [];

   public void WhenBaselineIsRequiredFrom(EndpointId publisher, Func<IScopeResolver, CancellationToken, Task> readBaseline)
   {
      _assertStillComposing();
      ArgumentNullException.ThrowIfNull(publisher);
      ArgumentNullException.ThrowIfNull(readBaseline);
      _registrations.Add((publisher, readBaseline));
   }

   internal BaselineReads Build(IScopeFactory scopes) => new(_registrations.ToLookup(it => it.Publisher, it => it.Read), scopes);
}
