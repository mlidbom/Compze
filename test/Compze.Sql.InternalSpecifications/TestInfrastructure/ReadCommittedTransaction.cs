using System.Transactions;

namespace Compze.Sql.InternalSpecifications.TestInfrastructure;

///<summary>A transaction such as the Compze components that store through Compze.Sql open: at read committed, flowing across awaits,<br/>
/// committed when the work returns and rolled back when it throws.</summary>
static class ReadCommittedTransaction
{
   static readonly TransactionOptions ReadCommitted = new() { IsolationLevel = IsolationLevel.ReadCommitted, Timeout = TransactionManager.DefaultTimeout };

   ///<summary>Runs <paramref name="work"/> in the transaction <paramref name="option"/> says, the ambient one if there is one unless it says<br/>
   /// otherwise, and commits it.</summary>
   internal static void Run(Action work, TransactionScopeOption option = TransactionScopeOption.Required) => Run(() =>
   {
      work();
      return 0;
   }, option);

   ///<summary>As <see cref="Run(Action, TransactionScopeOption)"/>, returning what <paramref name="work"/> returned.</summary>
   internal static TResult Run<TResult>(Func<TResult> work, TransactionScopeOption option = TransactionScopeOption.Required)
   {
      using var transaction = new TransactionScope(option, ReadCommitted, TransactionScopeAsyncFlowOption.Enabled);
      var result = work();
      transaction.Complete();
      return result;
   }
}
