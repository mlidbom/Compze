using System.Transactions;

namespace Compze.Internals.Sql.Common._private.SystemBX.TransactionsBX;

static class TransactionBX
{
   extension(Transaction @this)
   {
      internal void OnCompleted(Action action) => @this.TransactionCompleted += (_, _) => action();
   }

   ///<summary>Asserts that the work done within the returned scope does not escalate the ambient <see cref="Transaction.Current"/><br/>
   /// to a distributed transaction, failing loud with a <see cref="TransactionEscalatedToDistributedException"/> if it does.<br/>
   /// A no-op when there is no ambient transaction.</summary>
   ///<remarks>Escalation happens when a second durable resource enlists in a transaction that began with one. The<br/>
   /// one-connection-per-transaction model (see <c>DbConnectionPool</c>) must never do this, so opening a connection is wrapped<br/>
   /// in this scope: a violation is a bug to fix, surfaced at the exact operation that caused it rather than as the runtime's<br/>
   /// generic distributed-transaction error. Detected by <see cref="TransactionInformation.DistributedIdentifier"/> going from<br/>
   /// empty to assigned across the scope - the transaction manager stamps it the moment a transaction becomes distributed.</remarks>
   internal static IDisposable NoTransactionEscalationScope(string scopeDescription)
   {
      var distributedIdentifierBefore = Transaction.Current?.TransactionInformation.DistributedIdentifier ?? Guid.Empty;
      return new Disposable(() =>
      {
         if(Transaction.Current != null
         && distributedIdentifierBefore == Guid.Empty
         && Transaction.Current.TransactionInformation.DistributedIdentifier != Guid.Empty)
            throw new TransactionEscalatedToDistributedException(scopeDescription);
      });
   }
}
