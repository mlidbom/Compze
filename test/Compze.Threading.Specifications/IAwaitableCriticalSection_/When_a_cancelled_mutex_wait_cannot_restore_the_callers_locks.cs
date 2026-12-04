using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Must;
using Compze.Tests.Infrastructure;
using Compze.Threading.Exceptions;
using Compze.Threading.Interprocess;
using Compze.Threading.Testing;
using Compze.xUnitBDD;
using Xunit;

namespace Compze.Threading.Specifications.IAwaitableCriticalSection_;

public class When_a_cancelled_mutex_wait_cannot_restore_the_callers_locks : UniversalTestBase
{
   static readonly WaitTimeout Patience = WaitTimeout.Seconds(10);
   readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory();
   protected override void DisposeInternal() => _directory.Delete(recursive: true);

   [XF] public async Task a_restoration_timeout_reports_what_was_being_restored_and_both_threads_stacks()
   {
      var failure = await InterruptOrTimeOutTheRestoration(interrupt: false);
      Assert.IsAssignableFrom<TakeLockTimeoutException>(failure);
      failure.Message.Must().Contain("restoring the caller's lock levels after a cancelled condition wait");
      failure.Message.Must().Contain(nameof(HoldTheMutexUntilRestorationFails));
      failure.StackTrace.Must().NotBeNull().Contain(nameof(WaitWithTwoOuterLocks));
   }

   [XF] public async Task an_interrupted_restoration_leaves_scopes_that_can_unwind_and_preserves_a_new_acquisition()
   {
      Assert.IsType<ThreadInterruptedException>(await InterruptOrTimeOutTheRestoration(interrupt: true));
   }

   readonly IThreadGate _enteredCondition = IThreadGate.NewOpen(Patience);
   readonly IThreadGate _leavingWait = IThreadGate.NewClosed(Patience);
   readonly IThreadGate _outerScopesUnwound = IThreadGate.NewClosed(Patience);
   Thread _waiter = null!;

   async Task<Exception> InterruptOrTimeOutTheRestoration(bool interrupt)
   {
      using var mutex = IAwaitableMutex.Local(_directory.Name, _directory);
      using var probe = IMutex.Local(_directory.Name);
      using var cancellation = new CancellationTokenSource();
      var restorationTimeout = interrupt ? LockTimeout.Seconds(10) : LockTimeout.Milliseconds(300);
      var waitingThread = TaskCE.RunOnDedicatedThreadAsync(() => WaitWithTwoOuterLocks(mutex, restorationTimeout, cancellation.Token));
      try
      {
         HoldTheMutexUntilRestorationFails(mutex, cancellation, interrupt);
         _leavingWait.Open();
         await _outerScopesUnwound.AwaitQueueLengthEqualToAsync(1);
         //Both old scopes unwound while the same thread held a fresh acquisition of this same mutex.
         using(var unexpected = probe.TryTakeLock(LockTimeout.Zero)) unexpected.Must().BeNull();
      }
      finally
      {
         await cancellation.CancelAsync();
         _leavingWait.Open();
         _outerScopesUnwound.Open();
         await waitingThread;
      }

      using var afterRelease = probe.TryTakeLock(LockTimeout.Zero);
      afterRelease.Must().NotBeNull();
      return await waitingThread;
   }

   void HoldTheMutexUntilRestorationFails(IAwaitableMutex mutex, CancellationTokenSource cancellation, bool interrupt)
   {
      _enteredCondition.AwaitPassedThroughCountEqualTo(1);
      using(mutex.TakeReadLock())
      {
         var beforeRestoration = mutex.ContentionCount;
         cancellation.Cancel();
         if(interrupt)
         {
            SpinWait.SpinUntil(() => mutex.ContentionCount > beforeRestoration, Patience).Must().BeTrue();
            _waiter.Interrupt();
         }
         _leavingWait.AwaitQueueLengthEqualTo(1);
      }
   }

   Exception WaitWithTwoOuterLocks(IAwaitableMutex mutex, LockTimeout restorationTimeout, CancellationToken cancellation)
   {
      _waiter = Thread.CurrentThread;
      IReadLock? replacement = null;
      try
      {
         var failure = Record.Exception(() =>
         {
            using(mutex.TakeReadLock())
            using(mutex.TakeUpdateLock())
            {
               try
               {
                  mutex.TryAwait(() =>
                  {
                     _enteredCondition.AwaitPassThrough();
                     return false;
                  }, cancellation, lockTimeout: restorationTimeout);
               }
               finally
               {
                  _leavingWait.AwaitPassThrough();
                  replacement = mutex.TakeReadLock();
               }
            }
         });
         _outerScopesUnwound.AwaitPassThrough(CancellationToken.None);
         return Assert.IsAssignableFrom<Exception>(failure);
      }
      finally { replacement?.Dispose(); }
   }
}
