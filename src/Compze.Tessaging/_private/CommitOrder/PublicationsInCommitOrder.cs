using System.Transactions;
using Compze.Contracts;
using Compze.Internals.SystemBX.TransactionsBX;

namespace Compze.Tessaging._private.CommitOrder;

///<summary>What one unit of work publishes into queues in commit order (<see cref="QueueInCommitOrder{TItem}"/>): it takes its<br/>
/// places in them as the unit of work prepares to commit, and, as the unit of work completes, commits them if it committed, or<br/>
/// withdraws them if it didn't.</summary>
///<remarks>Taking the places as the unit of work prepares is what puts them in commit order, by construction. The unit of work's<br/>
/// transaction prepares a participant like this one after every participant that writes as it prepares, such as a taggregate<br/>
/// store, and before its database commits: so after every lock the unit of work takes, and before it releases any. A unit of<br/>
/// work that waited for another's lock, such as on the same taggregate or row, takes its places after the other's. A unit of<br/>
/// work's commit hooks, by contrast, run after its database has committed, when a unit of work that waited for it may have<br/>
/// committed too, and run its hooks first.<br/>
/// It commits or withdraws its places as the transaction completes, whose status tells which, after the participants have been<br/>
/// told of its outcome.</remarks>
abstract class PublicationsInCommitOrder : VolatileTransactionParticipant
{
   ///<summary>Enlists in the ambient transaction, the unit of work's: called by whoever created it, once, as the unit of work<br/>
   /// publishes the first of what this takes places for.</summary>
   internal void EnlistInTheUnitOfWork()
   {
      var unitOfWork = Transaction.Current._assert().NotNull();
      //An ordinary volatile participant, enlisted with no options, prepares after the participants that enlist during prepare,
      //which write as they prepare, and before the database commits. A probe of System.Transactions in .NET 11 showed that
      //order, with the database's enlistment durable and with it promotable, as the database drivers' is: the participants that
      //enlist during prepare prepare, then the ordinary ones, then the database commits, then the participants are told of the
      //commit, then the transaction completes (2026-12-14).
      EnsureEnlistedInAnyAmbientTransaction();
      unitOfWork.TransactionCompleted += (_, completion) =>
      {
         if(completion.Transaction._assert().NotNull().TransactionInformation.Status == TransactionStatus.Committed) Committed();
         else DidNotCommit();
      };
   }

   ///<summary>Takes the places of what the unit of work published, in each queue it goes to, in the order it was published: from<br/>
   /// now on, nothing more can be published in it.</summary>
   protected abstract void TakeThePlaces();

   ///<summary>The unit of work committed: what it published in its places can be taken from their queues.</summary>
   protected abstract void Committed();

   ///<summary>The unit of work rolled back, or its outcome is in doubt: its places are withdrawn, if it had taken them.</summary>
   protected abstract void DidNotCommit();

   protected override void OnPrepare() => TakeThePlaces();
   protected override void OnCommit() {}
   protected override void OnRollback() {}
}
