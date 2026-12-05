using Compze.Internals.SystemCE.LinqCE;
using Compze.Threading.Interprocess.ResourceAccess;
using Compze.Threading.ResourceAccess;
using Compze.Threading.Specifications.TestInfrastructure;
using Compze.xUnitMatrix;
using Compze.Tests.Infrastructure.FileSystem;
using Compze.Underscore;

namespace Compze.Threading.Specifications.IAwaitableShared_.Infrastructure;

partial class IAwaitableSharedMatrixAttribute
{
   public class Factory : IDisposable
   {
      readonly TemporaryDirectory _directory = new();
      readonly List<IDisposable> _disposables = [];
      readonly List<IInterprocessObject<SharedTestValue>> _interprocessObjects = [];

      // ReSharper disable once MemberCanBeMadeStatic.Local
      Implementation CurrentImplementation => (Implementation)MatrixCombination.Current.DimensionValues[0];

      public IAwaitableShared<SharedTestValue> Create(SharedTestValue shared, LockTimeout? lockTimeout = null, WaitTimeout? waitTimeout = null)
         => Create(shared, UniqueFile(), lockTimeout, waitTimeout);

      public (IAwaitableShared<SharedTestValue> First, IAwaitableShared<SharedTestValue> Second) CreateTwoUsingTheSameLock(LockTimeout lockTimeout)
      {
         if(CurrentImplementation == Implementation.Monitor)
         {
            var monitor = IAwaitableMonitor.New(lockTimeout);
            return (IAwaitableThreadShared.New(new SharedTestValue(), monitor), IAwaitableThreadShared.New(new SharedTestValue(), monitor));
         }

         var file = UniqueFile();
         return (Create(new SharedTestValue(), file, lockTimeout, null), Create(new SharedTestValue(), file, lockTimeout, null));
      }

      IAwaitableShared<SharedTestValue> Create(SharedTestValue shared, FileInfo file, LockTimeout? lockTimeout, WaitTimeout? waitTimeout)
      {
         return CurrentImplementation switch
         {
            Implementation.Monitor => IAwaitableThreadShared.New(shared, lockTimeout, waitTimeout),
            Implementation.AwaitableMutex => IAwaitableProcessShared.Global(file, shared, lockTimeout, waitTimeout)
                                                                    ._tap(_disposables.Add),
            Implementation.InterprocessObject => IInterprocessObject.NewGlobal(file, IInterprocessObjectSerializer.Json<SharedTestValue>(), () => shared, maxBytes: 4 * 1024, lockTimeout: lockTimeout, waitTimeout: waitTimeout)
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
