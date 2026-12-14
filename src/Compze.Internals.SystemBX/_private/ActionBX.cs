namespace Compze.Internals.SystemBX._private;

static class ActionBX
{
   public static void InvokeAll(this IEnumerable<Action> @this) => @this.ForEach(me => me.Invoke());
}
