using Compze.DbPool._internal.Tasks;
using Compze.Must;
using Compze.xUnitBDD;

namespace Compze.DbPool.InternalSpecifications.Tasks;

///<summary>An await through DbPool's own caf, <see cref="ConfigureAwaitCE"/>, of a task already completed: the code after the await goes on<br/>
/// synchronously, on the thread the await is on, with no hop to the thread pool.</summary>
///<remarks>Each specification awaits on a dedicated thread, outside the thread pool, so that a hop to the thread pool would show.</remarks>
public class When_caf_awaits_a_task_already_completed
{
   [XF] public async Task after_awaiting_a_Task_the_code_runs_on_the_thread_the_await_is_on() =>
      (await OnADedicatedThread(() => RunsOnTheThreadTheAwaitIsOnAfterAwaitingAsync(Task.CompletedTask))).Must().BeTrue();

   [XF] public async Task after_awaiting_a_Task_with_a_result_the_code_runs_on_the_thread_the_await_is_on() =>
      (await OnADedicatedThread(() => RunsOnTheThreadTheAwaitIsOnAfterAwaitingAResultAsync(Task.FromResult(42)))).Must().BeTrue();

   [XF] public async Task after_awaiting_a_ValueTask_the_code_runs_on_the_thread_the_await_is_on() =>
      (await OnADedicatedThread(() => RunsOnTheThreadTheAwaitIsOnAfterAwaitingAsync(ValueTask.CompletedTask))).Must().BeTrue();

   [XF] public async Task after_awaiting_a_ValueTask_with_a_result_the_code_runs_on_the_thread_the_await_is_on() =>
      (await OnADedicatedThread(() => RunsOnTheThreadTheAwaitIsOnAfterAwaitingAResultAsync(ValueTask.FromResult(42)))).Must().BeTrue();

#pragma warning disable CA2000 // The await using in RunsOnTheThreadTheAwaitIsOnAfterDisposingAsync disposes it: CA2000 doesn't follow it there, nor through caf.
   [XF] public async Task after_the_disposal_of_an_await_using_the_code_runs_on_the_thread_the_await_is_on() =>
      (await OnADedicatedThread(() => RunsOnTheThreadTheAwaitIsOnAfterDisposingAsync(new AsyncDisposableDisposedAlready()))).Must().BeTrue();
#pragma warning restore CA2000

   ///<summary>Starts <paramref name="awaiting"/> on a dedicated thread, and returns what it returned once the thread has ended: an async<br/>
   /// method that awaits only completed tasks has completed by then.</summary>
   static async Task<bool> OnADedicatedThread(Func<Task<bool>> awaiting)
   {
      Task<bool> started = null!;
      var dedicatedThread = new Thread(() => started = awaiting());
      dedicatedThread.Start();
      dedicatedThread.Join();
      return await started;
   }

   static async Task<bool> RunsOnTheThreadTheAwaitIsOnAfterAwaitingAsync(Task task)
   {
      var threadTheAwaitIsOn = Environment.CurrentManagedThreadId;
      await task.caf();
      return Environment.CurrentManagedThreadId == threadTheAwaitIsOn;
   }

   static async Task<bool> RunsOnTheThreadTheAwaitIsOnAfterAwaitingAResultAsync(Task<int> task)
   {
      var threadTheAwaitIsOn = Environment.CurrentManagedThreadId;
      await task.caf();
      return Environment.CurrentManagedThreadId == threadTheAwaitIsOn;
   }

   static async Task<bool> RunsOnTheThreadTheAwaitIsOnAfterAwaitingAsync(ValueTask valueTask)
   {
      var threadTheAwaitIsOn = Environment.CurrentManagedThreadId;
      await valueTask.caf();
      return Environment.CurrentManagedThreadId == threadTheAwaitIsOn;
   }

   static async Task<bool> RunsOnTheThreadTheAwaitIsOnAfterAwaitingAResultAsync(ValueTask<int> valueTask)
   {
      var threadTheAwaitIsOn = Environment.CurrentManagedThreadId;
      await valueTask.caf();
      return Environment.CurrentManagedThreadId == threadTheAwaitIsOn;
   }

   static async Task<bool> RunsOnTheThreadTheAwaitIsOnAfterDisposingAsync(IAsyncDisposable disposable)
   {
      var threadTheAwaitIsOn = Environment.CurrentManagedThreadId;
      await using(disposable.caf()) {}
      return Environment.CurrentManagedThreadId == threadTheAwaitIsOn;
   }

   sealed class AsyncDisposableDisposedAlready : IAsyncDisposable
   {
      public ValueTask DisposeAsync() => ValueTask.CompletedTask;
   }
}
