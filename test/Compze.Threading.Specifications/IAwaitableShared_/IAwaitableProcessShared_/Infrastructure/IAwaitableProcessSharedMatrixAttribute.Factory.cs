using Compze.Internals.SystemCE.LinqCE;
using Compze.Threading.Interprocess.ResourceAccess;
using Compze.Threading.Specifications.TestInfrastructure;
using Compze.xUnitMatrix;
using Compze.Tests.Infrastructure.FileSystem;
using Compze.Underscore;

namespace Compze.Threading.Specifications.IAwaitableShared_.IAwaitableProcessShared_.Infrastructure;

partial class IAwaitableProcessSharedMatrixAttribute
{
   public class Factory : IDisposable
   {
      readonly TemporaryDirectory _directory = new();
      readonly List<IDisposable> _disposables = [];
      readonly List<IInterprocessObject<SharedTestValue>> _interprocessObjects = [];

      // ReSharper disable once MemberCanBeMadeStatic.Local
      Implementation CurrentImplementation => (Implementation)MatrixCombination.Current.DimensionValues[0];

      public IAwaitableProcessShared<SharedTestValue> Create(SharedTestValue shared, LockTimeout? lockTimeout = null, WaitTimeout? waitTimeout = null)
      {
         return CurrentImplementation switch
         {
            Implementation.AwaitableMutex => IAwaitableProcessShared.Global(UniqueFile(), shared, lockTimeout, waitTimeout)
                                                                    ._tap(_disposables.Add),
            Implementation.InterprocessObject => IInterprocessObject.NewGlobal(UniqueFile(), IInterprocessObjectSerializer.Json<SharedTestValue>(), () => shared, maxBytes: 4 * 1024, lockTimeout: lockTimeout, waitTimeout: waitTimeout)
                                                                         ._tap(_interprocessObjects.Add),
            _ => throw new ArgumentOutOfRangeException()
         };
      }

      FileInfo UniqueFile() => _directory.File(Guid.NewGuid().ToString("N"));

      public void Dispose()
      {
         _disposables.Concat(_interprocessObjects)
                     .ForEach(it => it.Dispose());
         _directory.Dispose();
      }
   }
}
