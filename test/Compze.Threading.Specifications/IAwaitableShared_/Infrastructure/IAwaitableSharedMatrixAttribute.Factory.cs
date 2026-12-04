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
         => Create(shared, UniqueName(), lockTimeout, waitTimeout);

      public (IAwaitableShared<SharedTestValue> First, IAwaitableShared<SharedTestValue> Second) CreateTwoUsingTheSameLock(LockTimeout lockTimeout)
      {
         if(CurrentImplementation == Implementation.Monitor)
         {
            var monitor = IAwaitableMonitor.New(lockTimeout);
            return (IAwaitableThreadShared.New(new SharedTestValue(), monitor), IAwaitableThreadShared.New(new SharedTestValue(), monitor));
         }

         var name = UniqueName();
         return (Create(new SharedTestValue(), name, lockTimeout, null), Create(new SharedTestValue(), name, lockTimeout, null));
      }

      IAwaitableShared<SharedTestValue> Create(SharedTestValue shared, string name, LockTimeout? lockTimeout, WaitTimeout? waitTimeout)
      {
         return CurrentImplementation switch
         {
            Implementation.Monitor => IAwaitableThreadShared.New(shared, lockTimeout, waitTimeout),
            Implementation.GlobalMutex => IAwaitableProcessShared.Global(name, TestDirectory, shared, lockTimeout, waitTimeout)
                                                                        ._tap(_disposables.Add),
            Implementation.LocalMutex => IAwaitableProcessShared.Local(name, TestDirectory, shared, lockTimeout, waitTimeout)
                                                                       ._tap(_disposables.Add),
            Implementation.GlobalInterprocessObject => IInterprocessObject.NewGlobal(name, IInterprocessObjectSerializer.Json<SharedTestValue>(), () => shared, maxBytes: 4 * 1024, TestDirectory, lockTimeout: lockTimeout, waitTimeout: waitTimeout)
                                                                                               ._tap(_interprocessObjects.Add),
            Implementation.LocalInterprocessObject => IInterprocessObject.NewLocal(name, IInterprocessObjectSerializer.Json<SharedTestValue>(), () => shared, maxBytes: 4 * 1024, TestDirectory, lockTimeout: lockTimeout, waitTimeout: waitTimeout)
                                                                                              ._tap(_interprocessObjects.Add),
            _ => throw new ArgumentOutOfRangeException()
         };
      }

      static string UniqueName() => $"{typeof(TTest).FullName}.{Guid.NewGuid()}";

      public void Dispose()
      {
         _interprocessObjects.ForEach(it => it.Delete());
         _disposables.Concat(_interprocessObjects)
                     .ForEach(it => it.Dispose());
      }
   }
}
