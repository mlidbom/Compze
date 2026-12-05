using System.Diagnostics;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Must;
using Compze.Threading.Exceptions;
using Compze.Threading.Specifications.IAwaitableCriticalSection_.Infrastructure;
using Compze.Threading.Testing;
using Xunit;

namespace Compze.Threading.Specifications.IAwaitableCriticalSection_;

public partial class IAwaitableCriticalSection_Cancellation_specification
{
   public class When_a_synchronous_condition_wait_is_cancelled : IAwaitableCriticalSection_Cancellation_specification
   {
      static readonly WaitTimeout Patience = WaitTimeout.Seconds(10);
      enum CancellationPoint { BeforeTheCall, TakingTheFirstLock, EvaluatingTheCondition, WaitingForASignal, ReacquiringAfterASignal, ReacquiringAfterExpiry }

      public class Without_a_caller_lock : When_a_synchronous_condition_wait_is_cancelled
      {
         [IAwaitableCriticalSectionCancellationMatrix] public Task before_the_call() => InspectOwnershipAfterCancellation(CancellationPoint.BeforeTheCall, callerLockLevels: 0);
         [IAwaitableCriticalSectionCancellationMatrix] public Task during_the_first_lock_acquisition() => InspectOwnershipAfterCancellation(CancellationPoint.TakingTheFirstLock, callerLockLevels: 0);
         [IAwaitableCriticalSectionCancellationMatrix] public Task during_condition_evaluation() => InspectOwnershipAfterCancellation(CancellationPoint.EvaluatingTheCondition, callerLockLevels: 0);
         [IAwaitableCriticalSectionCancellationMatrix] public Task while_waiting_for_an_update() => InspectOwnershipAfterCancellation(CancellationPoint.WaitingForASignal, callerLockLevels: 0);
         [IAwaitableCriticalSectionCancellationMatrix] public Task while_reacquiring_after_an_update() => InspectOwnershipAfterCancellation(CancellationPoint.ReacquiringAfterASignal, callerLockLevels: 0);
         [IAwaitableCriticalSectionCancellationMatrix] public Task while_reacquiring_after_the_wait_expires() => InspectOwnershipAfterCancellation(CancellationPoint.ReacquiringAfterExpiry, callerLockLevels: 0);
         [IAwaitableCriticalSectionCancellationMatrix] public void at_any_moment_as_it_begins_waiting_for_an_update_it_leaves_promptly() => CancelWaitsAtRandomMomentsAsTheyBegin();
      }

      public class With_two_caller_locks : When_a_synchronous_condition_wait_is_cancelled
      {
         [IAwaitableCriticalSectionCancellationMatrix] public Task before_the_call() => InspectOwnershipAfterCancellation(CancellationPoint.BeforeTheCall, callerLockLevels: 2);
         [IAwaitableCriticalSectionCancellationMatrix] public Task during_condition_evaluation() => InspectOwnershipAfterCancellation(CancellationPoint.EvaluatingTheCondition, callerLockLevels: 2);
         [IAwaitableCriticalSectionCancellationMatrix] public Task while_waiting_for_an_update() => InspectOwnershipAfterCancellation(CancellationPoint.WaitingForASignal, callerLockLevels: 2);
         [IAwaitableCriticalSectionCancellationMatrix] public Task while_reacquiring_after_an_update() => InspectOwnershipAfterCancellation(CancellationPoint.ReacquiringAfterASignal, callerLockLevels: 2);
         [IAwaitableCriticalSectionCancellationMatrix] public Task while_reacquiring_after_the_wait_expires() => InspectOwnershipAfterCancellation(CancellationPoint.ReacquiringAfterExpiry, callerLockLevels: 2);
      }

      async Task InspectOwnershipAfterCancellation(CancellationPoint point, int callerLockLevels)
      {
         var criticalSection = _factory.Create(LockTimeout.Seconds(10));
         using var cancellation = _factory.CreateCancellationTrigger();
         var exceptionType = _factory.ExpectedExceptionType;
         var interruptedDuringRestoration = callerLockLevels > 0 && exceptionType == typeof(ThreadInterruptedException)
                                        && point is CancellationPoint.ReacquiringAfterASignal or CancellationPoint.ReacquiringAfterExpiry;
         var enter = IThreadGate.NewClosed(Patience);
         var conditionEvaluated = IThreadGate.NewOpen(Patience);
         var inspectOwnership = IThreadGate.NewClosed(Patience);
         var waitTimeout = point == CancellationPoint.ReacquiringAfterExpiry ? WaitTimeout.Seconds(2) : WaitTimeout.Seconds(30);
         Thread waiter = null!;
         var waiting = TaskCE.RunOnDedicatedThreadAsync(() => EnterWithOuterLocks(callerLockLevels));
         try
         {
            OrderTheCancellation();
            for(var outstandingScopes = callerLockLevels; outstandingScopes >= 0; outstandingScopes--)
            {
               await inspectOwnership.AwaitQueueLengthEqualToAsync(1);
               AssertCanTakeReadLock(criticalSection, expected: interruptedDuringRestoration || outstandingScopes == 0);
               await inspectOwnership.AwaitLetOneThreadPassThroughAsync();
            }
         }
         finally
         {
            enter.Open();
            inspectOwnership.Open();
            await waiting;
         }

         void EnterWithOuterLocks(int levelsStillToTake)
         {
            if(levelsStillToTake == 0)
            {
               waiter = Thread.CurrentThread;
               enter.AwaitPassThrough();
               if(point == CancellationPoint.BeforeTheCall) cancellation.Cancel(waiter);
               var failure = Record.Exception(() => criticalSection.TryAwait(Condition, cancellation.Token, waitTimeout));
               Assert.IsType(exceptionType, failure);
               if(failure is OperationCanceledException cancelled) cancelled.CancellationToken.Must().Be(cancellation.Token);
            } else
            {
               using(criticalSection.TakeReadLock()) EnterWithOuterLocks(levelsStillToTake - 1);
            }

            inspectOwnership.AwaitPassThrough();
         }

         bool Condition()
         {
            if(point == CancellationPoint.EvaluatingTheCondition) cancellation.Cancel(waiter);
            else if(point != CancellationPoint.BeforeTheCall) conditionEvaluated.AwaitPassThrough();
            return false;
         }

         void OrderTheCancellation()
         {
            if(point != CancellationPoint.TakingTheFirstLock) enter.Open();
            if(point is CancellationPoint.BeforeTheCall or CancellationPoint.EvaluatingTheCondition) return;
            if(point != CancellationPoint.TakingTheFirstLock) conditionEvaluated.AwaitPassedThroughCountEqualTo(1);

            using(criticalSection.TakeReadLock())
            {
               var beforeReacquisition = criticalSection.ContentionCount;
               if(point == CancellationPoint.TakingTheFirstLock) enter.Open();
               if(point == CancellationPoint.ReacquiringAfterASignal)
                  using(criticalSection.TakeUpdateLock()) {}

               if(point != CancellationPoint.WaitingForASignal)
                  SpinWait.SpinUntil(() => criticalSection.ContentionCount > beforeReacquisition, Patience).Must().BeTrue();

               cancellation.Cancel(waiter);
               if(callerLockLevels == 0 || interruptedDuringRestoration) inspectOwnership.AwaitQueueLengthEqualTo(1);
            }
         }
      }

      static readonly TimeSpan RaceDuration = TimeSpan.FromSeconds(1);
      static readonly TimeSpan LatestCancellation = TimeSpan.FromMicroseconds(100);
      static readonly TimeSpan Promptly = TimeSpan.FromSeconds(2);

      ///<summary>For <see cref="RaceDuration"/>, cancels one synchronous condition wait after another, each at a random moment of its first<br/>
      /// <see cref="LatestCancellation"/>. Those moments include the ones in which a wait releases the lock and begins to wait for an update.<br/>
      /// A wait that missed its cancellation would wait on until its wait timeout expired, long after <see cref="Promptly"/>.</summary>
      void CancelWaitsAtRandomMomentsAsTheyBegin()
      {
         var criticalSection = _factory.Create(LockTimeout.Seconds(10));
         var racing = Stopwatch.StartNew();
         var racesRun = 0;
         string? waitThatMissedItsCancellation = null;
         while(racing.Elapsed < RaceDuration && waitThatMissedItsCancellation == null)
         {
            racesRun++;
            var cancellationDelay = TimeSpan.FromTicks(Random.Shared.NextInt64(LatestCancellation.Ticks));
            if(!LeftPromptlyWhenCancelledAfter(cancellationDelay))
               waitThatMissedItsCancellation = $"Race {racesRun}: cancelled {cancellationDelay.TotalMicroseconds:F0} µs after the wait began";
         }

         new { racesRun, waitThatMissedItsCancellation }.Must().Satisfy(it => it.waitThatMissedItsCancellation == null);

         bool LeftPromptlyWhenCancelledAfter(TimeSpan cancellationDelay)
         {
            using var cancellation = _factory.CreateCancellationTrigger();
            Exception? failure = null;
            long waitBegan = 0;
            var waiter = new Thread(() =>
            {
               Volatile.Write(ref waitBegan, Stopwatch.GetTimestamp());
               failure = Record.Exception(() => criticalSection.TryAwait(() => false, cancellation.Token, WaitTimeout.Seconds(10)));
            }) { IsBackground = true };
            waiter.Start();
            while(Volatile.Read(ref waitBegan) == 0) Thread.SpinWait(1);
            while(Stopwatch.GetElapsedTime(Volatile.Read(ref waitBegan)) < cancellationDelay) Thread.SpinWait(1);
            cancellation.Cancel(waiter);
            var leftPromptly = waiter.Join(Promptly);
            waiter.Join();
            Assert.IsType(_factory.ExpectedExceptionType, failure);
            return leftPromptly;
         }
      }
   }

   static void AssertCanTakeReadLock(IAwaitableCriticalSection criticalSection, bool expected)
   {
      bool acquired;
      try
      {
         using var probe = criticalSection.TakeReadLock(timeout: LockTimeout.Zero);
         acquired = true;
      }
      catch(TakeLockTimeoutException) { acquired = false; }
      acquired.Must().Be(expected);
   }
}
