using Compze.Threading.Interprocess;

namespace Compze.Threading.Specifications.IMutex_.Infrastructure;

///<summary>Runs the same observations through <see cref="ICriticalSection.TakeLock"/> or <see cref="IAwaitableCriticalSection.TakeUpdateLock"/>.<br/>
/// Each constructor binds the operations of the public interface through which the consumer opened the mutex.</summary>
sealed class NamedMutex : IDisposable
{
   readonly IDisposable _mutex;
   internal string Name { get; }
   internal bool IsGlobal { get; }
   internal ICriticalSectionInfo Info { get; }
   readonly Func<IDisposable> _takeLock;

   internal NamedMutex(IMutex mutex)
   {
      _mutex = mutex;
      Info = mutex;
      Name = mutex.Name;
      IsGlobal = mutex.IsGlobal;
      _takeLock = () => mutex.TakeLock();
   }

   internal NamedMutex(IAwaitableMutex mutex)
   {
      _mutex = mutex;
      Info = mutex;
      Name = mutex.Name;
      IsGlobal = mutex.IsGlobal;
      _takeLock = () => mutex.TakeUpdateLock();
   }

   internal IDisposable TakeLock() => _takeLock();

   public void Dispose() => _mutex.Dispose();
}
