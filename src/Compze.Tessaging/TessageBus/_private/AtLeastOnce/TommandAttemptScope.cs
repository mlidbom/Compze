using Compze.Contracts;
using Compze.Tessaging.TessageBus.AtLeastOnce;

namespace Compze.Tessaging.TessageBus._private.AtLeastOnce;

///<summary>Supplies the current try to both method parameters and constructor-injected dependencies of its scope.</summary>
sealed class TommandAttemptScope
{
   ITommandAttempt? _attempt;
   internal ITommandAttempt Attempt => _attempt._assert().NotNull();
   internal void Begin(ITommandAttempt attempt)
   {
      State.Assert(_attempt == null);
      _attempt = attempt;
   }
}
