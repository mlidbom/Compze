using Compze.Must;
using Compze.Tests.Infrastructure.Threading;
using Compze.Threading.Specifications.TestInfrastructure;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Threading.Testing;
using Compze.xUnitBDD;
using Xunit;

namespace Compze.Threading.Specifications.WithEveryThreadPoolThreadHeld;

[Collection(nameof(NonParallelCollection))]
public class A_gated_code_section
{
   readonly IGatedCodeSection _section = IGatedCodeSection.NewClosed(WaitTimeout.Seconds(15), "section");

   [XF] public void Open_admits_a_waiting_caller() => WithACallerAtTheEntrance(() => _section.Open());

   [XF] public void Execute_returns_the_functions_result() =>
      EveryThreadPoolThreadHeld.Run(() => _section.Open().Execute(() => 42)).Must().Be(42);

   [XF] public void ExecuteWithExclusiveLock_returns_the_result() =>
      EveryThreadPoolThreadHeld.Run(() => _section.ExecuteWithExclusiveLock(it => it.EntranceGate.IsOpen)).Must().BeFalse();

   [XF] public void LetOneThreadEnterAndReachExit_leaves_the_caller_at_the_exit() =>
      WithACallerAtTheEntrance(() => _section.LetOneThreadEnterAndReachExit().ExitGate.Queued.Must().Be(1));

   [XF] public void LetOneThreadPass_admits_the_caller_through_both_gates() =>
      WithACallerAtTheEntrance(() => _section.LetOneThreadPass().ExitGate.Passed.Must().Be(1));

   void WithACallerAtTheEntrance(Action operation) => EveryThreadPoolThreadHeld.Run(() =>
   {
      var caller = TaskCE.RunOnDedicatedThreadAsync(() => _section.Execute(() => 42));
      try
      {
         _section.EntranceGate.AwaitQueueLengthEqualTo(1);
         operation();
      }
      finally
      {
         _section.Open();
         caller.ResultUnwrappingException().Must().Be(42);
      }
   });
}
