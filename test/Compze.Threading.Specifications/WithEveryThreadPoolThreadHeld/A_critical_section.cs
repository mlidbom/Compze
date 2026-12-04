using Compze.Must;
using Compze.Tests.Infrastructure.Threading;
using Compze.Threading.Specifications.TestInfrastructure;
using Compze.Tests.Infrastructure;
using Compze.Threading.Specifications.ICriticalSection_.Infrastructure;
using Xunit;

namespace Compze.Threading.Specifications.WithEveryThreadPoolThreadHeld;

[Collection(nameof(NonParallelCollection))]
public class A_critical_section : UniversalTestBase
{
   readonly ICriticalSectionMatrixAttribute.Factory<A_critical_section> _factory = new();
   readonly ICriticalSection _criticalSection;

   public A_critical_section() => _criticalSection = _factory.Create(LockTimeout.Seconds(15));

   protected override void DisposeInternal() => _factory.Dispose();

   [ICriticalSectionMatrix] public void TakeLock_on_another_thread_enters_after_the_hold_is_disposed() =>
      EveryThreadPoolThreadHeld.Run(() => ContendingForALock.Run(_criticalSection, () => _criticalSection.TakeLock(), () =>
      {
         using(_criticalSection.TakeLock()) return true;
      })).Must().BeTrue();

   [ICriticalSectionMatrix] public void Locked_runs_its_action() =>
      EveryThreadPoolThreadHeld.Run(() =>
      {
         var called = false;
         _criticalSection.Locked(() => { called = true; });
         return called;
      }).Must().BeTrue();

   [ICriticalSectionMatrix] public void Locked_returns_its_functions_result() =>
      EveryThreadPoolThreadHeld.Run(() => _criticalSection.Locked(() => 42)).Must().Be(42);
}
