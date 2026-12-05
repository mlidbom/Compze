using Compze.Must;
using Compze.Tests.Infrastructure.Threading;
using Compze.Threading.Specifications.TestInfrastructure;
using Compze.Threading.Specifications.IMutex_.Infrastructure;
using Compze.Tests.Infrastructure;
using Xunit;

namespace Compze.Threading.Specifications.WithEveryThreadPoolThreadHeld;

[Collection(nameof(NonParallelCollection))]
public class A_named_mutex : UniversalTestBase
{
   readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory();
   protected override void DisposeInternal() => _directory.Delete(recursive: true);

   [NamedMutexMatrix] public void opening_and_disposing_a_mutex_completes() => EveryThreadPoolThreadHeld.Run(() =>
   {
      using var mutex = NamedMutexMatrixAttribute.Open(_directory.Name, _directory);
      mutex.IsGlobal.Must().Be(NamedMutexMatrixAttribute.Scope == MutexScope.Global);
   });

   [MutexScopeMatrix] public void TryTakeLock_takes_a_free_mutex() => EveryThreadPoolThreadHeld.Run(() =>
   {
      using var mutex = MutexScopeMatrixAttribute.Current.OpenMutex(_directory.Name);
      using var hold = mutex.TryTakeLock(LockTimeout.Zero);
      hold.Must().NotBeNull();
   });
}
