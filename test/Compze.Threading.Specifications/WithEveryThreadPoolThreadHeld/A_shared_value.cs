using Compze.Must;
using Compze.Tests.Infrastructure.Threading;
using Compze.Threading.Specifications.TestInfrastructure;
using Compze.Tests.Infrastructure;
using Compze.Threading.Specifications.IShared_.Infrastructure;
using Compze.Threading.ResourceAccess;
using Xunit;

namespace Compze.Threading.Specifications.WithEveryThreadPoolThreadHeld;

[Collection(nameof(NonParallelCollection))]
public class A_shared_value : UniversalTestBase
{
   readonly ISharedMatrixAttribute.Factory<A_shared_value> _factory = new();
   readonly IShared<SharedTestValue> _shared;

   public A_shared_value() => _shared = _factory.Create(new SharedTestValue());

   protected override void DisposeInternal() => _factory.Dispose();

   [ISharedMatrix] public void Locked_runs_its_action_on_the_shared_value() =>
      EveryThreadPoolThreadHeld.Run(() =>
      {
         _shared.Locked(it => { it.Value = 42; });
         return _shared.Locked(it => it.Value);
      }).Must().Be(42);

   [ISharedMatrix] public void Locked_returns_its_functions_result() =>
      EveryThreadPoolThreadHeld.Run(() => ContendingForALock.Run(_shared.CriticalSection, () => _shared.CriticalSection.TakeLock(),
                                                                () => _shared.Locked(it => it.Value))).Must().Be(0);
}
