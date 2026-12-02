using Compze.Internals.SystemCE.ThreadingCE.Async._private;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.SystemCE;
using Compze.Threading;

namespace Compze.Internals.SystemCE.ThreadingCE.Async;

///<summary>A lock that may be held across awaits, which synchronous and asynchronous code take alike. It is re-entrant per async<br/>
/// flow, so a nested use on the same flow doesn't deadlock, while independent flows take turns. Taking it times out after its<br/>
/// <see cref="LockTimeout"/>.</summary>
///<remarks>It isn't disposable: nothing it holds needs disposing, and disposing a lock that is held, or waited for, would break<br/>
/// its holder's release of it and its waiters.</remarks>
///<remarks>Work started while the lock is held, such as a task, inherits the holder's flow. It may enter while the hold lasts,<br/>
/// and the lock stays held until it leaves too. Once the hold has ended, that work is an independent flow, and takes its turn.</remarks>
///<remarks>The cancellation token cancels acquisition. Once admitted, the action runs to completion.</remarks>
public interface IAsyncLockCE
{
   static IAsyncLockCE WithDefaultTimeout() => new AsyncLockCE(LockTimeout.Default);
   static IAsyncLockCE New(LockTimeout timeout) => new AsyncLockCE(timeout);

   Task<Unit> LockedAsync(Func<Task> lockedAction, CancellationToken cancellationToken = default);
   Task<TReturn> LockedAsync<TReturn>(Func<Task<TReturn>> lockedAction, CancellationToken cancellationToken = default);
   Unit Locked(Action lockedAction, CancellationToken cancellationToken = default);
   TReturn Locked<TReturn>(Func<TReturn> lockedAction, CancellationToken cancellationToken = default);

   void SetTimeToWaitForStackTrace(WaitTimeout timeToWaitForStackTrace);


#pragma warning disable CA1001 // The semaphore holds nothing to dispose: SemaphoreSlim allocates only its AvailableWaitHandle, which this never asks for. See IAsyncLockCE's remarks.
   internal sealed class AsyncLockCE : IAsyncLockCE
#pragma warning restore CA1001
   {
      readonly SemaphoreSlim _semaphore = new(1, 1);
      ///<summary>The hold this flow took, or inherited from the flow it was started on. A flow carries the hold rather than a<br/>
      /// count of entrances: work started while the lock was held inherits it, and once the hold has ended it lets no one in.</summary>
      readonly AsyncLocal<Hold?> _holdOfThisFlow = new();
      readonly AsyncLockTimeouts _timeouts;

      internal AsyncLockCE(LockTimeout timeout) => _timeouts = new AsyncLockTimeouts(timeout);

      public void SetTimeToWaitForStackTrace(WaitTimeout timeToWaitForStackTrace) => _timeouts.SetTimeToWaitForStackTrace(timeToWaitForStackTrace);

      public async Task<Unit> LockedAsync(Func<Task> lockedAction, CancellationToken cancellationToken = default) => await LockedAsync(lockedAction.ToAsyncFunc(), cancellationToken).caf();

      public async Task<TReturn> LockedAsync<TReturn>(Func<Task<TReturn>> lockedAction, CancellationToken cancellationToken = default)
      {
         cancellationToken.ThrowIfCancellationRequested();
         var hold = _holdOfThisFlow.Value;
         if(hold?.TryEnterAgain() != true)
         {
            if(!await _semaphore.WaitAsync(_timeouts.Timeout, cancellationToken).caf())
            {
               throw _timeouts.TimedOut();
            }

            hold = new Hold();
            _holdOfThisFlow.Value = hold; //An async method's changes to its flow don't reach its caller's.
         }

         try
         {
            return await lockedAction().caf();
         }
         finally
         {
            Exit(hold);
         }
      }

      public Unit Locked(Action lockedAction, CancellationToken cancellationToken = default) => Locked(lockedAction.ToFunc(), cancellationToken);

      public TReturn Locked<TReturn>(Func<TReturn> lockedAction, CancellationToken cancellationToken = default)
      {
         cancellationToken.ThrowIfCancellationRequested();
         var holdBefore = _holdOfThisFlow.Value;
         var hold = holdBefore;
         if(hold?.TryEnterAgain() != true)
         {
            if(!_semaphore.Wait(_timeouts.Timeout, cancellationToken))
            {
               throw _timeouts.TimedOut();
            }

            hold = new Hold();
            _holdOfThisFlow.Value = hold;
         }

         try
         {
            return lockedAction();
         }
         finally
         {
            Exit(hold);
            _holdOfThisFlow.Value = holdBefore; //A synchronous method changes its caller's flow: this leaves it as it was.
         }
      }

      void Exit(Hold hold)
      {
         if(hold.Leave())
         {
            _timeouts.TheHolderReleases();
            _semaphore.Release();
         }
      }

      ///<summary>One holding of the lock, from the flow that took it until the last of the flows that entered it again has left.</summary>
      sealed class Hold
      {
         int _entrances = 1;

         ///<summary>Enters the hold again, unless it has ended. An ended hold stays ended.</summary>
         internal bool TryEnterAgain()
         {
            var entrances = Volatile.Read(ref _entrances);
            while(entrances > 0)
            {
               var found = Interlocked.CompareExchange(ref _entrances, entrances + 1, entrances);
               if(found == entrances) return true;
               entrances = found;
            }

            return false;
         }

         ///<summary>Leaves the hold, returning whether that ended it.</summary>
         internal bool Leave() => Interlocked.Decrement(ref _entrances) == 0;
      }
   }
}
