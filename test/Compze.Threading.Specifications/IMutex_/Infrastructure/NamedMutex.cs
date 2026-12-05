using Compze.Threading.Exceptions;
using Compze.Threading.Interprocess;

namespace Compze.Threading.Specifications.IMutex_.Infrastructure;

///<summary>Runs the same observations through <see cref="ICriticalSection.TakeLock"/> or <see cref="IAwaitableCriticalSection.TakeUpdateLock"/>.<br/>
/// Each constructor binds the operations of the public interface through which the consumer opened the mutex.</summary>
sealed class NamedMutex : IDisposable
{
   readonly IDisposable _mutex;
   internal ICriticalSectionInfo Info { get; }
   readonly Func<IDisposable> _takeLock;
   readonly Func<IDisposable?> _tryTakeLockAtOnce;

   internal NamedMutex(IMutex mutex)
   {
      _mutex = mutex;
      Info = mutex;
      _takeLock = () => mutex.TakeLock();
      _tryTakeLockAtOnce = () => mutex.TryTakeLock(LockTimeout.Zero);
   }

   internal NamedMutex(IAwaitableMutex mutex)
   {
      _mutex = mutex;
      Info = mutex;
      _takeLock = () => mutex.TakeUpdateLock();
      _tryTakeLockAtOnce = () =>
      {
         try { return mutex.TakeUpdateLock(timeout: LockTimeout.Zero); }
         catch(TakeLockTimeoutException) { return null; }
      };
   }

   internal IDisposable TakeLock() => _takeLock();

   ///<summary>The lock, or null if another thread holds it: with no wait.</summary>
   internal IDisposable? TryTakeLockAtOnce() => _tryTakeLockAtOnce();

   ///<summary>Takes the lock on a background thread that exits without releasing it, leaving the mutex in the "abandoned" state. After this method<br/>
   /// returns, the next acquisition attempt will receive an <see cref="AbandonedMutexException"/>.</summary>
   internal void Abandon()
   {
      using var lockAcquired = new ManualResetEventSlim(false);
      var thread = new Thread(() =>
      {
         TakeLock();
         lockAcquired.Set();
      });
      thread.Start();
      lockAcquired.Wait();
      thread.Join();
   }

   ///<summary>Takes the lock on a background thread and holds it until the returned <see cref="Action"/> is invoked. Invoking the action causes the<br/>
   /// holding thread to exit without releasing the lock (abandoning the mutex) and blocks until the thread has fully terminated.</summary>
   internal Action HoldLockUntilAbandoned()
   {
#pragma warning disable CA2000 // Both signals are disposed inside the returned Action after thread.Join() completes; analyzer cannot trace disposal through the escaped lambda.
      var lockAcquired = new ManualResetEventSlim(false);
      var abandonSignal = new ManualResetEventSlim(false);
#pragma warning restore CA2000
      var thread = new Thread(() =>
      {
         TakeLock();
         lockAcquired.Set();
         abandonSignal.Wait();
      });
      thread.Start();
      lockAcquired.Wait();
      return () =>
      {
         abandonSignal.Set();
         thread.Join();
         lockAcquired.Dispose();
         abandonSignal.Dispose();
      };
   }

   public void Dispose() => _mutex.Dispose();
}
