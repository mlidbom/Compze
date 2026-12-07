using System.Transactions;
using Compze.Threading;
using Compze.Threading.ResourceAccess;

namespace Compze.Teventive.MemoryImageStateStore._private;

///<summary>Keeps a reload of the memory image state store, or its writing every taggregate anew, and its units of work apart: either waits for the<br/>
/// open units of work to complete, and a unit of work that begins meanwhile waits for it to end.</summary>
///<remarks>A unit of work's session is left when its transaction completes, possibly on another thread than the one that entered it,<br/>
/// so this counts sessions, under a lock held only while counting, instead of holding a lock for the length of a unit of work.</remarks>
sealed class UnitsOfWorkAndReloadsGate
{
   static readonly WaitTimeout ReloadTimeout = WaitTimeout.Seconds(30);

   readonly IAwaitableThreadShared<GateState> _state = IAwaitableThreadShared.New(new GateState());

   internal void EnterUnitOfWork(CancellationToken transactionEnded)
   {
      try
      {
         _state.UpdateWhen(it => !it.HoldsUnitsOfWorkBack, it => it.OpenUnitsOfWork++, cancellationToken: transactionEnded);
         transactionEnded.Register(() => _state.Update(it => it.OpenUnitsOfWork--));
         transactionEnded.ThrowIfCancellationRequested();
      }
      catch(OperationCanceledException canceled)
      {
         throw new TransactionException("The waiting transaction ended while waiting to enter the memory image state store during a reload or rewrite.", canceled);
      }
   }

   ///<summary>Runs <paramref name="work"/>, such as a reload, once no unit of work is open, holding back those that begin meanwhile.</summary>
   internal TResult WhileNoUnitOfWorkIsOpen<TResult>(Func<TResult> work)
   {
      _state.UpdateWhen(it => it.IsFree, it => it.HoldsUnitsOfWorkBack = true, timeout: ReloadTimeout);
      return WhileHoldingUnitsOfWorkBack(work);
   }

   ///<summary>Attempts to recover a stopped memory image. A caller may itself hold a unit of work, so it must never wait for the gate here.</summary>
   internal void TryRecover(Action recover)
   {
      if(!_state.TryUpdateWhen(it => it.IsFree, it => it.HoldsUnitsOfWorkBack = true, timeout: WaitTimeout.Zero)) return;
      WhileHoldingUnitsOfWorkBack(() =>
      {
         recover();
         return true;
      });
   }

   TResult WhileHoldingUnitsOfWorkBack<TResult>(Func<TResult> work)
   {
      try
      {
         return work();
      }
      finally
      {
         _state.Update(it => it.HoldsUnitsOfWorkBack = false);
      }
   }

   ///<summary>As <see cref="WhileNoUnitOfWorkIsOpen{TResult}"/>, for <paramref name="work"/> that returns nothing.</summary>
   internal void WhileNoUnitOfWorkIsOpen(Action work) => WhileNoUnitOfWorkIsOpen(() =>
   {
      work();
      return true;
   });

   sealed class GateState
   {
      internal bool IsFree => !HoldsUnitsOfWorkBack && OpenUnitsOfWork == 0;

      internal int OpenUnitsOfWork { get; set; }

      ///<summary>Whether a reload, or a write of every taggregate anew, runs, so that units of work wait.</summary>
      internal bool HoldsUnitsOfWorkBack { get; set; }
   }
}
