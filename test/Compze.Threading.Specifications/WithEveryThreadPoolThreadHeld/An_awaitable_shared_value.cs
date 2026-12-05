using Compze.Must;
using Compze.Tests.Infrastructure.Threading;
using Compze.Threading.Specifications.TestInfrastructure;
using Compze.Tests.Infrastructure;
using Compze.Threading.Specifications.IAwaitableShared_.Infrastructure;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Threading.ResourceAccess;
using Compze.Threading.Testing;
using Xunit;

namespace Compze.Threading.Specifications.WithEveryThreadPoolThreadHeld;

[Collection(nameof(NonParallelCollection))]
public class An_awaitable_shared_value : UniversalTestBase
{
   readonly IAwaitableSharedMatrixAttribute.Factory<An_awaitable_shared_value> _factory = new();
   readonly IAwaitableShared<SharedTestValue> _shared;

   public An_awaitable_shared_value() => _shared = _factory.Create(new SharedTestValue(), LockTimeout.Seconds(15), WaitTimeout.Seconds(15));

   protected override void DisposeInternal() => _factory.Dispose();

   [IAwaitableSharedMatrix] public void Read_returns_the_shared_value() =>
      EveryThreadPoolThreadHeld.Run(() => ContendingForALock.Run(_shared.CriticalSection, () => _shared.CriticalSection.TakeUpdateLock(),
                                                                () => _shared.Read(it => it.Value))).Must().Be(0);

   [IAwaitableSharedMatrix] public void Update_persists_the_change() =>
      EveryThreadPoolThreadHeld.Run(() =>
      {
         _shared.Update(it => it.Value = 42);
         return _shared.Read(it => it.Value);
      }).Must().Be(42);

   [IAwaitableSharedMatrix] public void Await_returns_after_an_update_satisfies_the_condition() =>
      AfterAnUpdate(condition => _shared.Await(condition));

   [IAwaitableSharedMatrix] public void TryAwait_returns_true_after_an_update_satisfies_the_condition() =>
      AfterAnUpdate(condition => _shared.TryAwait(condition).Must().BeTrue());

   [IAwaitableSharedMatrix] public void ReadWhen_reads_the_updated_value() =>
      AfterAnUpdate(condition => _shared.ReadWhen(condition, it => it.Value).Must().Be(42));

   [IAwaitableSharedMatrix] public void UpdateWhen_updates_the_value_after_the_condition_holds() =>
      AfterAnUpdate(condition => _shared.UpdateWhen(condition, it => ++it.Value).Must().Be(43));

   [IAwaitableSharedMatrix] public void TryReadWhen_reads_the_updated_value() =>
      AfterAnUpdate(condition =>
      {
         _shared.TryReadWhen(condition, it => it.Value, out var value).Must().BeTrue();
         value.Must().Be(42);
      });

   [IAwaitableSharedMatrix] public void TryUpdateWhen_updates_the_value_after_the_condition_holds() =>
      AfterAnUpdate(condition =>
      {
         _shared.TryUpdateWhen(condition, it => ++it.Value, out var value).Must().BeTrue();
         value.Must().Be(43);
      });

   [IAwaitableSharedMatrix] public void cancelling_a_wait_on_another_thread_ends_TryAwait()
   {
      using var cancellation = new CancellationTokenSource();
      var failure = EveryThreadPoolThreadHeld.Run(() =>
      {
         var evaluated = IThreadGate.NewOpen(WaitTimeout.Seconds(15));
         var canceller = TaskCE.RunOnDedicatedThreadAsync(() =>
         {
            evaluated.Await(it => it.Passed > 0);
            using(_shared.CriticalSection.TakeReadLock()) {}
            cancellation.Cancel();
         });

         try { return Record.Exception(() => _shared.TryAwait(Condition, cancellation.Token)); }
         finally { canceller.WaitUnwrappingException(); }

         bool Condition(SharedTestValue value)
         {
            evaluated.AwaitPassThrough();
            return value.Value == 42;
         }
      });

      Assert.IsAssignableFrom<OperationCanceledException>(failure).CancellationToken.Must().Be(cancellation.Token);
   }

   void AfterAnUpdate(Action<Func<SharedTestValue, bool>> wait) => EveryThreadPoolThreadHeld.Run(() =>
   {
      var evaluated = IThreadGate.NewOpen(WaitTimeout.Seconds(15));
      var updater = TaskCE.RunOnDedicatedThreadAsync(() =>
      {
         evaluated.Await(it => it.Passed > 0);
         _shared.Update(it => it.Value = 42);
      });

      try { wait(Condition); }
      finally { updater.WaitUnwrappingException(); }

      bool Condition(SharedTestValue value)
      {
         evaluated.AwaitPassThrough();
         return value.Value == 42;
      }
   });
}
