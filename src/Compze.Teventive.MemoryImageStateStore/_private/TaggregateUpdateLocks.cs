using System.Transactions;
using Compze.Abstractions;
using Compze.Threading.Tasks;
using Compze.Threading.ResourceAccess;

namespace Compze.Teventive.MemoryImageStateStore._private;

///<summary>The lock of each taggregate that a unit of work is changing, which makes a second unit of work that gets it for update<br/>
/// wait for the first to complete. Only the locks held or waited for are kept, not one for each taggregate of the store.</summary>
///<remarks>A lock is held from a unit of work's first get for update until its transaction completes, possibly on another thread,<br/>
/// so it is a <see cref="SemaphoreSlim"/>, the tool the locking standard gives that job.</remarks>
sealed class TaggregateUpdateLocks
{
   //todo: (Magnus, 2026-11-17) replace the SemaphoreSlim with a Compze.Threading lock owned by a transaction, whose timeout
   //   names the transaction holding it and where it took the lock, as the other Compze.Threading locks' timeouts do. An effort
   //   of its own after the spike. The waiting transaction's completion ends the wait.

   readonly IThreadShared<Dictionary<EntityId, UpdateLock>> _locksHeldOrWaitedFor = IThreadShared.New(new Dictionary<EntityId, UpdateLock>());

   ///<summary>Takes the lock of the taggregate <paramref name="id"/>, waiting while another unit of work holds it: until the lock is free,<br/>
   /// the waiting unit of work's transaction ends, which throws a <see cref="TransactionException"/>, or the caller cancels<br/>
   /// <paramref name="cancellationToken"/>, which throws an <see cref="OperationCanceledException"/>.</summary>
   internal void Take(EntityId id, CancellationToken transactionEnded, CancellationToken cancellationToken)
   {
      var updateLock = Use(id);
      using var waitEnded = CancellationTokenSource.CreateLinkedTokenSource(transactionEnded, cancellationToken);
      try
      {
         updateLock.Semaphore.Wait(waitEnded.Token);
      }
      catch(OperationCanceledException canceled)
      {
         Leave(updateLock);
         throw updateLock.WaitEnded(canceled, cancellationToken);
      }
      updateLock.ReleaseWhenTheTransactionEnds(transactionEnded);
   }

   ///<summary>As <see cref="Take"/>, holding no thread while another unit of work holds the lock.</summary>
   internal async Task TakeAsync(EntityId id, CancellationToken transactionEnded, CancellationToken cancellationToken)
   {
      var updateLock = Use(id);
      using var waitEnded = CancellationTokenSource.CreateLinkedTokenSource(transactionEnded, cancellationToken);
      try
      {
         await updateLock.Semaphore.WaitAsync(waitEnded.Token).caf();
      }
      catch(OperationCanceledException canceled)
      {
         Leave(updateLock);
         throw updateLock.WaitEnded(canceled, cancellationToken);
      }
      updateLock.ReleaseWhenTheTransactionEnds(transactionEnded);
   }

   ///<summary>The lock of the taggregate <paramref name="id"/>, counting the caller among its users, who holds it or waits for it.</summary>
   UpdateLock Use(EntityId id) => _locksHeldOrWaitedFor.Locked(locks =>
   {
      if(!locks.TryGetValue(id, out var existing)) locks[id] = existing = new UpdateLock(this, id);
      existing.Users++;
      return existing;
   });

   void Leave(UpdateLock updateLock) => _locksHeldOrWaitedFor.Locked(locks =>
   {
      if(--updateLock.Users > 0) return;
      locks.Remove(updateLock.Id);
      updateLock.Semaphore.Dispose();
   });

   ///<summary>The lock of one taggregate, kept while a unit of work holds it or waits for it.</summary>
   sealed class UpdateLock(TaggregateUpdateLocks locks, EntityId id)
   {
      readonly TaggregateUpdateLocks _locks = locks;
      internal EntityId Id { get; } = id;
      internal SemaphoreSlim Semaphore { get; } = new(1, 1);

      ///<summary>The units of work holding or waiting for this lock. Read and written only under the lock of the table of locks.</summary>
      internal int Users { get; set; }

      ///<summary>Why a wait for this lock ended unheld, with <paramref name="canceled"/>: the caller cancelled<br/>
      /// <paramref name="cancellationToken"/>, or else the waiting transaction ended.</summary>
      internal Exception WaitEnded(OperationCanceledException canceled, CancellationToken cancellationToken) =>
         cancellationToken.IsCancellationRequested
            ? new OperationCanceledException($"The wait to get taggregate {Id} for update was cancelled.", canceled, cancellationToken)
            : TransactionEndedWhileWaiting(canceled);

      TransactionException TransactionEndedWhileWaiting(Exception? cause = null) =>
         new($"The waiting transaction ended before it could get taggregate {Id} for update.", cause);

      internal void ReleaseWhenTheTransactionEnds(CancellationToken transactionEnded)
      {
         //Register also releases the lock if the transaction completed just as the semaphore admitted this waiter.
         transactionEnded.Register(Release);
         if(transactionEnded.IsCancellationRequested) throw TransactionEndedWhileWaiting();
      }

      void Release()
      {
         Semaphore.Release();
         _locks.Leave(this);
      }
   }
}
