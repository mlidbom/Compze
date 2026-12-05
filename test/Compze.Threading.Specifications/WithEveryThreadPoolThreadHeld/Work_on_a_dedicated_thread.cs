using Compze.Must;
using Compze.Tests.Infrastructure.Threading;
using Compze.Threading.Specifications.TestInfrastructure;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.xUnitBDD;
using Xunit;

namespace Compze.Threading.Specifications.WithEveryThreadPoolThreadHeld;

[Collection(nameof(NonParallelCollection))]
public class Work_on_a_dedicated_thread
{
   [XF] public void RunOnDedicatedThreadAsync_runs_an_action_to_completion() => EveryThreadPoolThreadHeld.Run(() =>
   {
      var caller = Environment.CurrentManagedThreadId;
      var worker = caller;
      TaskCE.RunOnDedicatedThreadAsync(() => { worker = Environment.CurrentManagedThreadId; }).WaitUnwrappingException();
      worker.Must().NotBe(caller);
   });

   [XF] public void RunOnDedicatedThreadAsync_returns_the_functions_result_from_outside_the_pool() =>
      EveryThreadPoolThreadHeld.Run(() => TaskCE.RunOnDedicatedThreadAsync(() => Thread.CurrentThread.IsThreadPoolThread).ResultUnwrappingException()).Must().BeFalse();
}
