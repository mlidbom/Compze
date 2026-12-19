using System.Transactions;
using Compze.DependencyInjection.Abstractions;
using Compze.UnitOfWork.Specifications.Infrastructure;
using Compze.Must;
using Compze.Threading;
using Compze.Threading.Testing;

using static Compze.Must.MustActions;

namespace Compze.UnitOfWork.Specifications;

public class When_executing_a_unit_of_work
{
   [DependencyInjectionContainerMatrix]
   public void the_resolvers_Id_is_stable_within_the_unit_of_work_and_differs_between_units_of_work()
   {
      using var container = CreateContainer();

      UnitOfWorkId firstUnitOfWorkId = null!;
      container.ExecuteUnitOfWork(unitOfWork =>
      {
         firstUnitOfWorkId = unitOfWork.Id;
         unitOfWork.Id.Must().Be(firstUnitOfWorkId);
      });

      container.ExecuteUnitOfWork(unitOfWork => unitOfWork.Id.Must().NotBe(firstUnitOfWorkId));
   }

   [DependencyInjectionContainerMatrix]
   public void an_OnCommittedSuccessfully_action_runs_after_the_unit_of_work_commits_never_before()
   {
      using var container = CreateContainer();

      var hasRun = false;
      container.ExecuteUnitOfWork(unitOfWork =>
      {
         unitOfWork.OnCommittedSuccessfully(() => hasRun = true);
         hasRun.Must().BeFalse();
      });

      hasRun.Must().BeTrue();
   }

   [DependencyInjectionContainerMatrix]
   public void disposing_the_container_on_commit_does_not_make_a_committed_unit_of_work_throw()
   {
      using var container = CreateContainer();

      var result = container.ExecuteUnitOfWork(unitOfWork =>
      {
         unitOfWork.OnCommittedSuccessfully(container.Dispose);
         return "committed";
      });

      result.Must().Be("committed");
   }

   [DependencyInjectionContainerMatrix]
   public void an_OnCommittedSuccessfully_action_never_runs_when_the_unit_of_work_rolls_back()
   {
      using var container = CreateContainer();

      var hasRun = false;
      Invoking(() => container.ExecuteUnitOfWork(unitOfWork =>
              {
                 unitOfWork.OnCommittedSuccessfully(() => hasRun = true);
                 throw new Exception("roll back the unit of work");
              }))
             .Must().Throw<Exception>();

      hasRun.Must().BeFalse();
   }

   [DependencyInjectionContainerMatrix]
   public void an_OnCompleted_action_runs_when_the_unit_of_work_commits_and_when_it_rolls_back()
   {
      using var container = CreateContainer();

      var completions = 0;
      container.ExecuteUnitOfWork(unitOfWork => unitOfWork.OnCompleted(() => completions++));
      completions.Must().Be(1);

      Invoking(() => container.ExecuteUnitOfWork(unitOfWork =>
              {
                 unitOfWork.OnCompleted(() => completions++);
                 throw new Exception("roll back the unit of work");
              }))
             .Must().Throw<Exception>();
      completions.Must().Be(2);
   }

   [DependencyInjectionContainerMatrix]
   public void a_transaction_participant_refusing_to_commit_makes_it_throw_a_TransactionAbortedException_whose_message_gives_the_participants_reason()
   {
      using var container = CreateContainer();

      Invoking(() => container.ExecuteUnitOfWork(_ => Transaction.Current!.EnlistVolatile(new ParticipantRefusingToPrepare("The participant refuses to commit."), EnlistmentOptions.None)))
        .Must().Throw<TransactionAbortedException>()
        .Which.Message.Must().Contain("The participant refuses to commit.");
   }

   [DependencyInjectionContainerMatrix]
   public void inside_a_default_TransactionScope_it_says_to_start_outside_any_transaction()
   {
      using var container = CreateContainer();
      using var callersTransactionScope = new TransactionScope();

      Invoking(() => container.ExecuteUnitOfWork(_ => {}))
        .Must().Throw<InvalidOperationException>()
        .Which.Message.Must().Contain("outside any transaction");
   }

   [DependencyInjectionContainerMatrix]
   public void even_at_ReadCommitted_it_refuses_before_running_the_work_and_leaves_the_callers_transaction_free_to_commit()
   {
      using var container = CreateContainer();
      using var transaction = BeginReadCommittedTransaction();
      var ran = false;

      Invoking(() => container.ExecuteUnitOfWork(_ => { ran = true; }))
        .Must().Throw<InvalidOperationException>().Which.Message.Must().Contain("must own its transaction");

      ran.Must().BeFalse();
      transaction.Complete();
   }

   [DependencyInjectionContainerMatrix]
   public void starting_a_second_unit_of_work_inside_the_first_is_refused()
   {
      using var container = CreateContainer();
      container.ExecuteUnitOfWork(_ =>
         Invoking(() => container.ScopeFactory.ExecuteUnitOfWork(inner => inner.Id))
           .Must().Throw<InvalidOperationException>().Which.Message.Must().Contain("must own its transaction"));
   }

   [DependencyInjectionContainerMatrix]
   public async Task both_async_forms_refuse_a_ReadCommitted_transaction_before_running_the_work()
   {
      await using var container = CreateContainer();
      using var transaction = BeginReadCommittedTransaction();
      var ran = false;

      await InvokingAsync(() => container.ScopeFactory.ExecuteUnitOfWorkAsync(_ =>
      {
         ran = true;
         return Task.CompletedTask;
      })).Must().ThrowAsync<InvalidOperationException>();
      await InvokingAsync(() => container.ScopeFactory.ExecuteUnitOfWorkAsync(it =>
      {
         ran = true;
         return Task.FromResult(it.Id);
      })).Must().ThrowAsync<InvalidOperationException>();

      ran.Must().BeFalse();
      transaction.Complete();
   }

   ///<summary>Waits in real time, a tenth of a second: the timeout is .NET's own transaction timeout, which no<br/>
   /// <see cref="TimeProvider"/> can advance.</summary>
   [DependencyInjectionContainerMatrix]
   public async Task given_a_transaction_timeout_it_rolls_back_and_throws_once_its_work_runs_past_it()
   {
      await using var container = CreateContainer();
      var itsTransactionHasEnded = IThreadGate.NewOpen(WaitTimeout.Seconds(10), "ItsTransactionHasEnded");
      var committed = false;

      await InvokingAsync(() => container.ScopeFactory.ExecuteUnitOfWorkAsync(async unitOfWork =>
      {
         unitOfWork.OnCommittedSuccessfully(() => committed = true);
         unitOfWork.OnCompleted(() => itsTransactionHasEnded.AwaitPassThrough());
         await itsTransactionHasEnded.TryAwaitPassedThroughCountEqualToAsync(1, WaitTimeout.Seconds(10));
      }, transactionTimeout: TimeSpan.FromMilliseconds(100))).Must().ThrowAsync<TransactionAbortedException>();

      committed.Must().BeFalse();
   }

   static TransactionScope BeginReadCommittedTransaction() =>
      new(TransactionScopeOption.Required, new TransactionOptions { IsolationLevel = IsolationLevel.ReadCommitted }, TransactionScopeAsyncFlowOption.Enabled);

   static IDependencyInjectionContainer CreateContainer() => DependencyInjectionContainerFactory.CreateContainerBuilder().Build();

   ///<summary>A participant in a transaction that refuses, at the prepare, to let the transaction commit, giving <paramref name="reason"/>.</summary>
   class ParticipantRefusingToPrepare(string reason) : IEnlistmentNotification
   {
      readonly string _reason = reason;

      public void Prepare(PreparingEnlistment preparingEnlistment) => preparingEnlistment.ForceRollback(new InvalidOperationException(_reason));
      public void Commit(Enlistment enlistment) => enlistment.Done();
      public void Rollback(Enlistment enlistment) => enlistment.Done();
      public void InDoubt(Enlistment enlistment) => enlistment.Done();
   }
}
