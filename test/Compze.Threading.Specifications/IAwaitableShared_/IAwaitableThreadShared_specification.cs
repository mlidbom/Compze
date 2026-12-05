using Compze.Internals.SystemCE;
using Compze.Must;

using Compze.Tests.Infrastructure;
using Compze.Threading.ResourceAccess;
using Compze.Threading.Specifications.TestInfrastructure;
using Compze.Threading.Testing;
using Compze.xUnitBDD;
using Xunit;

namespace Compze.Threading.Specifications.IAwaitableShared_;

[Collection(nameof(NonParallelCollection))]
public class IAwaitableThreadShared_specification : UniversalTestBase
{
   public class Monitor_property : IAwaitableThreadShared_specification
   {
      [XF] public void exposes_the_Monitor_used_for_locking()
      {
         var shared = IAwaitableThreadShared.New(new object());
         shared.Monitor.Must().NotBeNull();
      }

      [XF] public void shared_instances_with_same_Monitor_report_same_Monitor()
      {
         var monitor = IAwaitableMonitor.New();
         var sharedA = IAwaitableThreadShared.New(new object(), monitor);
         var sharedB = IAwaitableThreadShared.New(new object(), monitor);

         sharedA.Monitor.Must().Be(sharedB.Monitor);
      }

      [XF] public void Shared_instances_with_same_monitor_share_contention_tracking()
      {
         var monitor = IAwaitableMonitor.New(LockTimeout.Seconds(30));
         var sharedA = IAwaitableThreadShared.New(new object(), monitor);
         var sharedB = IAwaitableThreadShared.New(new object(), monitor);

         using var runner = TestingTaskRunner.WithTimeout(30.Seconds());
         using(monitor.TakeUpdateLock())
         {
            runner.Start(() => sharedB.Update(_ => {}));
            SpinWait.SpinUntil(() => monitor.ContentionCount >= 1, 5.Seconds()).Must().BeTrue();
         }

         sharedA.CriticalSection.ContentionCount.Must().BeGreaterThanOrEqualTo(1);
         sharedA.CriticalSection.ContentionCount.Must().Be(sharedB.CriticalSection.ContentionCount);
      }
   }
}
