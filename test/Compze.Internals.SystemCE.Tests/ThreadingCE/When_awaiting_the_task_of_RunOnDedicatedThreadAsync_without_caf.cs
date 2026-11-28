using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Threading;
using Compze.Threading.Testing;

namespace Compze.Internals.SystemCE.Tests.ThreadingCE;

///<summary>The task of <see cref="TaskCE.RunOnDedicatedThreadAsync(Action)"/>, awaited through the BCL's <c>ConfigureAwait(false)</c><br/>
/// rather than caf, as code outside Compze may: the code after the await runs on a thread-pool thread, not on the dedicated thread,<br/>
/// which ends once its work is done, and Windows cancels the I/O a thread began when it ends.</summary>
///<remarks>The work waits at a gate that opens only once the awaiting method has suspended, so that the dedicated thread completes the<br/>
/// task after the await has registered its continuation.</remarks>
public class When_awaiting_the_task_of_RunOnDedicatedThreadAsync_without_caf
{
   readonly IThreadGate _workGate = IThreadGate.NewClosed(WaitTimeout.Seconds(30), "work");

   [XF] public async Task the_code_after_the_await_runs_on_a_thread_pool_thread() =>
      (await OnceTheWorkIsLetThrough(IsOnAThreadPoolThreadAfterAwaitingAsync(TaskCE.RunOnDedicatedThreadAsync(_workGate.AwaitPassThrough)))).Must().BeTrue();

   async Task<bool> OnceTheWorkIsLetThrough(Task<bool> awaitingTheWork)
   {
      _workGate.Open();
      return await awaitingTheWork;
   }

   static async Task<bool> IsOnAThreadPoolThreadAfterAwaitingAsync(Task task)
   {
      await task.ConfigureAwait(false);
      return Thread.CurrentThread.IsThreadPoolThread;
   }
}
