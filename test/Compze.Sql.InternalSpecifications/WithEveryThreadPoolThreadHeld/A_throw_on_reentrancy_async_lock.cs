using Compze.Sql.InternalSpecifications.ThreadingBX.Async;
using Compze.Sql.Common._private.SystemBX.ThreadingBX.Async;
using Compze.Threading.Tasks;
using Compze.Must;
using Compze.Tests.Infrastructure.Threading;
using Compze.Threading;
using Compze.Threading.Testing;
using Compze.Internals.SystemBX.ThreadingBX.TasksBX;
using Compze.xUnitBDD;
using Xunit;

namespace Compze.Sql.InternalSpecifications.WithEveryThreadPoolThreadHeld;

[Collection(nameof(NonParallelCollection))]
public class A_throw_on_reentrancy_async_lock
{
   [XF] public void Locked_enters_once_the_other_flow_releases_the_lock() => EveryThreadPoolThreadHeld.Run(() =>
   {
      var asyncLock = IThrowOnReentrancyAsyncLock.WithDefaultTimeout();
      var inside = IThreadGate.NewClosed(WaitTimeout.Seconds(15));
      var holder = Task.RunOnDedicatedThreadAsync(() => asyncLock.Locked(inside.AwaitPassThrough));
      inside.AwaitQueueLengthEqualTo(1);
      try { return ABlockedCaller.CompletesAfter(() => asyncLock.Locked(() => 42), () => inside.Open()); }
      finally { holder.WaitUnwrappingException(); }
   }).Must().Be(42);
}
