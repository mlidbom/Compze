using Compze.SystemCE;
using Compze.Threading.Tasks;

namespace Compze.Internals.SystemCE.ThreadingCE.TasksCE._private;

static class TaskUnit
{
   public static async Task<Unit> AsUnitAsync(this Task task)
   {
      await task.caf();
      return unit;
   }
}
