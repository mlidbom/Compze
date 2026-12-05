using Compze.Threading._internal;

namespace Compze.Threading;

public partial interface IAwaitableMonitor
{
   partial class MonitorCE
   {
      bool TryEnterWhen(Func<bool> condition, WaitTimeout waitTimeout, LockTimeout lockTimeout, CancellationToken cancellationToken)
      {
         var wait = StartedWait.Begin(waitTimeout);
         Enter(lockTimeout, cancellationToken);
         while(true)
         {
            Task? nextUpdate;
            var evaluationLock = _readLock;
            try
            {
               if(condition()) return true;
               cancellationToken.ThrowIfCancellationRequested();
               nextUpdate = wait.HasExpired ? null : NextUpdateAsync();
            }
            catch
            {
               evaluationLock.Dispose();
               throw;
            }

            evaluationLock.Dispose();
            if(nextUpdate == null) return false;
            var callerLocks = SuspendCallerLocks();
#pragma warning disable VSTHRD002 //rationale:violation-approved:Magnus-2026-12-04: The updating thread completes the notification itself. The synchronous waiter stays interruptible on its original thread even with every pool worker held.
            try { nextUpdate.Wait(wait.TimeRemaining, cancellationToken); }
#pragma warning restore VSTHRD002
            catch(Exception failure)
            {
               callerLocks?.Restore(this, lockTimeout, failure is ThreadInterruptedException, cancellationToken);
               throw;
            }
            callerLocks?.Restore(this, lockTimeout, interrupted: false, cancellationToken);

            cancellationToken.ThrowIfCancellationRequested();
            Enter(lockTimeout, cancellationToken);
         }
      }

      SuspendedCallerLocks? SuspendCallerLocks()
      {
         if(!_monitor.IsHeldByTheCurrentThread) return null;

         var callerReadLock = _readLock;
         var callerUpdateLock = _updateLock;
         _readLock = new ReadLock(this);
         _updateLock = new UpdateLock(this);
         var callerLevels = _monitor.ReleaseAllLevels();
         return new SuspendedCallerLocks(callerReadLock, callerUpdateLock, callerLevels);
      }

      ///<summary>The task the next update-lock release completes. Called while holding the lock, so no update can come between an evaluation of<br/>
      /// a condition that found it false and the wait for the next update.</summary>
      Task NextUpdateAsync()
      {
         var nextUpdate = Volatile.Read(ref _nextUpdate);
         if(nextUpdate != null) return nextUpdate.Task;
         nextUpdate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
         Volatile.Write(ref _nextUpdate, nextUpdate);
         return nextUpdate.Task;
      }

      ///<summary>A live update scope notifies under the lock. A lost update scope still notifies when it unwinds, even though its thread<br/>
      /// no longer holds the lock. Exactly one of them takes each pending notification and completes it.</summary>
      void NotifyWaitersAboutUpdate()
      {
         if(Volatile.Read(ref _nextUpdate) != null)
            Interlocked.Exchange(ref _nextUpdate, null)?.SetResult();
      }
   }
}
