using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Must;
using Compze.xUnitBDD;
using Xunit;
using static Compze.Must.MustActions;

namespace Compze.Threading.Testing.Specifications;

public class When_a_gate_wait_is_cancelled
{
   readonly IGatedCodeSection _section = IGatedCodeSection.NewClosed(WaitTimeout.Seconds(10), "section");

   [Theory, InlineData(false, false), InlineData(true, false), InlineData(false, true), InlineData(true, true)]
   public async Task a_cancelled_visitor_leaves_its_gate_closed_and_the_next_visitor_can_pass(bool visitAsynchronously, bool cancelAtExit)
   {
      using var cancellation = new CancellationTokenSource();
      int actionsRun = 0;
      var visitor = visitAsynchronously
                       ? _section.ExecuteAsync(() => Task.FromResult(++actionsRun), cancellation.Token)
                       : TaskCE.RunOnDedicatedThreadAsync(() => _section.Execute(() => ++actionsRun, cancellation.Token));
      if(cancelAtExit) await _section.LetOneThreadEnterAndReachExitAsync(TestContext.Current.CancellationToken);
      var gate = cancelAtExit ? _section.ExitGate : _section.EntranceGate;
      await gate.AwaitQueueLengthEqualToAsync(1, TestContext.Current.CancellationToken);
      await cancellation.CancelAsync();

      await InvokingAsync(async () => await visitor).Must().ThrowAsync<OperationCanceledException>();
      actionsRun.Must().Be(cancelAtExit ? 1 : 0);
      gate.Requested.Must().Be(1);
      gate.Queued.Must().Be(0);
      gate.Passed.Must().Be(0);
      gate.IsOpen.Must().BeFalse();

      var next = _section.ExecuteAsync(() => Task.FromResult(42), TestContext.Current.CancellationToken);
      await _section.LetOneThreadPassAsync(TestContext.Current.CancellationToken);
      (await next).Must().Be(42);
   }

   [XF] public async Task a_waiter_can_cancel_while_another_caller_holds_the_sections_exclusive_lock()
   {
      var release = IThreadGate.NewClosed(WaitTimeout.Seconds(10));
      var holder = TaskCE.RunOnDedicatedThreadAsync(() => _section.ExecuteWithExclusiveLock(_ => release.AwaitPassThrough()));
      await release.AwaitQueueLengthEqualToAsync(1, TestContext.Current.CancellationToken);
      using var cancellation = new CancellationTokenSource();
      var wait = TaskCE.RunOnDedicatedThreadAsync(() => _section.ExecuteWithExclusiveLock(_ => 42, cancellation.Token));
      try
      {
         await cancellation.CancelAsync();
         await InvokingAsync(() => wait.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken)).Must().ThrowAsync<OperationCanceledException>();
      }
      finally
      {
         release.Open();
         await holder;
      }
   }

   [XF] public async Task a_cancelled_single_pass_is_withdrawn_before_the_next_visitor_arrives()
   {
      using var cancellation = new CancellationTokenSource();
      var gate = _section.EntranceGate;
      var pass = gate.AwaitLetOneThreadPassThroughAsync(cancellation.Token);
      await gate.AwaitAsync(it => it.IsOpen);
      await cancellation.CancelAsync();
      await InvokingAsync(async () => await pass).Must().ThrowAsync<OperationCanceledException>();

      gate.IsOpen.Must().BeFalse();
      var visitor = gate.AwaitPassThroughAsync();
      await gate.AwaitQueueLengthEqualToAsync(1);
      await gate.AwaitLetOneThreadPassThroughAsync();
      await visitor;
      gate.Passed.Must().Be(1);
   }
}
