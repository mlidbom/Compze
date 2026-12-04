using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Must;
using Compze.Tests.Infrastructure;
using Compze.Threading.Interprocess;
using Compze.Threading.Testing;
using Xunit;

namespace Compze.Threading.Specifications.IAwaitableCriticalSection_;

public class When_a_synchronous_mutex_condition_wait_is_cancelled : UniversalTestBase
{
   static readonly WaitTimeout Patience = WaitTimeout.Seconds(10);
   readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory();
   protected override void DisposeInternal() => _directory.Delete(recursive: true);

   public enum CancellationPoint { BeforeTheCall, TakingTheFirstLock, EvaluatingTheCondition, WaitingForASignal, ReacquiringAfterASignal, ReacquiringAfterTheWaitExpires }

   [Theory]
   [InlineData(CancellationPoint.BeforeTheCall)]
   [InlineData(CancellationPoint.TakingTheFirstLock)]
   [InlineData(CancellationPoint.EvaluatingTheCondition)]
   [InlineData(CancellationPoint.WaitingForASignal)]
   [InlineData(CancellationPoint.ReacquiringAfterASignal)]
   [InlineData(CancellationPoint.ReacquiringAfterTheWaitExpires)]
   public Task a_caller_without_a_lock_leaves_while_the_holder_keeps_its_lock_and_owns_no_lock_on_return(CancellationPoint point) =>
      CancelAndInspectTheCallersLocks(point, callerLockLevels: 0);

   [Theory]
   [InlineData(CancellationPoint.BeforeTheCall)]
   [InlineData(CancellationPoint.EvaluatingTheCondition)]
   [InlineData(CancellationPoint.WaitingForASignal)]
   [InlineData(CancellationPoint.ReacquiringAfterASignal)]
   [InlineData(CancellationPoint.ReacquiringAfterTheWaitExpires)]
   public Task a_caller_with_two_outer_locks_still_owns_exactly_those_two_locks(CancellationPoint point) =>
      CancelAndInspectTheCallersLocks(point, callerLockLevels: 2);

   async Task CancelAndInspectTheCallersLocks(CancellationPoint point, int callerLockLevels)
   {
      using var mutex = IAwaitableMutex.Local(_directory.Name, _directory);
      using var holder = IAwaitableMutex.Local(_directory.Name, _directory);
      using var ownershipProbe = IMutex.Local(_directory.Name);
      using var cancellation = new CancellationTokenSource();
      var enter = IThreadGate.NewClosed(Patience);
      var conditionEvaluated = IThreadGate.NewOpen(Patience);
      var inspectOwnership = IThreadGate.NewClosed(Patience);
      var waitTimeout = point == CancellationPoint.ReacquiringAfterTheWaitExpires ? WaitTimeout.Seconds(2) : WaitTimeout.Infinite;
      var waitingThread = TaskCE.RunOnDedicatedThreadAsync(() => EnterWithOuterLocks(callerLockLevels));
      try
      {
         OrderTheCancellation();
         for(var levelsHeld = callerLockLevels; levelsHeld >= 0; levelsHeld--)
         {
            await inspectOwnership.AwaitQueueLengthEqualToAsync(1);
            using(var acquired = ownershipProbe.TryTakeLock(LockTimeout.Zero))
               (acquired != null).Must().Be(levelsHeld == 0);
            await inspectOwnership.AwaitLetOneThreadPassThroughAsync();
         }
      }
      finally
      {
         enter.Open();
         await cancellation.CancelAsync();
         inspectOwnership.Open();
         await waitingThread;
      }

      void EnterWithOuterLocks(int levelsStillToTake)
      {
         if(levelsStillToTake == 0)
         {
            enter.AwaitPassThrough();
            var failure = Assert.ThrowsAny<OperationCanceledException>(() => mutex.TryAwait(Condition, cancellation.Token, waitTimeout));
            failure.CancellationToken.Must().Be(cancellation.Token);
         } else
         {
            using(mutex.TakeReadLock()) EnterWithOuterLocks(levelsStillToTake - 1);
         }

         //The caller stays alive while another thread probes ownership, once before each disposal and once after the last.
         inspectOwnership.AwaitPassThrough();
      }

      bool Condition()
      {
         conditionEvaluated.AwaitPassThrough();
         if(point == CancellationPoint.EvaluatingTheCondition) cancellation.Cancel();
         return false;
      }

      void OrderTheCancellation()
      {
         if(point == CancellationPoint.BeforeTheCall) cancellation.Cancel();
         if(point != CancellationPoint.TakingTheFirstLock) enter.Open();
         if(point is CancellationPoint.BeforeTheCall or CancellationPoint.EvaluatingTheCondition) return;
         if(point != CancellationPoint.TakingTheFirstLock) conditionEvaluated.AwaitPassedThroughCountEqualTo(1);

         using(holder.TakeReadLock())
         {
            if(point == CancellationPoint.TakingTheFirstLock) enter.Open();
            //Releasing a nested update signals the waiter while the holder's outer read lock still excludes it.
            if(point == CancellationPoint.ReacquiringAfterASignal)
               using(holder.TakeUpdateLock()) {}

            if(point != CancellationPoint.WaitingForASignal)
               SpinWait.SpinUntil(() => mutex.ContentionCount > 0, Patience).Must().BeTrue();

            cancellation.Cancel();
            if(callerLockLevels == 0) inspectOwnership.AwaitQueueLengthEqualTo(1);
         }
      }
   }
}
