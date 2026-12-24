using System.Transactions;
using Compze.Internals.Contracts;
using Compze.Threading;
using Compze.Threading.Testing;

namespace Compze.Tessaging.IntegrationSpecifications.Transactions;

///<summary>Blocks the commit during preparation until the specification calls <see cref="AllowCommit"/> or <see cref="ForceRollback"/>.<br/>
/// Enlist it after publication so that the engine prepares first.</summary>
sealed class CommitBlockingPrepareParticipant : IEnlistmentNotification
{
   readonly IThreadGate _prepareGate = IThreadGate.NewClosed(WaitTimeout.Seconds(30), "TheCommitHeldAsItPrepares");
   volatile bool _forceRollback;

   internal void EnlistInAmbientTransaction() => Transaction.Current._assert().NotNull().EnlistVolatile(this, EnlistmentOptions.None);

   ///<summary>Completes when preparation reaches the closed gate.</summary>
   internal Task AwaitBlockedPrepareAsync() => _prepareGate.AwaitQueueLengthEqualToAsync(1);

   internal void AllowCommit() => _prepareGate.Open();

   internal void ForceRollback()
   {
      _forceRollback = true;
      _prepareGate.Open();
   }

   public void Prepare(PreparingEnlistment preparingEnlistment)
   {
      _prepareGate.AwaitPassThrough();
      if(_forceRollback) preparingEnlistment.ForceRollback();
      else preparingEnlistment.Prepared();
   }

   public void Commit(Enlistment enlistment) => enlistment.Done();
   public void Rollback(Enlistment enlistment) => enlistment.Done();
   public void InDoubt(Enlistment enlistment) => enlistment.Done();
}
