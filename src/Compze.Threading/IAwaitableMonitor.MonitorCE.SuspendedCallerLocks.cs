using Compze.Threading.Exceptions;

namespace Compze.Threading;

public partial interface IAwaitableMonitor
{
   partial class MonitorCE
   {
      ///<summary>The outer scopes a synchronous condition wait released. Other threads use their own scopes while these<br/>
      /// are suspended, so a failed restoration can invalidate exactly the scopes the caller lost.</summary>
      readonly record struct SuspendedCallerLocks(ReadLock ReadLock, UpdateLock UpdateLock, int Levels)
      {
         internal void Restore(MonitorCE monitor, LockTimeout timeout, bool interrupted, CancellationToken waitCancellation)
         {
            try
            {
               if(!monitor._monitor.TryTakeLock(timeout, CancellationToken.None))
                  throw monitor.RegisterTimeoutException(timeout, TakeLockTimeoutException.WhileRestoringCallerLocks(interrupted || waitCancellation.IsCancellationRequested));
            }
            catch
            {
               ReadLock.Invalidate();
               UpdateLock.LostOwnership(monitor);
               throw;
            }

            monitor._monitor.Reenter(Levels - 1);
            monitor._readLock = ReadLock;
            monitor._updateLock = UpdateLock;
         }
      }
   }
}
