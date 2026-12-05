using Compze.Threading._internal;
using Compze.Contracts;
using Compze.Threading.Tasks._private;

namespace Compze.Threading;

public partial interface IAwaitableMonitor
{
#pragma warning disable CA1001 // The read and update scopes release their caller's lock. The monitor reuses them between acquisitions and owns no disposable resource.
   partial class MonitorCE
#pragma warning restore CA1001
   {
      public Task<bool> TryAwaitAsync(Func<bool> condition, CancellationToken cancellationToken = default, WaitTimeout? waitTimeout = null, LockTimeout? lockTimeout = null) =>
         TryExecuteWhenAsync(condition, static () => {}, isUpdate: false, waitTimeout, lockTimeout, cancellationToken);

      public Task<bool> TryUpdateWhenAsync(Func<bool> condition, Action action, CancellationToken cancellationToken = default, WaitTimeout? waitTimeout = null, LockTimeout? lockTimeout = null) =>
         TryExecuteWhenAsync(condition, action, isUpdate: true, waitTimeout, lockTimeout, cancellationToken);

      ///<summary>The async condition wait <see cref="TryAwaitAsync"/> and <see cref="TryUpdateWhenAsync"/> share: <see cref="Monitor.Wait(object)"/>'s three steps<br/>
      /// taken apart, with its middle one, waiting for the notification, done by awaiting <see cref="_nextUpdate"/> instead of parking a thread.</summary>
      ///<remarks>Only an update whose condition holds wakes other waiters. Waking them after a false predicate would have two waiters keep waking each other.</remarks>
      async Task<bool> TryExecuteWhenAsync(Func<bool> condition, Action executeOnceTheConditionHolds, bool isUpdate, WaitTimeout? waitTimeout, LockTimeout? lockTimeout, CancellationToken cancellationToken)
      {
         State.Assert(!_monitor.IsHeldByTheCurrentThread, () => "A thread holding this monitor can't start an async condition wait on it: the wait could not release the lock while it waits, as a synchronous wait does, because it may resume on another thread.");

         var effectiveWaitTimeout = waitTimeout ?? WaitTimeout;
         var wait = StartedWait.Begin(effectiveWaitTimeout);

         while(true)
         {
            Task nextUpdate;
            var conditionHolds = false;
            Enter(lockTimeout ?? LockTimeout, cancellationToken);
            var readLock = _readLock;
            var updateLock = _updateLock;
            try
            {
               conditionHolds = condition();
               if(conditionHolds)
               {
                  executeOnceTheConditionHolds();
                  return true;
               }

               cancellationToken.ThrowIfCancellationRequested();
               if(wait.HasExpired) return false;
               nextUpdate = NextUpdateAsync();
            }
            finally
            {
               if(conditionHolds && isUpdate) updateLock.Dispose();
               else readLock.Dispose();
            }

            //After expiry or cancellation, an async wait checks the condition once more if it can acquire the lock.
            await nextUpdate.WaitAsync(wait.TimeRemaining, cancellationToken).caf(ConfigureAwaitOptions.SuppressThrowing);
         }
      }
   }
}
