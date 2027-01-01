using Compze.Threading.Tasks;
using System.Data.Common;
using System.Transactions;
using Compze.DependencyInjection;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.Sql;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Teventive.TaggregateStores;
using static Compze.Must.MustActions;
using Compze.UnitOfWork;

namespace Compze.Tests.Integration.CQRS.MemoryImageStateStore;

public class When_a_commit_to_the_memory_images_tables_is_in_doubt : Given_a_memory_image_state_store_stored_in_the_domain_database
{
   const string CommittedQuestion = "the question whose acknowledgement was lost";

   [PCT] public async Task the_first_index_lookup_recovers_the_committed_question_and_a_later_change_preserves_it()
   {
      AddVocab();
      ChangeQuestionWithLostCommitAcknowledgment(() => {});
      ReadStoredQuestion().Must().Be(CommittedQuestion);

      GetVocabIdsByQuestion(MemoryImage, CommittedQuestion).Must().SequenceEqual([VocabId]);
      RunInUnitOfWork(MemoryImage, updater => updater.GetForUpdate<StoredVocab>(VocabId).ChangeMeaning("a later meaning"));
      var reloaded = GetReader(await RestartMemoryImageAsync()).Get<StoredVocab>(VocabId);
      new { reloaded.Question, reloaded.Meaning }.Must().Be(new { Question = CommittedQuestion, Meaning = "a later meaning" });
   }

   [PCT] public void the_first_read_recovers_the_version_the_committed_change_gave_the_vocab()
   {
      AddVocab();
      ChangeQuestionWithLostCommitAcknowledgment(() => {});
      GetReader(MemoryImage).Get<StoredVocab>(VocabId).Version.Must().Be(2);
   }

   [PCT] public void a_rewrite_as_the_first_use_recovers_the_database_change_before_writing_every_row()
   {
      AddVocab();
      ChangeQuestionWithLostCommitAcknowledgment(() => {});
      GetStore(MemoryImage).WriteAllToStorage();
      ReadStoredQuestion().Must().Be(CommittedQuestion);
   }

   [PCT] public void a_failed_recovery_rejects_the_read_and_the_next_use_retries()
   {
      AddVocab();
      ChangeQuestionWithLostCommitAcknowledgment(() => {});
      using(InjectedDatabaseCommandFailure.FailNextCommand(ReservedDatabase, sql => sql.Contains("FROM MemoryImageStateStoreTaggregate", StringComparison.Ordinal)))
         Invoking(() => GetReader(MemoryImage).Get<StoredVocab>(VocabId)).Must().Throw<DbException>().Which.Message.Must().Contain(InjectedDatabaseCommandFailure.MissingTable);

      GetReader(MemoryImage).Get<StoredVocab>(VocabId).Question.Must().Be(CommittedQuestion);
   }

   [PCT] public async Task a_writer_already_waiting_for_the_taggregate_is_rejected_when_the_lock_is_released()
   {
      AddVocab();
      using var vocabLockAcquired = new ManualResetEventSlim();
      using var commitPermission = new ManualResetEventSlim();
      var writing = Task.RunOnDedicatedThreadAsync(() => ChangeQuestionWithLostCommitAcknowledgment(() =>
      {
         vocabLockAcquired.Set();
         if(!commitPermission.Wait(TimeSpan.FromSeconds(15))) throw new TimeoutException("The second unit of work did not reach the locked vocab.");
      }));
      try
      {
         await vocabLockAcquired.AwaitSignalOrPropagateFailureAsync(writing);
         await InvokingAsync(() => MemoryImage.ScopeFactory.ExecuteUnitOfWorkAsync(async unitOfWork =>
         {
            var waiting = unitOfWork.Resolve<ITaggregateStoreUpdater>().GetForUpdateAsync<StoredVocab>(VocabId);
            waiting.IsCompleted.Must().BeFalse();
            commitPermission.Set();
            var rejection = await InvokingAsync(async () => await waiting).Must().ThrowAsync<InvalidOperationException>();
            rejection.Which.Message.Must().Contain("in doubt");
            //This unit of work still holds the gate. An ordinary reader may not serve the old question either.
            Invoking(() => GetReader(MemoryImage).Get<StoredVocab>(VocabId)).Must().Throw<InvalidOperationException>().Which.Message.Must().Contain("in doubt");
         })).Must().ThrowAsync<TransactionAbortedException>();
      }
      finally
      {
         commitPermission.Set();
         await writing;
      }
      GetReader(MemoryImage).Get<StoredVocab>(VocabId).Question.Must().Be(CommittedQuestion);
   }

   void AddVocab()
   {
      Xunit.Assert.SkipUnless(TestEnv.SqlLayer == SqlLayer.MySql, "This specification interrupts MySqlConnector's commit acknowledgement.");
      RunInUnitOfWork(MemoryImage, updater => StoredVocab.Create(updater, VocabId, "original"));
   }

   ///<summary>Changes the vocab's question in a unit of work whose commit's acknowledgement is lost: see <see cref="LostCommitAcknowledgement"/>.</summary>
   void ChangeQuestionWithLostCommitAcknowledgment(Action onVocabLocked) =>
      LostCommitAcknowledgement.Simulate(() => RunInUnitOfWork(MemoryImage, updater =>
      {
         updater.GetForUpdate<StoredVocab>(VocabId).ChangeQuestion(CommittedQuestion);
         onVocabLocked();
      }));

   string ReadStoredQuestion()
   {
      using var connection = ReservedDatabase.OpenIndependentSession();
      using var command = connection.CreateCommand();
      command.CommandText = "SELECT JSON_UNQUOTE(JSON_EXTRACT(Snapshot, '$.Question')) FROM MemoryImageStateStoreTaggregate";
      return (string)command.ExecuteScalar()!;
   }
}
