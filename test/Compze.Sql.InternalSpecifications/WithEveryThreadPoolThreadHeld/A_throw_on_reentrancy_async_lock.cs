using Compze.Sql.InternalSpecifications.ThreadingBX.Async;
using Compze.Internals.Sql.Common._private.SystemBX.ThreadingBX.Async;
using Compze.Must;
using Compze.Threading;
using Compze.Threading.Testing;
using Compze.xUnitBDD;
using Xunit;
using Compze.Sql.InternalSpecifications.TestInfrastructure;

namespace Compze.Sql.InternalSpecifications.WithEveryThreadPoolThreadHeld;

[Collection(nameof(NonParallelCollection))]
public class A_throw_on_reentrancy_async_lock
{
   [XF] public void Locked_enters_once_the_other_flow_releases_the_lock() => EveryThreadPoolThreadHeld.Run(() =>
   {
      var asyncLock = IThrowOnReentrancyAsyncLock.WithDefaultTimeout();
      var inside = IThreadGate.NewClosed(WaitTimeout.Seconds(15));
      var holder = new CallOnAThreadOfItsOwn<bool>(() =>
      {
         asyncLock.Locked(inside.AwaitPassThrough);
         return true;
      });
      inside.AwaitQueueLengthEqualTo(1);
      try { return ABlockedCaller.CompletesAfter(() => asyncLock.Locked(() => 42), () => inside.Open()); }
      finally { holder.AwaitOutcome(); }
   }).Must().Be(42);
}
