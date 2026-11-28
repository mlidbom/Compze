using System.Collections.Concurrent;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Must;
using Compze.Tests.Infrastructure;
using Compze.Threading.Specifications.IAwaitableCriticalSection_.Infrastructure;
using Compze.Threading.Specifications.TestInfrastructure;
using Xunit;

namespace Compze.Threading.Specifications.IAwaitableCriticalSection_.Async_condition_waits;

///<summary>A thread outside the thread pool cancels an async condition wait while it waits. Cancelling runs the callbacks registered<br/>
/// with the token on the cancelling thread, inside <see cref="CancellationTokenSource.Cancel()"/>, and with them the continuation of an<br/>
/// await that the cancellation completes. The wait must go on on the thread pool, not on that thread, whose owner never meant to take<br/>
/// the lock nor to evaluate the condition.</summary>
[Collection(nameof(NonParallelCollection))]
public class When_a_thread_outside_the_thread_pool_cancels_a_wait : AsyncConditionWaitSpecification
{
   readonly CancellationTokenSource _cancellation = new();
   readonly ConcurrentQueue<int> _idsOfTheThreadsTheConditionWasEvaluatedOn = new();
   readonly Task<bool> _awaitingTheWait;
   int _idOfTheCancellingThread;

   public When_a_thread_outside_the_thread_pool_cancels_a_wait() =>
      _awaitingTheWait = IsOnAThreadPoolThreadAfterAwaitingAsync(CriticalSection.TryUpdateWhenAsync(ConditionThatNeverHolds, () => {}, _cancellation.Token));

   protected override async Task InitializeAsyncInternal()
   {
      await base.InitializeAsyncInternal();
      await TaskCE.RunOnDedicatedThreadAsync(CancelTheWait);
      await _awaitingTheWait.AwaitCompletionWithinAsync(Patience);
   }

   protected override async Task DisposeAsyncInternal()
   {
      _cancellation.Dispose();
      await base.DisposeAsyncInternal();
   }

   [IAwaitableCriticalSectionMatrix] public void the_condition_is_never_evaluated_on_the_cancelling_thread() =>
      _idsOfTheThreadsTheConditionWasEvaluatedOn.Where(it => it == _idOfTheCancellingThread).Must().BeEmpty();

   [IAwaitableCriticalSectionMatrix] public async Task the_code_after_awaiting_the_wait_through_ConfigureAwait_false_runs_on_a_thread_pool_thread() =>
      (await _awaitingTheWait).Must().BeTrue();

   void CancelTheWait()
   {
      _idOfTheCancellingThread = Environment.CurrentManagedThreadId;
      _cancellation.Cancel();
   }

   bool ConditionThatNeverHolds()
   {
      _idsOfTheThreadsTheConditionWasEvaluatedOn.Enqueue(Environment.CurrentManagedThreadId);
      return false;
   }

   static async Task<bool> IsOnAThreadPoolThreadAfterAwaitingAsync(Task<bool> wait)
   {
      try
      {
         await wait.ConfigureAwait(false);
      }
      catch(OperationCanceledException) {}

      return Thread.CurrentThread.IsThreadPoolThread;
   }
}
