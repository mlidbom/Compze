using Compze.Must;
using Compze.Threading.Tasks;
using Compze.xUnitBDD;

namespace Compze.Threading.Specifications.ConfigureAwaitCE_;

///<summary>An await through <see cref="ConfigureAwaitCE"/>'s caf, of a task that a thread-pool thread completes after the await has<br/>
/// suspended: the code after the await runs inline on the completing thread, as with <c>ConfigureAwait(false)</c>, so that caf costs<br/>
/// such an await no hop to another thread.</summary>
///<remarks>The task's <see cref="TaskCompletionSource"/> runs continuations synchronously, as it does by default.</remarks>
public class When_caf_awaits_a_task_that_a_thread_pool_thread_completes
{
   int? _threadThatRanTheCodeAfterTheAwait;

   [XF] public async Task the_code_after_the_await_has_run_on_the_completing_thread_when_the_completion_returns() =>
      (await Task.Run(AwaitATaskAndCompleteIt)).Must().Satisfy(it => it.ThreadThatHadRunTheCodeAfterTheAwait == it.CompletingThread);

   ThreadsWhenTheCompletionReturned AwaitATaskAndCompleteIt()
   {
      var completion = new TaskCompletionSource();
      _ = RecordTheThreadAfterAwaitingAsync(completion.Task);
      completion.SetResult();
      return new ThreadsWhenTheCompletionReturned(_threadThatRanTheCodeAfterTheAwait, Environment.CurrentManagedThreadId);
   }

   async Task RecordTheThreadAfterAwaitingAsync(Task task)
   {
      await task.caf();
      _threadThatRanTheCodeAfterTheAwait = Environment.CurrentManagedThreadId;
   }

   ///<summary>The managed thread ids, when the completion of the awaited task returned, of the thread that had run the code after the<br/>
   /// await, if any had, and of the thread that completed the task.</summary>
   sealed class ThreadsWhenTheCompletionReturned
   {
      internal ThreadsWhenTheCompletionReturned(int? threadThatHadRunTheCodeAfterTheAwait, int completingThread)
      {
         ThreadThatHadRunTheCodeAfterTheAwait = threadThatHadRunTheCodeAfterTheAwait;
         CompletingThread = completingThread;
      }

      public int? ThreadThatHadRunTheCodeAfterTheAwait { get; }
      public int CompletingThread { get; }
   }
}
