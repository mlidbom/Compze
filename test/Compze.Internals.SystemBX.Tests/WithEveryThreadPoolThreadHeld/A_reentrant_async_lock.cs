using Compze.Internals.SystemBX.Tests.TestInfrastructure;
using Compze.Internals.SystemBX.Tests.ThreadingBX.Async;
using Compze.Internals.SystemBX.ThreadingBX.Async;
using Compze.Threading.Tasks;
using Compze.Must;
using Compze.Threading;
using Compze.Threading.Testing;
using Compze.Internals.SystemBX.ThreadingBX.TasksBX;
using Compze.xUnitBDD;
using Xunit;

namespace Compze.Internals.SystemBX.Tests.WithEveryThreadPoolThreadHeld;

[Collection(nameof(NonParallelCollection))]
public class A_reentrant_async_lock
{
   [XF] public void Locked_enters_once_the_other_flow_releases_the_lock() => EveryThreadPoolThreadHeld.Run(() =>
   {
      var asyncLock = IAsyncLock.WithDefaultTimeout();
      var inside = IThreadGate.NewClosed(WaitTimeout.Seconds(15));
      var holder = Task.RunOnDedicatedThreadAsync(() => asyncLock.Locked(inside.AwaitPassThrough));
      inside.AwaitQueueLengthEqualTo(1);
      try { return BlockedCaller.CompletesAfter(() => asyncLock.Locked(() => 42), () => inside.Open()); }
      finally { holder.WaitUnwrappingException(); }
   }).Must().Be(42);
}
