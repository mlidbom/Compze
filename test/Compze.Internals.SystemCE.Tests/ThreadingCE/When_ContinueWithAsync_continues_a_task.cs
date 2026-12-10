using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Threading;
using Compze.Threading.Tasks;
using static Compze.Must.MustActions;

namespace Compze.Internals.SystemCE.Tests.ThreadingCE;

///<summary><see cref="TaskCE.ContinueWithAsync"/>: runs a continuation once a task has finished, on a thread-pool thread, never on the<br/>
/// calling thread.</summary>
public class When_ContinueWithAsync_continues_a_task
{
   static readonly InvalidOperationException TheFailure = new();

   [XF] public async Task the_continuation_is_given_the_finished_task()
   {
      var finished = Task.FromException(TheFailure);
      var idOfTheTaskGiven = 0;
      await finished.ContinueWithAsync(it => idOfTheTaskGiven = it.Id);
      idOfTheTaskGiven.Must().Be(finished.Id);
   }

   [XF] public async Task the_continuation_runs_once_the_task_has_finished()
   {
      var finishing = new TaskCompletionSource();
      var continued = finishing.Task.ContinueWithAsync(_ => {});
      (await continued.TryWaitAsync(WaitTimeout.Milliseconds(50))).Must().BeFalse();
      finishing.SetResult();
      await continued;
   }

   [XF] public async Task the_continuation_runs_on_a_thread_pool_thread()
   {
      var onAThreadPoolThread = false;
      await Task.CompletedTask.ContinueWithAsync(_ => onAThreadPoolThread = Thread.CurrentThread.IsThreadPoolThread);
      onAThreadPoolThread.Must().BeTrue();
   }

   [XF] public async Task the_task_it_returns_fails_with_the_exception_the_continuation_throws() =>
      (await InvokingAsync(() => Task.CompletedTask.ContinueWithAsync(_ => throw TheFailure)).Must().ThrowAsync<InvalidOperationException>()).Which.Must().Be(TheFailure);

   ///<summary>The wait in which the BCL's <see cref="Task.ContinueWith(Action{Task}, TaskScheduler)"/> runs the continuation on the waiting<br/>
   /// thread, about 3 times in 4. Repeated, so that a continuation run inline even now and then fails it.</summary>
   [XF] public async Task when_a_thread_pool_thread_continues_a_finished_task_and_at_once_waits_for_it_synchronously_the_continuation_never_runs_on_the_waiting_thread()
   {
      var runsOnTheWaitingThread = 0;
      for(var repetition = 0; repetition < 50; repetition++)
      {
         if(await Task.RunOnThreadPoolAsync(ContinuationRanOnTheWaitingThread)) runsOnTheWaitingThread++;
      }
      runsOnTheWaitingThread.Must().Be(0);
   }

   static bool ContinuationRanOnTheWaitingThread()
   {
      var continuedOn = 0;
#pragma warning disable VSTHRD002 // Waiting synchronously, as a thread-pool thread, is the case this specifies.
      Task.CompletedTask.ContinueWithAsync(_ => continuedOn = Environment.CurrentManagedThreadId).Wait();
#pragma warning restore VSTHRD002
      return continuedOn == Environment.CurrentManagedThreadId;
   }
}
