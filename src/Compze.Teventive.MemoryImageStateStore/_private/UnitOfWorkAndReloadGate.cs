using System.Transactions;
using Compze.Threading;
using Compze.Threading.ResourceAccess;

namespace Compze.Teventive.MemoryImageStateStore._private;

///<summary>Prevents a reload or a full rewrite from overlapping a unit of work. Both operations wait for the<br/>
/// open units of work to complete, and a unit of work that starts meanwhile waits for it to end.</summary>
///<remarks>A unit of work's session is left when its transaction completes, possibly on another thread than the one that entered it,<br/>
/// so this counts sessions, under a lock held only while counting, instead of holding a lock for the length of a unit of work.</remarks>
sealed class UnitOfWorkAndReloadGate
{
   static readonly WaitTimeout ReloadTimeout = WaitTimeout.Seconds(30);

   readonly IAwaitableThreadShared<GateState> _state = IAwaitableThreadShared.New(new GateState());

   internal void EnterUnitOfWork(CancellationToken transactionEnded)
   {
      //todo: The caller of the store can't cancel this wait: it ends only with a reload or rewrite, or with the transaction. A token
      //   would be part of the public API, on the call that first uses the store in a unit of work. No application has needed it yet.
      try
      {
         _state.UpdateWhen(it => !it.AreUnitsOfWorkBlocked, it => it.OpenUnitsOfWork++, cancellationToken: transactionEnded);
         transactionEnded.Register(() => _state.Update(it => it.OpenUnitsOfWork--));
         transactionEnded.ThrowIfCancellationRequested();
      }
      catch(OperationCanceledException canceled)
      {
         throw new TransactionException("The waiting transaction ended while waiting to enter the memory image state store during a reload or rewrite.", canceled);
      }
   }

   ///<summary>Runs <paramref name="work"/>, such as a reload, once no unit of work is open, blocking new units of work until it finishes.</summary>
   internal TResult RunExclusively<TResult>(Func<TResult> work)
   {
      _state.UpdateWhen(it => it.IsFree, it => it.AreUnitsOfWorkBlocked = true, timeout: ReloadTimeout);
      return RunWithUnitsOfWorkBlocked(work);
   }

   ///<summary>Attempts to recover a stopped memory image. A caller may itself hold a unit of work, so it must never wait for the gate here.</summary>
   internal void TryRecover(Action recover)
   {
      if(!_state.TryUpdateWhen(it => it.IsFree, it => it.AreUnitsOfWorkBlocked = true, timeout: WaitTimeout.Zero)) return;
      RunWithUnitsOfWorkBlocked(recover.ToFunc());
   }

   TResult RunWithUnitsOfWorkBlocked<TResult>(Func<TResult> work)
   {
      try
      {
         return work();
      }
      finally
      {
         _state.Update(it => it.AreUnitsOfWorkBlocked = false);
      }
   }

   sealed class GateState
   {
      internal bool IsFree => !AreUnitsOfWorkBlocked && OpenUnitsOfWork == 0;

      internal int OpenUnitsOfWork { get; set; }

      ///<summary>Whether a reload, or a write of every taggregate anew, runs, so that units of work wait.</summary>
      internal bool AreUnitsOfWorkBlocked { get; set; }
   }
}
