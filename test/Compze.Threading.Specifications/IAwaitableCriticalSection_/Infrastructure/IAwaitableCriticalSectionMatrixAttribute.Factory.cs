using Compze.Threading.Interprocess;
using Compze.xUnitMatrix;
using Compze.Tests.Infrastructure.FileSystem;
using Compze.Underscore;

namespace Compze.Threading.Specifications.IAwaitableCriticalSection_.Infrastructure;

partial class IAwaitableCriticalSectionMatrixAttribute
{
   public class Factory : IDisposable
   {
      readonly TemporaryDirectory _directory = new();
      int _filesMade;
      readonly List<IDisposable> _disposables = [];
      readonly Dictionary<IAwaitableMutex, FileInfo> _filesOfTheMutexes = [];

      // ReSharper disable once MemberCanBeMadeStatic.Local
      Implementation CurrentImplementation => (Implementation)MatrixCombination.Current.DimensionValues[0];

      public IAwaitableCriticalSection Create(WaitTimeout waitTimeout) => Create(null, waitTimeout);
      public IAwaitableCriticalSection Create(LockTimeout lockTimeout) => Create(lockTimeout, null);

      public IAwaitableCriticalSection Create(LockTimeout? lockTimeout = null, WaitTimeout? waitTimeout = null)
      {
         return CurrentImplementation switch
         {
            Implementation.Monitor    => IAwaitableMonitor.New(lockTimeout, waitTimeout),
            Implementation.AwaitableMutex => OpenAwaitableMutex(UniqueFile(), lockTimeout, waitTimeout),
            _ => throw new ArgumentOutOfRangeException()
         };
      }

      ///<summary>Another instance of the same mutex as <paramref name="mutex"/>, opened the way another process would open it: over the same file.</summary>
      public IAwaitableMutex CreateAnotherInstanceOf(IAwaitableMutex mutex) => OpenAwaitableMutex(_filesOfTheMutexes[mutex], mutex.LockTimeout, mutex.WaitTimeout);

      IAwaitableMutex OpenAwaitableMutex(FileInfo file, LockTimeout? lockTimeout, WaitTimeout? waitTimeout) =>
         IAwaitableMutex.Global(file, lockTimeout, waitTimeout)
                        ._tap(_disposables.Add)
                        ._tap(it => _filesOfTheMutexes.Add(it, file));

      FileInfo UniqueFile() => _directory.File($"{Interlocked.Increment(ref _filesMade)}");

      public void Dispose()
      {
         foreach(var disposable in _disposables)
            disposable.Dispose();
         _directory.Dispose();
      }
   }
}
