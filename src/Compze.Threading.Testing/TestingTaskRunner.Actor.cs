using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Threading.Tasks;

namespace Compze.Threading.Testing;

public sealed partial class TestingTaskRunner
{
   ///<summary>The executing <see cref="System.Threading.Tasks.Task"/> and, when its work failed, its place in the order the actors failed.<br/>
   /// A synchronous wait can then observe the first failure even when actors completed in another order than they started.</summary>
   sealed class Actor
   {
      internal Task Task { get; }
      internal long FailureOrder { get; private set; }

      internal Actor(Action work, Func<long> nextFailureOrder) => Task = TaskCE.RunOnDedicatedThreadAsync(() =>
      {
         try { work(); }
         catch
         {
            FailureOrder = nextFailureOrder();
            throw;
         }
      });

      internal Actor(Func<Task> work, Func<long> nextFailureOrder) => Task = TaskCE.RunAsync(async () =>
      {
         try { await work().caf(); }
         catch
         {
            FailureOrder = nextFailureOrder();
            throw;
         }
      });
   }
}
