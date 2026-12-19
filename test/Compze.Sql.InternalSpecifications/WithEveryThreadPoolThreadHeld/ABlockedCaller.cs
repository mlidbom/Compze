using Compze.Threading.Tasks;
using Compze.Internals.SystemBX.ThreadingBX.TasksBX;
using Compze.Must;

namespace Compze.Sql.InternalSpecifications.WithEveryThreadPoolThreadHeld;

///<summary>For public operations with no contention counter, waits until the dedicated caller has actually blocked before releasing its holder.</summary>
static class ABlockedCaller
{
   internal static TResult CompletesAfter<TResult>(Func<TResult> operation, Action releaseHolder)
   {
      var starting = new TaskCompletionSource<Thread>(TaskCreationOptions.RunContinuationsAsynchronously);
      var result = Task.RunOnDedicatedThreadAsync(() =>
      {
         starting.SetResult(Thread.CurrentThread);
         return operation();
      });
      try
      {
         var caller = starting.Task.ResultUnwrappingException();
         SpinWait.SpinUntil(() => caller.ThreadState.HasFlag(ThreadState.WaitSleepJoin), TimeSpan.FromSeconds(5)).Must().BeTrue();
      }
      finally { releaseHolder(); }
      return result.ResultUnwrappingException();
   }
}
