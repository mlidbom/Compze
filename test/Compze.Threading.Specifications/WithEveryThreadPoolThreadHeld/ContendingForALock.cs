using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Must;

namespace Compze.Threading.Specifications.WithEveryThreadPoolThreadHeld;

///<summary>Starts the operation on a dedicated thread. Only when <see cref="ICriticalSectionInfo.ContentionCount"/> shows that it tried
/// to acquire the held lock does the holder release it. The caller observes the result of that pending operation.</summary>
static class ContendingForALock
{
   internal static TResult Run<TResult>(ICriticalSectionInfo section, Func<IDisposable> takeHold, Func<TResult> operation)
   {
      Task<TResult> contender;
      using(takeHold())
      {
         var before = section.ContentionCount;
         contender = TaskCE.RunOnDedicatedThreadAsync(operation);
         SpinWait.SpinUntil(() => section.ContentionCount > before, TimeSpan.FromSeconds(5)).Must().BeTrue();
      }
      return contender.ResultUnwrappingException();
   }
}
