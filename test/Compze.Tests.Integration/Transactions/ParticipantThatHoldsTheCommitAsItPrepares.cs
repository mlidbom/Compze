using System.Transactions;
using Compze.Contracts;
using Compze.Threading;
using Compze.Threading.Testing;

namespace Compze.Tests.Integration.Transactions;

///<summary>A participant of the specification's own in a unit of work's transaction, which holds the commit as it prepares, until it<br/>
/// is let go: it then votes to commit, or rolls the transaction back. Enlisted after what the unit of work did, it prepares after<br/>
/// the participants that enlisted before it, such as the engine's for what the unit of work published, and before the commit.</summary>
sealed class ParticipantThatHoldsTheCommitAsItPrepares : IEnlistmentNotification
{
   readonly IThreadGate _theCommit = IThreadGate.NewClosed(WaitTimeout.Seconds(30), "TheCommitHeldAsItPrepares");
   volatile bool _rollsBack;

   internal void EnlistInTheAmbientTransaction() => Transaction.Current._assert().NotNull().EnlistVolatile(this, EnlistmentOptions.None);

   ///<summary>Completes once it holds the commit.</summary>
   internal Task HoldsTheCommitAsync() => _theCommit.AwaitQueueLengthEqualToAsync(1);

   internal void LetItCommit() => _theCommit.Open();

   internal void RollItBack()
   {
      _rollsBack = true;
      _theCommit.Open();
   }

   public void Prepare(PreparingEnlistment preparingEnlistment)
   {
      _theCommit.AwaitPassThrough();
      if(_rollsBack) preparingEnlistment.ForceRollback();
      else preparingEnlistment.Prepared();
   }

   public void Commit(Enlistment enlistment) => enlistment.Done();
   public void Rollback(Enlistment enlistment) => enlistment.Done();
   public void InDoubt(Enlistment enlistment) => enlistment.Done();
}
