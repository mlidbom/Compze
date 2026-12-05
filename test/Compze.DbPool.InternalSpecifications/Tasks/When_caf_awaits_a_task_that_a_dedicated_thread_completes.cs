using Compze.DbPool._internal.Tasks;
using Compze.Must;
using Compze.xUnitBDD;

namespace Compze.DbPool.InternalSpecifications.Tasks;

///<summary>An await through DbPool's own caf, <see cref="ConfigureAwaitCE"/>, of a task that a dedicated thread, outside the thread pool,<br/>
/// completes after the await has suspended: the code after the await runs on a thread-pool thread. With <c>ConfigureAwait(false)</c> it<br/>
/// would run on the dedicated thread, which may end, and Windows cancels the I/O a thread began when it ends.</summary>
///<remarks>Each specification calls an async method that awaits a task not yet completed, so that the method has suspended, and<br/>
/// registered its continuation, when the call returns. Only then does a dedicated thread complete the task. The task's<br/>
/// <see cref="TaskCompletionSource{TResult}"/> runs continuations synchronously, as it does by default, so that without caf the code after<br/>
/// the await would run on that thread.</remarks>
public class When_caf_awaits_a_task_that_a_dedicated_thread_completes
{
   readonly TaskCompletionSource<int> _completion = new();

   [XF] public async Task after_awaiting_a_Task_the_code_runs_on_a_thread_pool_thread() =>
      (await OnceADedicatedThreadHasCompletedTheTask(IsOnAThreadPoolThreadAfterAwaitingAsync(_completion.Task))).Must().BeTrue();

   [XF] public async Task after_awaiting_a_Task_with_a_result_the_code_runs_on_a_thread_pool_thread() =>
      (await OnceADedicatedThreadHasCompletedTheTask(IsOnAThreadPoolThreadAfterAwaitingAResultAsync(_completion.Task))).Must().BeTrue();

   [XF] public async Task after_awaiting_a_ValueTask_the_code_runs_on_a_thread_pool_thread() =>
      (await OnceADedicatedThreadHasCompletedTheTask(IsOnAThreadPoolThreadAfterAwaitingAsync(new ValueTask(_completion.Task)))).Must().BeTrue();

   [XF] public async Task after_awaiting_a_ValueTask_with_a_result_the_code_runs_on_a_thread_pool_thread() =>
      (await OnceADedicatedThreadHasCompletedTheTask(IsOnAThreadPoolThreadAfterAwaitingAResultAsync(new ValueTask<int>(_completion.Task)))).Must().BeTrue();

#pragma warning disable CA2000 // The await using in IsOnAThreadPoolThreadAfterDisposingAsync disposes it: CA2000 doesn't follow it there, nor through caf.
   [XF] public async Task after_the_disposal_of_an_await_using_the_code_runs_on_a_thread_pool_thread() =>
      (await OnceADedicatedThreadHasCompletedTheTask(IsOnAThreadPoolThreadAfterDisposingAsync(new AsyncDisposableWhoseDisposalIsTheTask(_completion.Task)))).Must().BeTrue();
#pragma warning restore CA2000

   async Task<bool> OnceADedicatedThreadHasCompletedTheTask(Task<bool> awaitingTheTask)
   {
      var dedicatedThread = new Thread(() => _completion.SetResult(42));
      dedicatedThread.Start();
      dedicatedThread.Join();
      return await awaitingTheTask;
   }

   static async Task<bool> IsOnAThreadPoolThreadAfterAwaitingAsync(Task task)
   {
      await task.caf();
      return Thread.CurrentThread.IsThreadPoolThread;
   }

   static async Task<bool> IsOnAThreadPoolThreadAfterAwaitingAResultAsync(Task<int> task)
   {
      await task.caf();
      return Thread.CurrentThread.IsThreadPoolThread;
   }

   static async Task<bool> IsOnAThreadPoolThreadAfterAwaitingAsync(ValueTask valueTask)
   {
      await valueTask.caf();
      return Thread.CurrentThread.IsThreadPoolThread;
   }

   static async Task<bool> IsOnAThreadPoolThreadAfterAwaitingAResultAsync(ValueTask<int> valueTask)
   {
      await valueTask.caf();
      return Thread.CurrentThread.IsThreadPoolThread;
   }

   static async Task<bool> IsOnAThreadPoolThreadAfterDisposingAsync(IAsyncDisposable disposable)
   {
      await using(disposable.caf()) {}
      return Thread.CurrentThread.IsThreadPoolThread;
   }

   sealed class AsyncDisposableWhoseDisposalIsTheTask : IAsyncDisposable
   {
      readonly Task _disposal;
      internal AsyncDisposableWhoseDisposalIsTheTask(Task disposal) => _disposal = disposal;
      public ValueTask DisposeAsync() => new(_disposal);
   }
}
