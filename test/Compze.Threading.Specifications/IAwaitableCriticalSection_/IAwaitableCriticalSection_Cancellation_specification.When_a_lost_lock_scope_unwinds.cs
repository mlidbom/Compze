using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Must;
using Compze.Threading.Exceptions;
using Compze.Threading.Specifications.IAwaitableCriticalSection_.Infrastructure;
using Compze.Threading.Testing;

namespace Compze.Threading.Specifications.IAwaitableCriticalSection_;

public partial class IAwaitableCriticalSection_Cancellation_specification
{
   public class When_a_lost_lock_scope_unwinds : IAwaitableCriticalSection_Cancellation_specification
   {
      [IAwaitableCriticalSectionCancellationMatrix] public Task an_update_scope_wakes_a_waiter_on_the_change_it_made() => ObserveTheLostScope(update: true);
      [IAwaitableCriticalSectionCancellationMatrix] public Task a_read_scope_leaves_the_waiter_asleep() => ObserveTheLostScope(update: false);

      async Task ObserveTheLostScope(bool update)
      {
         var criticalSection = _factory.Create();
         using var cancellation = _factory.CreateCancellationTrigger();
         var patience = WaitTimeout.Seconds(10);
         var evaluations = IThreadGate.NewOpen(patience);
         var waitingWithOuterScope = IThreadGate.NewOpen(patience);
         var scopeUnwound = IThreadGate.NewOpen(patience);
         var changed = false;
         var observer = criticalSection.TryAwaitAsync(() =>
         {
            evaluations.AwaitPassThrough();
            return changed;
         });
         Thread caller = null!;
         var waiting = TaskCE.RunOnDedicatedThreadAsync(WaitWithOuterScope);
         try
         {
            await waitingWithOuterScope.AwaitPassedThroughCountEqualToAsync(1);
            CancelAndHoldTheLockUntilTheScopeUnwinds();

            if(update) (await observer.WaitAsync(patience)).Must().BeTrue();
            else (await evaluations.TryAwaitPassedThroughCountEqualToAsync(2, timeout: WaitTimeout.Milliseconds(300))).Must().BeFalse();
         }
         finally
         {
            criticalSection.Update(() => changed = true);
            await waiting;
            await observer.WaitAsync(patience);
         }

         void CancelAndHoldTheLockUntilTheScopeUnwinds()
         {
            using var holder = criticalSection.TakeReadLock();
            cancellation.Cancel(caller);
            scopeUnwound.AwaitPassedThroughCountEqualTo(1);
         }

         void WaitWithOuterScope()
         {
            caller = Thread.CurrentThread;
            evaluations.AwaitPassedThroughCountEqualTo(1);
            try
            {
               using(update ? (IDisposable)criticalSection.TakeUpdateLock() : criticalSection.TakeReadLock())
               {
                  if(update) changed = true;
                  criticalSection.TryAwait(() =>
                  {
                     waitingWithOuterScope.AwaitPassThrough();
                     return false;
                  }, cancellation.Token, waitTimeout: WaitTimeout.Seconds(30), lockTimeout: LockTimeout.Milliseconds(300));
               }
            }
            catch(TakeLockTimeoutException)
            {
               scopeUnwound.AwaitPassThrough();
               return;
            }
            throw new InvalidOperationException("The outer scope should have lost its lock when restoration timed out.");
         }
      }
   }
}
