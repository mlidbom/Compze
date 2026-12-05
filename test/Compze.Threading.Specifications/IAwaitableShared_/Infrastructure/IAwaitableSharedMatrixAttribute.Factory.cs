using Compze.Internals.SystemCE.LinqCE;
using Compze.Threading.Interprocess.ResourceAccess;
using Compze.Threading.ResourceAccess;
using Compze.Threading.Specifications.TestInfrastructure;
using Compze.Underscore;
using Compze.xUnitMatrix;

namespace Compze.Threading.Specifications.IAwaitableShared_.Infrastructure;

partial class IAwaitableSharedMatrixAttribute
{
   public class Factory<TTest> : IDisposable
   {
      static DirectoryInfo TestDirectory => new DirectoryInfo(Path.Combine(Path.GetTempPath(), "Compze", "Tests", "SharedObjects"))._mutate(it => it.Create());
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

      static FileInfo UniqueFile() => new(Path.Combine(TestDirectory.FullName, $"{typeof(TTest).FullName}.{Guid.NewGuid()}"));

      public void Dispose()
      {
         _interprocessObjects.ForEach(it => it.Delete());
         _disposables.Concat(_interprocessObjects)
                     .ForEach(it => it.Dispose());
      }
   }
}
