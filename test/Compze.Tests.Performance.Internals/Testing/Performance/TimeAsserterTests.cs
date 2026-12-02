using Compze.Internals.Testing.Performance;
using Compze.Tests.Infrastructure;
using Compze.Internals.SystemCE;
using Compze.xUnitBDD;
using Compze.Threading;
using Compze.Threading.Testing;
using Compze.Must;
using static Compze.Must.MustActions;

namespace Compze.Tests.Performance.Internals.Testing.Performance;

public class TimeAsserterTests : UniversalTestBase
{
   [XF] public async Task a_cancelled_contender_never_starts_its_action_and_the_holder_keeps_its_turn()
   {
      var release = IThreadGate.NewClosed(WaitTimeout.Seconds(15));
      var holder = TimeAsserter.ExecuteAsync(release.AwaitPassThroughAsync);
      await release.AwaitQueueLengthEqualToAsync(1);
      using var cancellation = new CancellationTokenSource();
      var executions = 0;
      try
      {
         var contender = TimeAsserter.ExecuteAsync(() => { executions++; return Task.CompletedTask; }, cancellationToken: cancellation.Token);
         await cancellation.CancelAsync();
         await InvokingAsync(() => contender.WaitAsync(TimeSpan.FromSeconds(5))).Must().ThrowAsync<OperationCanceledException>();
         executions.Must().Be(0);
         holder.IsCompleted.Must().BeFalse();
      }
      finally
      {
         release.Open();
         await holder;
      }
   }

   [XF] public void Execute_should_add_at_most_1_milliseconds_to_1000_iterations_of_action()
   {
      TimeAsserter.Execute(
         setup: () => {},
         tearDown: () => {},
         action: () => {},
         iterations: 1000,
         maxTotal: 1.Milliseconds()
      );
   }

   [XF] public void ExecuteThreaded_should_add_at_most_4_milliseconds_to_100_iterations_of_action()
   {
      //Warmup
      TimeAsserter.ExecuteThreaded(action: () => {}, iterations: 1000, maxTotal: 100.Milliseconds());

      TimeAsserter.ExecuteThreaded(
         action: () => {},
         iterations: 1000,
         maxTotal: 4.Milliseconds()
      );
   }
}
