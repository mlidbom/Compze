using System.Transactions;
using Compze.Internals.Contracts;
using Compze.Internals.TransactionsBX;

namespace Compze.Tessaging._private.CommitOrder;

///<summary>Enqueues publications during transaction preparation in a <see cref="CommitOrderedQueue{TItem}"/>.<br/>
/// Transaction completion commits each queue position or withdraws it on rollback or an uncertain outcome.</summary>
///<remarks>Preparation runs after participants that write during prepare, such as a taggregate store, and before the<br/>
/// database commits. A unit of work that waited for a lock therefore enqueues after the unit of work that held it.<br/>
/// Enqueuing in commit callbacks would lose that ordering because the database releases locks before those callbacks.</remarks>
abstract class CommitOrderedPublications : VolatileTransactionParticipant
{
   ///<summary>Enlists once, on the unit of work's first publication.</summary>
   internal void EnlistInUnitOfWork()
   {
      var unitOfWork = Transaction.Current._assert().NotNull();
      //An ordinary volatile participant, enlisted with no options, prepares after the participants that enlist during prepare,
      //which write as they prepare, and before the database commits. A probe of System.Transactions in .NET 11 showed that
      //order, with the database's enlistment durable and with it promotable, as the database drivers' is: the participants that
      //enlist during prepare run first, then ordinary participants, then the database commits. Participants receive
      //commit notifications before transaction completion (2026-12-14).
      EnsureEnlistedInAnyAmbientTransaction();
      unitOfWork.TransactionCompleted += (_, completion) =>
      {
         if(completion.Transaction._assert().NotNull().TransactionInformation.Status == TransactionStatus.Committed) OnTransactionCommitted();
         else OnTransactionNotCommitted();
      };
   }

   ///<summary>Closes the batch and enqueues its items in publication order in each destination queue.</summary>
   protected abstract void EnqueuePendingPublications();

   ///<summary>Commits queue positions so that items can be dequeued in order.</summary>
   protected abstract void OnTransactionCommitted();

   ///<summary>Withdraws pending positions after a rollback or an uncertain outcome.</summary>
   protected abstract void OnTransactionNotCommitted();

   protected override void OnPrepare() => EnqueuePendingPublications();
   protected override void OnCommit() {}
   protected override void OnRollback() {}
}
