using Compze.Must;
using Compze.Threading.Tasks;
using Compze.xUnitBDD;

using static Compze.Must.MustActions;

namespace Compze.Threading.Specifications.ConfigureAwaitCE_;

///<summary>An await through <see cref="ConfigureAwaitCE"/>'s caf, configured by <see cref="ConfigureAwaitOptions"/> as the BCL's<br/>
/// <see cref="Task.ConfigureAwait(ConfigureAwaitOptions)"/> configures one.</summary>
public class When_caf_awaits_a_task_configured_by_ConfigureAwaitOptions
{
   [XF] public async Task with_SuppressThrowing_a_task_that_fails_after_the_await_suspended_ends_the_await_without_throwing()
   {
      var completion = new TaskCompletionSource();
      var awaitingTheTask = AwaitSuppressingThrowingAsync(completion.Task);

      completion.SetException(new InvalidOperationException());

      await awaitingTheTask;
   }

   [XF] public async Task with_SuppressThrowing_a_task_already_canceled_ends_the_await_without_throwing() =>
      await AwaitSuppressingThrowingAsync(Task.FromCanceled(new CancellationToken(canceled: true)));

   [XF] public void ContinueOnCapturedContext_which_contradicts_resuming_on_the_thread_pool_throws_an_ArgumentException() =>
      Invoking(() => Task.CompletedTask.caf(ConfigureAwaitOptions.ContinueOnCapturedContext)).Must().Throw<ArgumentException>();

   static async Task AwaitSuppressingThrowingAsync(Task task) => await task.caf(ConfigureAwaitOptions.SuppressThrowing);
}
