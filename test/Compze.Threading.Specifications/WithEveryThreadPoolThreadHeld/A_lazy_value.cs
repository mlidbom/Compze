using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Must;
using Compze.Threading.Testing;
using Compze.Tests.Infrastructure.Threading;
using Compze.Threading.Specifications.TestInfrastructure;
using Compze.xUnitBDD;
using Xunit;

namespace Compze.Threading.Specifications.WithEveryThreadPoolThreadHeld;

[Collection(nameof(NonParallelCollection))]
public class A_lazy_value
{
   [XF] public void Value_waits_for_the_other_threads_factory_and_returns_its_instance() => EveryThreadPoolThreadHeld.Run(() =>
   {
      var initializing = IThreadGate.NewClosed(WaitTimeout.Seconds(15));
      var lazy = new LazyCE<object>(() => { initializing.AwaitPassThrough(); return new object(); });
      var first = TaskCE.RunOnDedicatedThreadAsync(() => lazy.Value);
      initializing.AwaitQueueLengthEqualTo(1);

      var value = ABlockedCaller.CompletesAfter(() => lazy.Value, () => initializing.Open());
      first.ResultUnwrappingException().Must().ReferenceEqual(value);
   });
}
