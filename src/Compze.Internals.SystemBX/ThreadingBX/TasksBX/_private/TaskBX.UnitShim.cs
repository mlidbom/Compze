using Compze.Threading.Tasks;

namespace Compze.Internals.SystemBX.ThreadingBX.TasksBX._private;

static class TaskUnit
{
   public static async Task<Unit> AsUnitAsync(this Task task)
   {
      await task.caf();
      return unit;
   }
}
