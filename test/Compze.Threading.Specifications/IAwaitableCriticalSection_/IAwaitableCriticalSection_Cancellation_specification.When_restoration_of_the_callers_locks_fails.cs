using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Must;
using Compze.Threading.Exceptions;
using Compze.Threading.Specifications.IAwaitableCriticalSection_.Infrastructure;
using Compze.Threading.Specifications.TestInfrastructure;
using Compze.Threading.Testing;
using Xunit;

namespace Compze.Threading.Specifications.IAwaitableCriticalSection_;

public partial class IAwaitableCriticalSection_Cancellation_specification
{
   public class When_restoration_of_the_callers_locks_fails : IAwaitableCriticalSection_Cancellation_specification
   {
      static readonly WaitTimeout Patience = WaitTimeout.Seconds(10);

      [IAwaitableCriticalSectionCancellationMatrix] public async Task a_restoration_timeout_reports_what_was_being_restored_and_both_threads_stacks()
      {
         var failure = await InterruptOrTimeOutTheRestoration(interrupt: false);
         Assert.IsAssignableFrom<TakeLockTimeoutException>(failure);
         failure.Message.Must().Contain("restoring the caller's lock levels after a cancelled condition wait");
         failure.Message.Must().Contain(nameof(HoldTheLockUntilRestorationFails));
         failure.StackTrace.Must().NotBeNull().Contain(nameof(WaitWithTwoOuterLocks));
      }

      [IAwaitableCriticalSectionCancellationMatrix] public async Task an_interrupted_restoration_leaves_scopes_that_can_unwind_and_preserves_a_new_acquisition()
      {
         Assert.IsType<ThreadInterruptedException>(await InterruptOrTimeOutTheRestoration(interrupt: true));
      }

      readonly IThreadGate _enteredCondition = IThreadGate.NewOpen(Patience);
      readonly IThreadGate _leavingWait = IThreadGate.NewClosed(Patience);
      readonly IThreadGate _outerScopesUnwound = IThreadGate.NewClosed(Patience);
      Thread _waiter = null!;

      async Task<Exception> InterruptOrTimeOutTheRestoration(bool interrupt)
      {
         var criticalSection = _factory.Create(LockTimeout.Seconds(10));
         using var cancellation = _factory.CreateCancellationTrigger();
         var restorationTimeout = interrupt ? LockTimeout.Seconds(10) : LockTimeout.Milliseconds(300);
         var waitingThread = TaskCE.RunOnDedicatedThreadAsync(() => WaitWithTwoOuterLocks(criticalSection, restorationTimeout, cancellation.Token));
         try
         {
            HoldTheLockUntilRestorationFails(criticalSection, cancellation, interrupt);
            _leavingWait.Open();
            await _outerScopesUnwound.AwaitQueueLengthEqualToAsync(1);
            //Both old scopes unwound while the waiter held a fresh acquisition of this critical section.
            AssertCanTakeReadLock(criticalSection, expected: false);
         }
         finally
         {
            _leavingWait.Open();
            _outerScopesUnwound.Open();
            await waitingThread;
         }

         AssertCanTakeReadLock(criticalSection, expected: true);
         return await waitingThread;
      }

      void HoldTheLockUntilRestorationFails(IAwaitableCriticalSection criticalSection, CancellationTrigger cancellation, bool interrupt)
      {
         _enteredCondition.AwaitPassedThroughCountEqualTo(1);
         using(criticalSection.TakeReadLock())
         {
            var beforeRestoration = criticalSection.ContentionCount;
            cancellation.Cancel(_waiter);
            if(interrupt)
            {
               SpinWait.SpinUntil(() => criticalSection.ContentionCount > beforeRestoration, Patience).Must().BeTrue();
               _waiter.Interrupt();
            }
            _leavingWait.AwaitQueueLengthEqualTo(1);
         }
      }

      Exception WaitWithTwoOuterLocks(IAwaitableCriticalSection criticalSection, LockTimeout restorationTimeout, CancellationToken cancellation)
      {
         _waiter = Thread.CurrentThread;
         IReadLock? replacement = null;
         try
         {
            var failure = Record.Exception(() =>
            {
               using(criticalSection.TakeReadLock())
               using(criticalSection.TakeUpdateLock())
               {
                  try
                  {
                     criticalSection.TryAwait(() =>
                     {
                        _enteredCondition.AwaitPassThrough();
                        return false;
                     }, cancellation, waitTimeout: WaitTimeout.Seconds(30), lockTimeout: restorationTimeout);
                  }
                  finally
                  {
                     _leavingWait.AwaitPassThrough();
                     replacement = criticalSection.TakeReadLock();
                  }
               }
            });
            _outerScopesUnwound.AwaitPassThrough(CancellationToken.None);
            return Assert.IsAssignableFrom<Exception>(failure);
         }
         finally { replacement?.Dispose(); }
      }
   }
}
