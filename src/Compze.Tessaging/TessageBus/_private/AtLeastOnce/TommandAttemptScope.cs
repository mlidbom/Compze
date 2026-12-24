using Compze.Internals.Contracts;
using Compze.Tessaging.TessageBus.AtLeastOnce;

namespace Compze.Tessaging.TessageBus._private.AtLeastOnce;

///<summary>Supplies the current handling attempt to both method parameters and constructor-injected dependencies of its scope.</summary>
sealed class TommandAttemptScope
{
   ITommandHandlingAttempt? _attempt;
   internal ITommandHandlingAttempt Attempt => _attempt._assert().NotNull();
   internal void Start(ITommandHandlingAttempt attempt)
   {
      State.Assert(_attempt == null);
      _attempt = attempt;
   }
}
