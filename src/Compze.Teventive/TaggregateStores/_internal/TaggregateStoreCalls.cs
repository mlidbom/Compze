using Compze.Internals.Contracts;
using Compze.Internals.SystemBX;
using Compze.Threading;

namespace Compze.Teventive.TaggregateStores._internal;

///<summary>Admits one taggregate store call at a time in a <see cref="TaggregateUnitOfWork"/>.
/// A synchronous callback may make another synchronous call on its own thread.</summary>
sealed class TaggregateStoreCalls
{
   const string Overlap = "Taggregate store calls in one unit of work must be awaited one at a time. Await the current call before starting another.";
   const string AsynchronousGetInCallback = "A synchronous taggregate store callback must use GetForUpdate or TryGetForUpdate.";
   readonly IMonitor _monitor = IMonitor.New();
   bool _inUse;
   Thread? _synchronousCaller;
   bool _transactionEnded;
   readonly List<Action> _idleCallbacks = [];

   ///<summary>Enters a synchronous call. The outer call already holds the unit of work when its callback calls back into the store.</summary>
   internal IDisposable? BeginSynchronous()
   {
      using var locked = _monitor.TakeLock();
      AssertTransactionIsOpen();
      return _synchronousCaller == Thread.CurrentThread ? null : BeginOutermost(Thread.CurrentThread);
   }

   ///<summary>Reserves the unit of work across awaits. A synchronous callback cannot await a nested call.</summary>
   internal IDisposable BeginAsynchronous()
   {
      using var locked = _monitor.TakeLock();
      AssertTransactionIsOpen();
      State.Assert(_synchronousCaller != Thread.CurrentThread, () => AsynchronousGetInCallback);
      return BeginOutermost(null);
   }

   ///<summary>Preparing a transaction requires every outstanding store call to have returned.</summary>
   internal IDisposable BeginPrepare()
   {
      using var locked = _monitor.TakeLock();
      return BeginOutermost(Thread.CurrentThread);
   }

   ///<summary>Reserves the unit of work across the awaits of its asynchronous prepare, which, as <see cref="BeginPrepare"/>, requires every<br/>
   /// outstanding store call to have returned: or null when its transaction has ended, as when it rolled back, so that nothing is to be prepared.</summary>
   internal IDisposable? TryBeginAsynchronousPrepare()
   {
      using var locked = _monitor.TakeLock();
      return _transactionEnded ? null : BeginOutermost(null);
   }

   IDisposable BeginOutermost(Thread? synchronousCaller)
   {
      State.Assert(!_inUse, () => Overlap);
      _inUse = true;
      _synchronousCaller = synchronousCaller;
      return new Disposable(EndOutermost);
   }

   void EndOutermost()
   {
      List<Action> idleCallbacks;
      using(_monitor.TakeLock())
      {
         _inUse = false;
         _synchronousCaller = null;
         idleCallbacks = [.._idleCallbacks];
         _idleCallbacks.Clear();
      }
      idleCallbacks.ForEach(it => it());
   }

   ///<summary>Runs a synchronous part of the current asynchronous get that can invoke consumer code, such as a snapshot
   /// factory. Its thread may call back into the store until <paramref name="work"/> returns.</summary>
   internal TResult InSynchronousCallback<TResult>(Func<TResult> work)
   {
      using(_monitor.TakeLock())
      {
         AssertTransactionIsOpen();
         Invariant.Assert(_inUse && _synchronousCaller == null);
         _synchronousCaller = Thread.CurrentThread;
      }
      try { return work(); }
      finally
      {
         using var locked = _monitor.TakeLock();
         _synchronousCaller = null;
      }
   }

   void AssertTransactionIsOpen() => State.Assert(!_transactionEnded, () => "The transaction of this taggregate unit of work has ended.");

   ///<summary>Releases the sessions once the transaction and its last store call have both ended. A rollback may cancel
   /// a pending call on another thread.</summary>
   internal void CompleteWhenIdle(Action completeSessions)
   {
      using(_monitor.TakeLock()) _transactionEnded = true;
      OnIdle(completeSessions);
   }

   ///<summary>Runs <paramref name="action"/> once no store call is under way: now, or as the call under way ends, after what was to be done<br/>
   /// before it. The transaction can end while a call is under way on another thread, such as the asynchronous prepare, when it rolls back.</summary>
   internal void OnIdle(Action action)
   {
      using(_monitor.TakeLock())
      {
         if(_inUse)
         {
            _idleCallbacks.Add(action);
            return;
         }
      }
      action();
   }
}
