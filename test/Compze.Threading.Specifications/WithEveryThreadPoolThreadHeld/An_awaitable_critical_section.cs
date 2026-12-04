using Compze.Must;
using Compze.Tests.Infrastructure.Threading;
using Compze.Threading.Specifications.TestInfrastructure;
using Compze.Tests.Infrastructure;
using Compze.Threading.Specifications.IAwaitableCriticalSection_.Infrastructure;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Threading.Testing;
using Xunit;

namespace Compze.Threading.Specifications.WithEveryThreadPoolThreadHeld;

[Collection(nameof(NonParallelCollection))]
public class An_awaitable_critical_section : UniversalTestBase
{
   readonly IAwaitableCriticalSectionMatrixAttribute.Factory<An_awaitable_critical_section> _factory = new();
   readonly IAwaitableCriticalSection _criticalSection;

   public An_awaitable_critical_section() => _criticalSection = _factory.Create(LockTimeout.Seconds(15), WaitTimeout.Seconds(15));

   protected override void DisposeInternal() => _factory.Dispose();

   [IAwaitableCriticalSectionMatrix] public void TakeReadLock_acquires_and_releases_a_contended_lock() =>
      EveryThreadPoolThreadHeld.Run(() => ContendingForALock.Run(_criticalSection, () => _criticalSection.TakeUpdateLock(), () =>
      {
         using(_criticalSection.TakeReadLock()) return true;
      })).Must().BeTrue();

   [IAwaitableCriticalSectionMatrix] public void TakeUpdateLock_acquires_and_releases_an_update_lock() =>
      EveryThreadPoolThreadHeld.Run(() => _criticalSection.TakeUpdateLock().Dispose());

   [IAwaitableCriticalSectionMatrix] public void Read_returns_the_result() =>
      EveryThreadPoolThreadHeld.Run(() => _criticalSection.Read(() => 42)).Must().Be(42);

   [IAwaitableCriticalSectionMatrix] public void Update_returns_the_result() =>
      EveryThreadPoolThreadHeld.Run(() => _criticalSection.Update(() => 42)).Must().Be(42);

   [IAwaitableCriticalSectionMatrix] public void TakeReadLockWhen_acquires_the_lock_after_an_update() =>
      AfterAnUpdate(condition => _criticalSection.TakeReadLockWhen(condition).Dispose());

   [IAwaitableCriticalSectionMatrix] public void TakeUpdateLockWhen_acquires_the_lock_after_an_update() =>
      AfterAnUpdate(condition => _criticalSection.TakeUpdateLockWhen(condition).Dispose());

   [IAwaitableCriticalSectionMatrix] public void TryTakeReadLockWhen_acquires_the_lock_after_an_update() =>
      AfterAnUpdate(condition =>
      {
         using var taken = _criticalSection.TryTakeReadLockWhen(condition);
         taken.Must().NotBeNull();
      });

   [IAwaitableCriticalSectionMatrix] public void TryTakeUpdateLockWhen_acquires_the_lock_after_an_update() =>
      AfterAnUpdate(condition =>
      {
         using var taken = _criticalSection.TryTakeUpdateLockWhen(condition);
         taken.Must().NotBeNull();
      });

   [IAwaitableCriticalSectionMatrix] public void ReadWhen_returns_the_result_after_an_update() =>
      AfterAnUpdate(condition => _criticalSection.ReadWhen(condition, () => 42).Must().Be(42));

   [IAwaitableCriticalSectionMatrix] public void UpdateWhen_returns_the_result_after_an_update() =>
      AfterAnUpdate(condition => _criticalSection.UpdateWhen(condition, () => 42).Must().Be(42));

   [IAwaitableCriticalSectionMatrix] public void TryReadWhen_returns_the_result_after_an_update() =>
      AfterAnUpdate(condition =>
      {
         _criticalSection.TryReadWhen(condition, () => 42, out var result).Must().BeTrue();
         result.Must().Be(42);
      });

   [IAwaitableCriticalSectionMatrix] public void TryUpdateWhen_returns_the_result_after_an_update() =>
      AfterAnUpdate(condition =>
      {
         _criticalSection.TryUpdateWhen(condition, () => 42, out var result).Must().BeTrue();
         result.Must().Be(42);
      });

   void AfterAnUpdate(Action<Func<bool>> wait) => EveryThreadPoolThreadHeld.Run(() =>
   {
      var evaluated = IThreadGate.NewOpen(WaitTimeout.Seconds(15));
      var ready = false;
      var updater = TaskCE.RunOnDedicatedThreadAsync(() =>
      {
         evaluated.Await(it => it.Passed > 0);
         _criticalSection.Update(() => ready = true);
      });

      try { wait(Condition); }
      finally { updater.WaitUnwrappingException(); }

      bool Condition()
      {
         evaluated.AwaitPassThrough();
         return ready;
      }
   });
}
