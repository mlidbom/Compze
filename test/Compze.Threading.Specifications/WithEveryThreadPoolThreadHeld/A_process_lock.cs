using Compze.Must;
using Compze.Tests.Infrastructure.Threading;
using Compze.Threading.Specifications.TestInfrastructure;
using Compze.Threading.Specifications.IProcessLock_;
using Compze.xUnitBDD;
using Xunit;

namespace Compze.Threading.Specifications.WithEveryThreadPoolThreadHeld;

[Collection(nameof(NonParallelCollection))]
public class A_process_lock : ProcessLockSpecification
{
   [XF] public void Take_acquires_after_another_holder_releases_the_lock() => EveryThreadPoolThreadHeld.Run(() =>
   {
      using var hold = Lock.Take(Purpose, WaitTimeout.Zero);
      using var next = ABlockedCaller.CompletesAfter(() => AnotherInstanceOfTheLock().Take(Purpose, WaitTimeout.Seconds(15)), hold.Dispose);
      next.Must().NotBeNull();
   });

   [XF] public void TryTake_returns_null_when_its_wait_expires() => EveryThreadPoolThreadHeld.Run(() =>
   {
      using var holder = Lock.Take(Purpose, WaitTimeout.Zero);
      using var attempt = AnotherInstanceOfTheLock().TryTake(Purpose, WaitTimeout.Milliseconds(20));
      attempt.Must().BeNull();
   });

   [XF] public void disposing_a_hold_allows_another_instance_to_take_the_lock() => EveryThreadPoolThreadHeld.Run(() =>
   {
      Lock.Take(Purpose, WaitTimeout.Zero).Dispose();
      using var next = AnotherInstanceOfTheLock().TryTake(Purpose, WaitTimeout.Zero);
      next.Must().NotBeNull();
   });

   [XF] public void LastHoldersDescription_identifies_the_holder() => EveryThreadPoolThreadHeld.Run(() =>
   {
      using var hold = Lock.Take(Purpose, WaitTimeout.Zero);
      Lock.LastHoldersDescription().Must().Contain(Purpose);
   });
}
