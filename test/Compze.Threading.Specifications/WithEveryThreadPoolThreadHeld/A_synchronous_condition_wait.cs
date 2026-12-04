using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Must;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Threading;
using Compze.Threading.Specifications.IAwaitableCriticalSection_.Infrastructure;
using Compze.Threading.Specifications.TestInfrastructure;
using Compze.Threading.Testing;
using Xunit;

namespace Compze.Threading.Specifications.WithEveryThreadPoolThreadHeld;

[Collection(nameof(NonParallelCollection))]
public class A_synchronous_condition_wait : UniversalTestBase
{
   readonly IAwaitableCriticalSectionMatrixAttribute.Factory<A_synchronous_condition_wait> _factory = new();
   protected override void DisposeInternal() => _factory.Dispose();

   [IAwaitableCriticalSectionMatrix] public async Task an_update_wakes_the_waiter_while_every_worker_is_still_held()
   {
      var criticalSection = _factory.Create();
      var evaluated = IThreadGate.NewOpen(WaitTimeout.Seconds(10));
      var returned = IThreadGate.NewOpen(WaitTimeout.Seconds(10));
      var ready = false;
      var waiter = TaskCE.RunOnDedicatedThreadAsync(() =>
      {
         criticalSection.TryAwait(() =>
         {
            evaluated.AwaitPassThrough();
            return ready;
         }, waitTimeout: WaitTimeout.Seconds(30)).Must().BeTrue();
         returned.AwaitPassThrough();
      });

      try
      {
         EveryThreadPoolThreadHeld.Run(() =>
         {
            evaluated.AwaitPassedThroughCountEqualTo(1);
            criticalSection.Update(() => ready = true);
            returned.AwaitPassedThroughCountEqualTo(1);
         });
      }
      finally
      {
         criticalSection.Update(() => ready = true);
         await waiter;
      }
   }
}
