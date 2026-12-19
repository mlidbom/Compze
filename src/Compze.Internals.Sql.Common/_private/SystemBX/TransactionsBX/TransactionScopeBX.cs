using System.Transactions;
using Compze.Threading.Tasks;

namespace Compze.Internals.Sql.Common._private.SystemBX.TransactionsBX;

static class TransactionScopeBX
{
   ///<summary>Runs <paramref name="action"/> outside any ambient transaction.</summary>
   internal static TResult SuppressAmbient<TResult>(Func<TResult> action)
   {
      using var transactionScope = new TransactionScope(TransactionScopeOption.Suppress, TransactionScopeAsyncFlowOption.Enabled);
      var result = action();
      transactionScope.Complete();
      return result;
   }

   ///<summary>Runs <paramref name="action"/> outside any ambient transaction, across its awaits.</summary>
   internal static async Task<TResult> SuppressAmbientAsync<TResult>(Func<Task<TResult>> action)
   {
      using var transactionScope = new TransactionScope(TransactionScopeOption.Suppress, TransactionScopeAsyncFlowOption.Enabled);
      var result = await action().caf();
      transactionScope.Complete();
      return result;
   }
}
