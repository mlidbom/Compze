using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Threading.Specifications.TestInfrastructure;
using Compze.Threading.Testing;
using Compze.xUnitBDD;

namespace Compze.Threading.Specifications.RunOnce_;

public class A_caller_waiting_for_the_first_call
{
   [XF] public async Task leaves_promptly_when_cancelled_at_any_moment_as_it_begins_to_wait()
   {
      var once = new RunOnce();
      var firstCallRuns = IThreadGate.NewClosed(WaitTimeout.Seconds(30));
      var firstCall = TaskCE.RunOnDedicatedThreadAsync(() => once.RunIfFirstCall(() => firstCallRuns.AwaitPassThrough()));
      await firstCallRuns.AwaitQueueLengthEqualToAsync(1);
      try
      {
         CancellationRaces.EveryCallLeavesPromptlyWhenCancelledAsItBegins(() => new CancellationTokenCancellationTrigger(), typeof(OperationCanceledException),
                                                                          token => once.RunIfFirstCall(() => {}, token));
      }
      finally
      {
         firstCallRuns.Open();
         await firstCall;
      }
   }
}
