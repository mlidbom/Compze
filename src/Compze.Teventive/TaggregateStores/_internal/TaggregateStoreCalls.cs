using Compze.Contracts;
using Compze.Internals.SystemCE;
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
   Action? _completeSessions;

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

   IDisposable BeginOutermost(Thread? synchronousCaller)
   {
      State.Assert(!_inUse, () => Overlap);
      _inUse = true;
      _synchronousCaller = synchronousCaller;
      return new Disposable(EndOutermost);
   }

   void EndOutermost()
   {
      Action? completeSessions;
      using(_monitor.TakeLock())
      {
         _inUse = false;
         _synchronousCaller = null;
         completeSessions = _completeSessions;
         _completeSessions = null;
      }
      completeSessions?.Invoke();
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
      using(_monitor.TakeLock())
      {
         _transactionEnded = true;
         if(_inUse)
         {
            _completeSessions = completeSessions;
            return;
         }
      }
      completeSessions();
   }
}
