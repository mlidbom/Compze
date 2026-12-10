using Compze.Threading.Tasks;

namespace Compze.Internals.SystemCE.ThreadingCE.TasksCE;

public static partial class TaskCE
{
   ///<summary>Runs <paramref name="continuation"/> once this task has finished, given the task, on a thread-pool thread: never on the calling<br/>
   /// thread, nor on the thread that finished the task, however the task it returns is waited for. That task completes when the<br/>
   /// continuation has run, failing with what it throws.</summary>
   ///<remarks>The BCL's <see cref="Task.ContinueWith(Action{Task}, TaskScheduler)"/> doesn't promise that: when a thread-pool thread calls it<br/>
   /// on a finished task and at once waits synchronously for the task it returns, by <see cref="Task.Wait()"/>, the wait runs the<br/>
   /// continuation on the waiting thread, by task inlining, about 3 times in 4 (2026-12-10). Without a scheduler it also runs on<br/>
   /// <see cref="TaskScheduler.Current"/>, which may be one that runs work on the calling thread, such as a UI's.<br/>
   /// The continuation runs as a work item of its own, through Compze.Threading's <c>Task.RunOnThreadPoolAsync</c>, and the task returned<br/>
   /// has no work of its own, so no wait has anything to run inline.</remarks>
   public static Task ContinueWithAsync(this Task @this, Action<Task> continuation)
   {
      //review-naming: ContinueWithAsync, was ContinueWithCE: VSTHRD200 asks a method that returns a task to end in Async, and
      //   "with, asynchronously" is what it guarantees of the continuation (state-store-in-tables, 2026-11-24).
      return @this.ContinueWith(finished => Task.RunOnThreadPoolAsync(() => continuation(finished)),
                                CancellationToken.None,
                                TaskContinuationOptions.ExecuteSynchronously,
                                TaskScheduler.Default)
                  .Unwrap();
   }
}
