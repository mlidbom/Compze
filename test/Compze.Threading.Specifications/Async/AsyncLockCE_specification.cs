using System.Runtime.CompilerServices;
using Compze.Tests.Infrastructure;
using Compze.Internals.SystemCE;
using Compze.Threading.Testing;
using Compze.Internals.SystemCE.ThreadingCE.Async;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Must;

using Compze.Threading.Specifications.TestInfrastructure;
using Compze.xUnitBDD;
using Xunit;
using static Compze.Must.MustActions;

namespace Compze.Threading.Specifications.Async;

[Collection(nameof(NonParallelCollection))]
public class AsyncLockCE_specification : UniversalTestBase
{
   public class When_a_waiter_cancels : AsyncLockCE_specification
   {
      [XF] public async Task cancelling_a_waiter_leaves_the_holder_and_the_next_contender_their_turns()
      {
         var asyncLock = IAsyncLockCE.WithDefaultTimeout();
         var release = IThreadGate.NewClosed(WaitTimeout.Seconds(10));
         var holder = asyncLock.LockedAsync(release.AwaitPassThroughAsync);
         await release.AwaitQueueLengthEqualToAsync(1);
         using var cancellation = new CancellationTokenSource();
         var waiter = asyncLock.LockedAsync(() => Task.FromResult(1), cancellation.Token);
         var next = asyncLock.LockedAsync(() => Task.FromResult(2));

         try
         {
            await cancellation.CancelAsync();
            await InvokingAsync(async () => await waiter).Must().ThrowAsync<OperationCanceledException>();
            next.IsCompleted.Must().BeFalse();
         }
         finally
         {
            release.Open();
            await holder;
         }
         (await next).Must().Be(2);
      }
   }

   public class When_calling_LockedAsync_with_Func_Task : AsyncLockCE_specification
   {
      [XF] public async Task it_executes_the_action()
      {
         var asyncLock = IAsyncLockCE.WithDefaultTimeout();
         var executed = false;
         await asyncLock.LockedAsync(async () =>
         {
            await Task.Yield();
            executed = true;
         });
         executed.Must().BeTrue();
      }

      [XF] public async Task it_blocks_concurrent_calls()
      {
         var asyncLock = IAsyncLockCE.WithDefaultTimeout();
         var firstTaskTookLockGate = IThreadGate.NewClosed(WaitTimeout.Seconds(30), "firstTaskTookLock");
         var secondTaskTookLockGate = IThreadGate.NewOpen(WaitTimeout.Seconds(30), "secondTaskTookLock");

         var firstTask = asyncLock.LockedAsync(async () =>
         {
            await Task.Yield();
            await firstTaskTookLockGate.AwaitPassThroughAsync();
         });

         await firstTaskTookLockGate.AwaitQueueLengthEqualToAsync(1);

         var secondTask = asyncLock.LockedAsync(secondTaskTookLockGate.AwaitPassThroughAsync);

         (await secondTaskTookLockGate.TryAwaitPassedThroughCountEqualToAsync(1, WaitTimeout.Milliseconds(10))).Must().Be(false);
         firstTaskTookLockGate.Open();
         (await secondTaskTookLockGate.TryAwaitPassedThroughCountEqualToAsync(1, WaitTimeout.Seconds(5))).Must().Be(true);

         await Task.WhenAll(firstTask, secondTask);
      }

      [XF] public async Task it_allows_reentrant_calls_from_same_async_context()
      {
         var asyncLock = IAsyncLockCE.WithDefaultTimeout();

         await asyncLock.LockedAsync(async () =>
         {
            await asyncLock.LockedAsync(async () => await Task.Yield());
         });
      }
   }

   public class When_calling_LockedAsync_with_Func_Task_TReturn : AsyncLockCE_specification
   {
      [XF] public async Task it_returns_the_result()
      {
         var asyncLock = IAsyncLockCE.WithDefaultTimeout();
         (await asyncLock.LockedAsync(async () =>
               {
                  await Task.Yield();
                  return 42;
               })).Must().Be(42);
      }

      [XF] public async Task it_blocks_concurrent_calls()
      {
         var asyncLock = IAsyncLockCE.WithDefaultTimeout();
         var task1TookLockGate = IThreadGate.NewClosed(WaitTimeout.Seconds(30), "task1TookLockGate");
         var task2TookLockGate = IThreadGate.NewOpen(WaitTimeout.Seconds(30), "task2TookLockGate");

         var task1 = asyncLock.LockedAsync(async () =>
         {
            await Task.Yield();
            await task1TookLockGate.AwaitPassThroughAsync();
            return 1;
         });

         await task1TookLockGate.AwaitQueueLengthEqualToAsync(1);

         var task2 = asyncLock.LockedAsync(async () =>
         {
            await task2TookLockGate.AwaitPassThroughAsync();
            return 2;
         });

         (await task2TookLockGate.TryAwaitPassedThroughCountEqualToAsync(1, WaitTimeout.Milliseconds(10))).Must().Be(false);
         task1TookLockGate.Open();
         (await task2TookLockGate.TryAwaitPassedThroughCountEqualToAsync(1, WaitTimeout.Seconds(5))).Must().Be(true);

         (await Task.WhenAll(task1, task2)).Must().SequenceEqual([1, 2]);
      }

      [XF] public async Task it_allows_reentrant_calls_from_same_async_context()
      {
         var asyncLock = IAsyncLockCE.WithDefaultTimeout();

         await asyncLock.LockedAsync(async () =>
                                        await asyncLock.LockedAsync(async () => await Task.Yield())); //Not hanging is success
      }
   }

   public class When_calling_Locked_with_Action : AsyncLockCE_specification
   {
      [XF] public void it_executes_the_action()
      {
         var asyncLock = IAsyncLockCE.WithDefaultTimeout();
         var executed = false;
         asyncLock.Locked(() => executed = true);
         executed.Must().BeTrue();
      }

      [XF] public async Task it_blocks_concurrent_calls_from_different_threads()
      {
         var asyncLock = IAsyncLockCE.WithDefaultTimeout();
         var task1TookLockGate = IThreadGate.NewClosed(WaitTimeout.Seconds(30), "task1TookLock");
         var task2TookLockGate = IThreadGate.NewOpen(WaitTimeout.Seconds(30), "task2TookLock");

         var task1 = TaskCE.RunOnDedicatedThreadAsync(() => asyncLock.Locked(task1TookLockGate.AwaitPassThrough));

         await task1TookLockGate.AwaitQueueLengthEqualToAsync(1);

         var task2 = TaskCE.RunOnDedicatedThreadAsync(() => asyncLock.Locked(task2TookLockGate.AwaitPassThrough));

         (await task2TookLockGate.TryAwaitPassedThroughCountEqualToAsync(1, WaitTimeout.Milliseconds(10))).Must().Be(false);
         task1TookLockGate.Open();
         (await task2TookLockGate.TryAwaitPassedThroughCountEqualToAsync(1, WaitTimeout.Seconds(5))).Must().Be(true);

         await Task.WhenAll(task1, task2);
      }

      [XF] public void it_allows_reentrant_calls_from_same_thread()
      {
         var asyncLock = IAsyncLockCE.WithDefaultTimeout();

         asyncLock.Locked(() => asyncLock.Locked(() => {}));
      }

      [XF] public async Task it_allows_reentrant_calls_from_same_async_context()
      {
         var asyncLock = IAsyncLockCE.WithDefaultTimeout();

         await Task.Run(() => asyncLock.Locked(() => Task.Run(() => asyncLock.Locked(() => {}))));
      }

      [XF] public async Task it_allows_reentrant_calls_from_same_async_context_while_blocking_calls_from_same_thread()
      {
         var asyncLock = IAsyncLockCE.WithDefaultTimeout();
         var firstTaskTookLockGate = IThreadGate.NewClosed(WaitTimeout.Seconds(30), "firstTaskTookLock");
         var firstTaskNestedTaskTookLockGate = IThreadGate.NewOpen(WaitTimeout.Seconds(30), "firstTaskNestedTaskTookLock");

         var secondTaskStartedGate = IThreadGate.NewOpen(WaitTimeout.Seconds(30), "secondTaskStarted");
         var secondTaskGotLockGate = IThreadGate.NewOpen(WaitTimeout.Seconds(30), "secondTaskGotLock");
         var nestedTask = Task.CompletedTask;
         var firstTask = TaskCE.RunOnDedicatedThreadAsync(() => asyncLock.Locked(() =>
         {
            firstTaskTookLockGate.AwaitPassThrough();
            nestedTask = Task.Run(() => asyncLock.Locked(firstTaskNestedTaskTookLockGate.AwaitPassThrough));
         }));

         await firstTaskTookLockGate.AwaitQueueLengthEqualToAsync(1);

         var secondTask = TaskCE.RunOnDedicatedThreadAsync(() =>
         {
            secondTaskStartedGate.AwaitPassThrough();
            asyncLock.Locked(() => {});
            secondTaskGotLockGate.AwaitPassThrough();
         });

         await secondTaskStartedGate.AwaitPassedThroughCountEqualToAsync(1);
         (await secondTaskGotLockGate.TryAwaitPassedThroughCountEqualToAsync(1, WaitTimeout.Milliseconds(20))).Must().BeFalse();
         firstTaskTookLockGate.Open();
         await firstTaskNestedTaskTookLockGate.AwaitPassedThroughCountEqualToAsync(1);
         await secondTaskGotLockGate.AwaitPassedThroughCountEqualToAsync(1, timeout: WaitTimeout.Seconds(5));

         await Task.WhenAll(firstTask, secondTask);
         await nestedTask;
      }
   }

   public class When_calling_Locked_with_Func_TReturn : AsyncLockCE_specification
   {
      [XF] public void it_returns_the_result()
      {
         var asyncLock = IAsyncLockCE.WithDefaultTimeout();
         var result = asyncLock.Locked(() => 42);
         result.Must().Be(42);
      }

      [XF] public async Task it_blocks_concurrent_calls_from_different_threads()
      {
         var asyncLock = IAsyncLockCE.WithDefaultTimeout();
         var task1TookLockGate = IThreadGate.NewClosed(WaitTimeout.Seconds(30), "task1TookLock");
         var task2TookLockGate = IThreadGate.NewOpen(WaitTimeout.Seconds(30), "task2TookLock");

         var task1 = TaskCE.RunOnDedicatedThreadAsync(() => asyncLock.Locked(task1TookLockGate.AwaitPassThrough));

         await task1TookLockGate.AwaitQueueLengthEqualToAsync(1);

         var task2 = TaskCE.RunOnDedicatedThreadAsync(() => asyncLock.Locked(task2TookLockGate.AwaitPassThrough));

         (await task2TookLockGate.TryAwaitPassedThroughCountEqualToAsync(1, WaitTimeout.Milliseconds(10))).Must().Be(false);
         task1TookLockGate.Open();
         (await task2TookLockGate.TryAwaitPassedThroughCountEqualToAsync(1, WaitTimeout.Seconds(5))).Must().Be(true);

         await Task.WhenAll(task1, task2);
      }

      [XF] public void it_allows_reentrant_calls_from_same_thread()
      {
         var asyncLock = IAsyncLockCE.WithDefaultTimeout();

         asyncLock.Locked(() => asyncLock.Locked(() => "inner")).Must().Be("inner");
      }
   }

   public class When_mixing_sync_and_async_calls : AsyncLockCE_specification
   {
      [XF] public async Task async_call_can_reenter_sync_call_from_same_context()
      {
         var asyncLock = IAsyncLockCE.WithDefaultTimeout();

         await asyncLock.LockedAsync(async () => //not hanging is success
         {
            asyncLock.Locked(() => {});
            await Task.Yield();
         });
      }

      [XF] public async Task sync_call_can_reenter_async_call_from_same_context()
      {
         var asyncLock = IAsyncLockCE.WithDefaultTimeout();

         // The synchronous wait for the async call is what this specifies, so it blocks a dedicated thread, not one the async call may need to complete on
         await TaskCE.RunOnDedicatedThreadAsync(() => asyncLock.Locked(() =>
         {
            asyncLock.LockedAsync(async () =>
            {
               await Task.Yield();
#pragma warning disable VSTHRD002 // The synchronous wait for the async call is what this specifies, on a thread of its own.
            }).Wait();
#pragma warning restore VSTHRD002
         }));
      }
   }

   public class When_exception_is_thrown : AsyncLockCE_specification
   {
      [XF] public async Task LockedAsync_propagates_exception_and_releases_lock()
      {
         var asyncLock = IAsyncLockCE.WithDefaultTimeout();

         await InvokingAsync(async () => await asyncLock.LockedAsync(async () =>
         {
            await Task.Yield();
            throw new InvalidOperationException("test");
         })).Must().ThrowAsync<InvalidOperationException>();

         await asyncLock.LockedAsync(async () => await Task.Yield());
      }

      [XF] public void Locked_propagates_exception_and_releases_lock()
      {
         var asyncLock = IAsyncLockCE.WithDefaultTimeout();

         Invoking(() => asyncLock.Locked(() => throw new InvalidOperationException("test")))
           .Must()
           .Throw<InvalidOperationException>();

         asyncLock.Locked(() => {});
      }
   }

   public class When_timeout_is_exceeded : AsyncLockCE_specification
   {
      [XF] public async Task LockedAsync_throws_AsyncLockTimeoutException()
      {
         var asyncLock = IAsyncLockCE.New(LockTimeout.Milliseconds(50));
         var firstTaskTookLockGate = IThreadGate.NewClosed(WaitTimeout.Seconds(30), "firstTaskTookLockGate");

         var firstTask = asyncLock.LockedAsync(async () =>
         {
            await Task.Yield();
            await firstTaskTookLockGate.AwaitPassThroughAsync();
         });

         await firstTaskTookLockGate.AwaitQueueLengthEqualToAsync(1);

         await InvokingAsync(async () => await asyncLock.LockedAsync(async () => await Task.Yield()))
              .Must()
              .ThrowAsync<AsyncLockTimeoutException>();

         firstTaskTookLockGate.Open();
         await firstTask;
      }

      [XF] public async Task Locked_throws_AsyncLockTimeoutException()
      {
         var asyncLock = IAsyncLockCE.New(LockTimeout.Milliseconds(50));
         var firstTaskTookLockGate = IThreadGate.NewClosed(WaitTimeout.Seconds(30), "firstTaskTookLockGate");

         var firstTask = TaskCE.RunOnDedicatedThreadAsync(() => asyncLock.Locked(firstTaskTookLockGate.AwaitPassThrough));

         await firstTaskTookLockGate.AwaitQueueLengthEqualToAsync(1);

         Invoking(() => asyncLock.Locked(() => {}))
           .Must()
           .Throw<AsyncLockTimeoutException>();

         firstTaskTookLockGate.Open();
         await firstTask;
      }

      [XF] public async Task timeout_does_not_affect_reentrant_calls()
      {
         var asyncLock = IAsyncLockCE.New(LockTimeout.Milliseconds(50));

         await asyncLock.LockedAsync(async () =>
         {
            await Task.Delay(100.Milliseconds());
            await asyncLock.LockedAsync(async () => await Task.Yield()); // Should not timeout
         });
      }

      [XF] public async Task exception_message_includes_blocking_thread_stack_trace()
      {
         var asyncLock = IAsyncLockCE.New(LockTimeout.Milliseconds(50));
         asyncLock.SetTimeToWaitForStackTrace(WaitTimeout.Seconds(.5));
         var firstTaskTookLockGate = IThreadGate.NewClosed(WaitTimeout.Seconds(30), "firstTaskTookLockGate");

         var firstTask = TaskCE.RunOnDedicatedThreadAsync(() => HoldLockInMethodSoItWillBeInTheCapturedCallStack(asyncLock, firstTaskTookLockGate));

         await firstTaskTookLockGate.AwaitQueueLengthEqualToAsync(1);

         var caughtException = await InvokingAsync(async () => await asyncLock.LockedAsync(async () => await Task.Yield()))
                                    .Must()
                                    .ThrowAsync<AsyncLockTimeoutException>();

         var caughtException2 = await InvokingAsync(async () => await asyncLock.LockedAsync(async () => await Task.Yield()))
                                    .Must()
                                    .ThrowAsync<AsyncLockTimeoutException>();

         firstTaskTookLockGate.Open();
         await firstTask;

         // The stack trace should show our specific method name, proving we captured the blocking thread's user code stack

         Console.WriteLine(caughtException.Which.Message);

         caughtException.Which.Message.Must()
                        .Contain(nameof(HoldLockInMethodSoItWillBeInTheCapturedCallStack))
                        .Contain("Blocking thread lock disposal stack trace");

         caughtException2.Which.Message.Must()
                        .Contain(nameof(HoldLockInMethodSoItWillBeInTheCapturedCallStack))
                        .Contain("Blocking thread lock disposal stack trace");
      }

      [MethodImpl(MethodImplOptions.NoInlining)]
      static void HoldLockInMethodSoItWillBeInTheCapturedCallStack(IAsyncLockCE asyncLock, IThreadGate gate) => asyncLock.Locked(gate.AwaitPassThrough);
   }

   ///<summary>Work started while the lock is held inherits the holder's async flow. While the holder holds the lock, the work
   /// may re-enter it, but once the holder has released it the work is an independent flow, and takes its turn.</summary>
   public class When_work_started_while_the_lock_was_held_takes_the_lock_after_the_holder_released_it : AsyncLockCE_specification
   {
      readonly IAsyncLockCE _asyncLock = IAsyncLockCE.WithDefaultTimeout();
      readonly IThreadGate _theLateWorkMayTakeTheLock = IThreadGate.NewClosed(WaitTimeout.Seconds(30), "theLateWorkMayTakeTheLock");
      readonly IThreadGate _theLateWorkTookTheLock = IThreadGate.NewOpen(WaitTimeout.Seconds(30), "theLateWorkTookTheLock");

      [XF] public async Task started_inside_Locked_it_waits_while_another_flow_holds_the_lock()
      {
         var lateWork = _asyncLock.Locked(StartTheLateWork);
         await TheLateWorkWaitsWhileAnotherFlowHoldsTheLock(lateWork);
      }

      [XF] public async Task started_inside_LockedAsync_it_waits_while_another_flow_holds_the_lock()
      {
         var lateWork = await _asyncLock.LockedAsync(async () =>
         {
            await Task.Yield();
            return StartTheLateWork();
         });
         await TheLateWorkWaitsWhileAnotherFlowHoldsTheLock(lateWork);
      }

      Task StartTheLateWork() => TaskCE.RunOnDedicatedThreadAsync(() =>
      {
         _theLateWorkMayTakeTheLock.AwaitPassThrough();
         _asyncLock.Locked(_theLateWorkTookTheLock.AwaitPassThrough);
      });

      async Task TheLateWorkWaitsWhileAnotherFlowHoldsTheLock(Task lateWork)
      {
         var theOtherHolderReleases = IThreadGate.NewClosed(WaitTimeout.Seconds(30), "theOtherHolderReleases");
         var otherHolder = TaskCE.RunOnDedicatedThreadAsync(() => _asyncLock.Locked(theOtherHolderReleases.AwaitPassThrough));
         await theOtherHolderReleases.AwaitQueueLengthEqualToAsync(1);

         _theLateWorkMayTakeTheLock.Open();
         (await _theLateWorkTookTheLock.TryAwaitPassedThroughCountEqualToAsync(1, WaitTimeout.Milliseconds(200))).Must().BeFalse();

         theOtherHolderReleases.Open();
         (await _theLateWorkTookTheLock.TryAwaitPassedThroughCountEqualToAsync(1, WaitTimeout.Seconds(5))).Must().BeTrue();
         await Task.WhenAll(otherHolder, lateWork);
      }
   }
}
