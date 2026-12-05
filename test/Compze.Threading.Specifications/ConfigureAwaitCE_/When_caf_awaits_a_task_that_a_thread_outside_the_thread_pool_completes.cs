using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Must;
using Compze.Threading.Tasks;
using Compze.xUnitBDD;

namespace Compze.Threading.Specifications.ConfigureAwaitCE_;

///<summary>An await through <see cref="ConfigureAwaitCE"/>'s caf, of a task that a thread outside the thread pool completes after the<br/>
/// await has suspended: the code after the await runs on a thread-pool thread. With <c>ConfigureAwait(false)</c> it would run on the<br/>
/// completing thread, which may end, and Windows cancels the I/O a thread began when it ends.</summary>
///<remarks>Each specification calls an async method that awaits a task not yet completed, so that the method has suspended, and<br/>
/// registered its continuation, when the call returns. Only then does a thread of its own, from<br/>
/// <see cref="TaskCE.RunOnDedicatedThreadAsync(Action)"/>, complete the task. The task's <see cref="TaskCompletionSource{TResult}"/> runs<br/>
/// continuations synchronously, as it does by default, so that without caf the code after the await would run on that thread.</remarks>
public class When_caf_awaits_a_task_that_a_thread_outside_the_thread_pool_completes
{
   readonly TaskCompletionSource<int> _completion = new();

   [XF] public async Task after_awaiting_a_Task_the_code_runs_on_a_thread_pool_thread() =>
      (await OnceAThreadOutsideThePoolHasCompletedTheTask(IsOnAThreadPoolThreadAfterAwaitingAsync(_completion.Task))).Must().BeTrue();

   [XF] public async Task after_awaiting_a_Task_with_a_result_the_code_runs_on_a_thread_pool_thread() =>
      (await OnceAThreadOutsideThePoolHasCompletedTheTask(IsOnAThreadPoolThreadAfterAwaitingAResultAsync(_completion.Task))).Must().BeTrue();

   [XF] public async Task after_awaiting_a_Task_configured_by_ConfigureAwaitOptions_the_code_runs_on_a_thread_pool_thread() =>
      (await OnceAThreadOutsideThePoolHasCompletedTheTask(IsOnAThreadPoolThreadAfterAwaitingSuppressingThrowingAsync(_completion.Task))).Must().BeTrue();

   [XF] public async Task after_awaiting_a_ValueTask_the_code_runs_on_a_thread_pool_thread() =>
      (await OnceAThreadOutsideThePoolHasCompletedTheTask(IsOnAThreadPoolThreadAfterAwaitingAsync(new ValueTask(_completion.Task)))).Must().BeTrue();

   [XF] public async Task after_awaiting_a_ValueTask_with_a_result_the_code_runs_on_a_thread_pool_thread() =>
      (await OnceAThreadOutsideThePoolHasCompletedTheTask(IsOnAThreadPoolThreadAfterAwaitingAResultAsync(new ValueTask<int>(_completion.Task)))).Must().BeTrue();

#pragma warning disable CA2000 // The await using in IsOnAThreadPoolThreadAfterDisposingAsync disposes it: CA2000 doesn't follow it there, nor through caf.
   [XF] public async Task after_the_disposal_of_an_await_using_the_code_runs_on_a_thread_pool_thread() =>
      (await OnceAThreadOutsideThePoolHasCompletedTheTask(IsOnAThreadPoolThreadAfterDisposingAsync(new AsyncDisposableWhoseDisposalIsTheTask(_completion.Task)))).Must().BeTrue();
#pragma warning restore CA2000

   async Task<bool> OnceAThreadOutsideThePoolHasCompletedTheTask(Task<bool> awaitingTheTask)
   {
      await TaskCE.RunOnDedicatedThreadAsync(() => _completion.SetResult(42));
      return await awaitingTheTask;
   }

   static async Task<bool> IsOnAThreadPoolThreadAfterAwaitingAsync(Task task)
   {
      await task.caf();
      return Thread.CurrentThread.IsThreadPoolThread;
   }

   static async Task<bool> IsOnAThreadPoolThreadAfterAwaitingSuppressingThrowingAsync(Task task)
   {
      await task.caf(ConfigureAwaitOptions.SuppressThrowing);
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
