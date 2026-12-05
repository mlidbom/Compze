using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Must;
using Compze.Threading.Testing;
using Compze.Tests.Infrastructure.Threading;
using Compze.Threading.Specifications.TestInfrastructure;
using Compze.xUnitBDD;
using Xunit;

namespace Compze.Threading.Specifications.WithEveryThreadPoolThreadHeld;

[Collection(nameof(NonParallelCollection))]
public class Running_an_action_once
{
   [XF] public void IsFirstCall_identifies_the_first_call() => EveryThreadPoolThreadHeld.Run(() =>
   {
      var once = new RunOnce();
      once.IsFirstCall().Must().BeTrue();
      once.IsFirstCall().Must().BeFalse();
   });

   [XF] public void RunIfFirstCall_waits_for_the_first_actor_to_return_without_running_its_own_action() => EveryThreadPoolThreadHeld.Run(() =>
   {
      var initializing = IThreadGate.NewClosed(WaitTimeout.Seconds(15));
      var once = new RunOnce();
      var calls = 0;
      var first = TaskCE.RunOnDedicatedThreadAsync(() => { once.RunIfFirstCall(() => { calls++; initializing.AwaitPassThrough(); }); return calls; });
      initializing.AwaitQueueLengthEqualTo(1);

      var value = ABlockedCaller.CompletesAfter(() => { once.RunIfFirstCall(() => calls++); return calls; }, () => initializing.Open());
      first.ResultUnwrappingException().Must().Be(1);
      value.Must().Be(1);
   });
}
