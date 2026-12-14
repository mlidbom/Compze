using System.Transactions;
using Compze.Contracts;
using Compze.Threading.Tasks;
using Compze.Internals.SystemCE.TransactionsCE._private;
using Compze.SystemCE;
using JetBrains.Annotations;

namespace Compze.Internals.SystemCE.TransactionsCE;

public static class TransactionScopeCe
{
   //review: DefaultTimeout, the backstop that every unit of work but those of ExecuteAsync(action, timeout) carries, is .NET's own
   //   timeout alone, which .NET 11.0.0 can lose (dotnet/runtime#136986): an abandoned unit of work it should end then holds its
   //   connection and its locks for ever. TransactionTimeoutTimer would make it hold, at the cost of a timer for each unit of work.
   //   Left on .NET's timeout for the release of 2026-11-27, on compze-agent-rep's word.
   ///<summary>The backstop timeout carried by every unit of work created here that isn't given one of its own.</summary>
   ///<remarks>A <see cref="TransactionScope"/> only reaches a terminal state — the moment its connection is disposed and every<br/>
   /// enlisted <see cref="System.Transactions.IEnlistmentNotification"/> participant gets its commit/rollback callback — when the<br/>
   /// scope is disposed, normally on the owning thread as the <c>using</c> block exits. A thread abandoned or wedged mid-unit-of-work<br/>
   /// never disposes its scope, so nothing fires those callbacks: the enlisted connection stays open holding its locks, and every<br/>
   /// participant sits un-rolled-back. The only thread-independent escape is the transaction timeout, whose timer aborts an<br/>
   /// abandoned transaction and delivers rollback to every participant. Left unset, our <see cref="TimeSpan.Zero"/> is clamped to<br/>
   /// <see cref="System.Transactions.TransactionManager.MaximumTimeout"/> (10 minutes on this runtime) — far too long a leak. This<br/>
   /// bounds it to a value well above any real unit of work here, so a wedged one self-heals in bounded time. Clean shutdown means<br/>
   /// it is essentially never reached.</remarks>
   public static readonly TimeSpan DefaultTimeout = 45.Seconds();

   static readonly TransactionOptions UnitOfWorkTransactionOptions = UnitOfWorkTransactionOptionsTimingOutAfter(DefaultTimeout);

   public static void Execute([InstantHandle] Action action, TransactionScopeOption option = TransactionScopeOption.Required) => Execute(action.ToFunc(), option);

   public static void SuppressAmbient(Action action) => Execute(action, TransactionScopeOption.Suppress);

   public static TResult Execute<TResult>([InstantHandle] Func<TResult> action, TransactionScopeOption option = TransactionScopeOption.Required)
   {
      using var transactionScope = NewTransactionScope(option, UnitOfWorkTransactionOptions);
      var result = action();
      CompleteAndDispose(transactionScope);
      return result;
   }


   public static async Task SuppressAmbientAsync(Func<Task> action) => await ExecuteAsync(action, TransactionScopeOption.Suppress).caf();

   public static async Task ExecuteAsync([InstantHandle] Func<Task> action, TransactionScopeOption option = TransactionScopeOption.Required)
   {
      var beginsATransaction = BeginsATransaction(option);
      using var transactionScope = NewTransactionScope(option, UnitOfWorkTransactionOptions);
      await action().caf();
      if(beginsATransaction) await DoTheAsyncWorkBeforeCommitAsync().caf();
      CompleteAndDispose(transactionScope);
   }

   ///<summary>The form of <see cref="ExecuteAsync(Func{Task},TransactionScopeOption)"/> whose transaction times out after<br/>
   /// <paramref name="timeout"/> instead of <see cref="DefaultTimeout"/>: for work that runs longer by design, or must end sooner.<br/>
   /// <see cref="TransactionManager.MaximumTimeout"/> silently shortens a longer one.</summary>
   ///<remarks>The timeout holds even where .NET 11.0.0 loses a transaction's own, as it can when threads start transactions at the<br/>
   /// same moment: a timer of its own rolls the transaction back at its timeout, as .NET's would.</remarks>
   public static async Task ExecuteAsync([InstantHandle] Func<Task> action, TimeSpan timeout, TransactionScopeOption option = TransactionScopeOption.Required)
   {
      var beginsATransaction = BeginsATransaction(option);
      using var transactionScope = NewTransactionScope(option, UnitOfWorkTransactionOptionsTimingOutAfter(timeout));
      using(TransactionTimeoutTimer.For(Transaction.Current, timeout)) //Disposed before the transaction completes, as its remarks require.
      {
         await action().caf();
         if(beginsATransaction) await DoTheAsyncWorkBeforeCommitAsync().caf();
      }
      CompleteAndDispose(transactionScope);
   }

   public static async Task<TResult> SuppressAmbientAsync<TResult>([InstantHandle] Func<Task<TResult>> action) => await ExecuteAsync(action, TransactionScopeOption.Suppress).caf();
   public static async Task<TResult> ExecuteAsync<TResult>([InstantHandle] Func<Task<TResult>> action, TransactionScopeOption option = TransactionScopeOption.Required)
   {
      var beginsATransaction = BeginsATransaction(option);
      using var transactionScope = NewTransactionScope(option, UnitOfWorkTransactionOptions);
      var result = await action().caf();
      if(beginsATransaction) await DoTheAsyncWorkBeforeCommitAsync().caf();
      CompleteAndDispose(transactionScope);
      return result;
   }

   ///<summary>Whether a scope of <paramref name="option"/>, created now, begins a transaction of its own, rather than joining the ambient<br/>
   /// one or suppressing it.</summary>
   ///<remarks>Only a scope that may join the ambient transaction reads it, as <see cref="NewTransactionScope"/> does: reading<br/>
   /// <see cref="Transaction.Current"/> throws where the current scope has completed, as in work that a scope's own work started and<br/>
   /// left running, and a scope that suppresses the ambient transaction is created there without reading it.</remarks>
   static bool BeginsATransaction(TransactionScopeOption option) => option switch
   {
      TransactionScopeOption.Required => Transaction.Current == null,
      TransactionScopeOption.RequiresNew => true,
      TransactionScopeOption.Suppress => false,
      _ => throw new ArgumentOutOfRangeException(nameof(option), option, null)
   };

   ///<summary>Does the <see cref="AsyncWorkBeforeCommit"/> of the transaction the current scope began. Work that fails aborts the<br/>
   /// transaction, as a participant that refuses the commit does: see <see cref="CompleteAndDispose"/>.</summary>
   static async Task DoTheAsyncWorkBeforeCommitAsync()
   {
      try
      {
         await AsyncWorkBeforeCommit.DoAsync(Transaction.Current._assert().NotNull()).caf();
      }
      catch(Exception reason) when(reason is not TransactionAbortedException)
      {
         throw new TransactionAbortedException($"The transaction has aborted: {reason.Message}", reason);
      }
   }

   ///<summary>A scope of <paramref name="option"/>, flowing across awaits, which begins a transaction of <paramref name="options"/> or<br/>
   /// joins the ambient one.</summary>
   ///<remarks>.NET joins an ambient transaction only at the isolation level it has, and refuses another with an<br/>
   /// <see cref="ArgumentException"/> that names neither level. A <see cref="TransactionScope"/> of the caller's own begins a<br/>
   /// <see cref="IsolationLevel.Serializable"/> transaction by default, and a unit of work's is <see cref="IsolationLevel.ReadCommitted"/>,<br/>
   /// so this says which levels differ, and what to do.</remarks>
   static TransactionScope NewTransactionScope(TransactionScopeOption option, TransactionOptions options)
   {
      State.Assert(option != TransactionScopeOption.Required || Transaction.Current is not {} ambient || ambient.IsolationLevel == options.IsolationLevel,
                   $"A unit of work's transaction is at {options.IsolationLevel}, and there is an ambient transaction, at {Transaction.Current!.IsolationLevel}, which it would join. "
                       + $".NET joins a transaction only at its own isolation level, and a {nameof(TransactionScope)} begins one at {IsolationLevel.Serializable} unless its {nameof(TransactionOptions)} say otherwise. "
                       + $"Begin the unit of work outside that {nameof(TransactionScope)}, or begin the {nameof(TransactionScope)} at {options.IsolationLevel}.");
      return new TransactionScope(option, options, TransactionScopeAsyncFlowOption.Enabled);
   }

   ///<summary>Completes <paramref name="transactionScope"/> and disposes it, which commits the transaction when the scope began it.</summary>
   ///<remarks>A participant that refuses the commit, as a taggregate store refuses a unit of work in which a publish failed, gives .NET its<br/>
   /// reason, and .NET throws a <see cref="TransactionAbortedException"/> that says only "The transaction has aborted.", with the reason as<br/>
   /// its inner exception. The one this throws in its place says the reason too, and keeps it as its inner exception.</remarks>
   static void CompleteAndDispose(TransactionScope transactionScope)
   {
      transactionScope.Complete();
      try
      {
         transactionScope.Dispose();
      }
      catch(TransactionAbortedException aborted) when(aborted.InnerException is {} reason)
      {
         throw new TransactionAbortedException($"The transaction has aborted: {reason.Message}", reason);
      }
   }

   static TransactionOptions UnitOfWorkTransactionOptionsTimingOutAfter(TimeSpan timeout) => new()
   {
      IsolationLevel = IsolationLevel.ReadCommitted,
      Timeout = timeout
   };
}
