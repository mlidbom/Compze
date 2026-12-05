using Compze.Threading.Interprocess;
using Compze.Underscore;
using Compze.xUnitMatrix;

namespace Compze.Threading.Specifications.IAwaitableCriticalSection_.Infrastructure;

partial class IAwaitableCriticalSectionMatrixAttribute
{
   public class Factory<TTest> : IDisposable
   {
      // ReSharper disable once StaticMemberInGenericType The temp directory path is identical for every TTest, so one static copy per closed generic is harmless (same as _counter below).
      static readonly DirectoryInfo TestDirectory = new DirectoryInfo(Path.Combine(Path.GetTempPath(), "Compze", "Tests", "Signals"))._mutate(it => it.Create());

      // ReSharper disable once StaticMemberInGenericType
      static long _counter;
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

      static FileInfo UniqueFile() => new(Path.Combine(TestDirectory.FullName, $"{typeof(TTest).FullName}.P{Environment.ProcessId}.{Interlocked.Increment(ref _counter)}"));

      public void Dispose()
      {
         foreach(var disposable in _disposables)
            disposable.Dispose();
      }
   }
}
