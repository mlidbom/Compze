using Compze.Internals.SystemCE;
using Compze.Must;

using Compze.Tests.Infrastructure;
using Compze.Threading.Specifications.IAwaitableCriticalSection_.Infrastructure;
using Compze.Threading.Specifications.TestInfrastructure;
using Compze.Threading.Testing;
using Xunit;

namespace Compze.Threading.Specifications;

[Collection(nameof(NonParallelCollection))]
public class ContentionCount_specification : UniversalTestBase
{
   readonly IAwaitableCriticalSectionMatrixAttribute.Factory<ContentionCount_specification> _factory = new();
   readonly TestingTaskRunner _runner = new(30.Seconds());

   protected override void DisposeInternal()
   {
      _runner.Dispose();
      _factory.Dispose();
   }

   public class IAwaitableCriticalSection_ContentionCount : ContentionCount_specification
   {
      [IAwaitableCriticalSectionMatrix] public void Is_zero_when_no_contention_occurs()
      {
         var criticalSection = _factory.Create();

         using(criticalSection.TakeUpdateLock()) {}
         using(criticalSection.TakeReadLock()) {}

         criticalSection.ContentionCount.Must().Be(0L);
      }

      [IAwaitableCriticalSectionMatrix] public void Increments_when_another_thread_contends_for_the_lock()
      {
         var criticalSection = _factory.Create();

         using var blockingLock = criticalSection.TakeUpdateLock();

         _runner.Start(() => { using(criticalSection.TakeUpdateLock()) {} });

         SpinWait.SpinUntil(() => criticalSection.ContentionCount >= 1, 5.Seconds()).Must().BeTrue();
      }
   }
}
