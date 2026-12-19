using System.Transactions;
using Compze.Contracts;
using Compze.Threading.Tasks;

namespace Compze.TypeIdentifiers.Sql.Common._internal.SystemBX.TransactionsBX;

///<summary>The members of Compze.Internals.SystemBX's <c>TransactionScopeBX</c> that this copy of Compze.Sql and the type-id interner's<br/>
/// backends use: work in a scope that suppresses the ambient transaction, or joins it.</summary>
static class TransactionScopeBX
{
   ///<summary>The backstop timeout of a transaction that a scope begins: well above any real unit of work, so that a unit of work that a<br/>
   /// wedged thread abandoned is rolled back in bounded time, rather than at .NET's maximum of 10 minutes.</summary>
   static readonly TimeSpan DefaultTimeout = 45.Seconds();

   static readonly TransactionOptions UnitOfWorkTransactionOptions = new()
   {
      IsolationLevel = IsolationLevel.ReadCommitted,
      Timeout = DefaultTimeout
   };

   internal static void Execute(Action action, TransactionScopeOption option = TransactionScopeOption.Required) => Execute(action.ToFunc(), option);

   internal static TResult Execute<TResult>(Func<TResult> action, TransactionScopeOption option = TransactionScopeOption.Required)
   {
      using var transactionScope = NewTransactionScope(option);
      var result = action();
      CompleteAndDispose(transactionScope);
      return result;
   }

   internal static async Task SuppressAmbientAsync(Func<Task> action)
   {
      using var transactionScope = NewTransactionScope(TransactionScopeOption.Suppress);
      await action().caf();
      CompleteAndDispose(transactionScope);
   }

   internal static async Task<TResult> SuppressAmbientAsync<TResult>(Func<Task<TResult>> action)
   {
      using var transactionScope = NewTransactionScope(TransactionScopeOption.Suppress);
      var result = await action().caf();
      CompleteAndDispose(transactionScope);
      return result;
   }

   ///<summary>A scope of <paramref name="option"/>, flowing across awaits, which begins a transaction or joins the ambient one.</summary>
   ///<remarks>.NET joins an ambient transaction only at the isolation level it has, and refuses another with an<br/>
   /// <see cref="ArgumentException"/> that names neither level, so this says which levels differ, and what to do.</remarks>
   static TransactionScope NewTransactionScope(TransactionScopeOption option)
   {
      State.Assert(option != TransactionScopeOption.Required || Transaction.Current is not {} ambient || ambient.IsolationLevel == UnitOfWorkTransactionOptions.IsolationLevel,
                   $"A unit of work's transaction is at {UnitOfWorkTransactionOptions.IsolationLevel}, and there is an ambient transaction, at {Transaction.Current!.IsolationLevel}, which it would join. "
                       + $".NET joins a transaction only at its own isolation level, and a {nameof(TransactionScope)} begins one at {IsolationLevel.Serializable} unless its {nameof(TransactionOptions)} say otherwise. "
                       + $"Begin the unit of work outside that {nameof(TransactionScope)}, or begin the {nameof(TransactionScope)} at {UnitOfWorkTransactionOptions.IsolationLevel}.");
      return new TransactionScope(option, UnitOfWorkTransactionOptions, TransactionScopeAsyncFlowOption.Enabled);
   }

   ///<summary>Completes <paramref name="transactionScope"/> and disposes it, which commits the transaction when the scope began it.</summary>
   ///<remarks>A participant that refuses the commit gives .NET its reason, and .NET throws a <see cref="TransactionAbortedException"/> that<br/>
   /// says only "The transaction has aborted.", with the reason as its inner exception. The one this throws in its place says the reason too.</remarks>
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
}
