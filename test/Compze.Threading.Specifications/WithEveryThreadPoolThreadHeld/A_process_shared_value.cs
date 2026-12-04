using Compze.Must;
using Compze.Tests.Infrastructure.Threading;
using Compze.Threading.Specifications.TestInfrastructure;
using Compze.Threading.Interprocess.ResourceAccess;
using Xunit;

namespace Compze.Threading.Specifications.WithEveryThreadPoolThreadHeld;

[Collection(nameof(NonParallelCollection))]
public class A_process_shared_value
{
   [MutexScopeMatrix] public void creating_and_disposing_a_shared_value_completes() => EveryThreadPoolThreadHeld.Run(() =>
   {
      var name = Guid.NewGuid().ToString();
      using var shared = MutexScopeMatrixAttribute.Current == MutexScope.Global
                            ? IProcessShared.Global(name, new object())
                            : IProcessShared.Local(name, new object());
      shared.CriticalSection.Must().ReferenceEqual(shared.Mutex);
   });
}
