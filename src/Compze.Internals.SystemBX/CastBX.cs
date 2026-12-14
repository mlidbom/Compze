using Compze.Contracts;

namespace Compze.Internals.SystemBX;

public static class CastBX
{
   public static TTarget CastTo<TTarget>(this object me) => (TTarget)me._assert().NotNull();
}
