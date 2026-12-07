using System.Data.Common;
using System.Diagnostics;
using System.Transactions;
using Compze.DependencyInjection;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.Sql;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Teventive.TaggregateStores;
using static Compze.Must.MustActions;

namespace Compze.Tests.Integration.CQRS.MemoryImageStateStore;

public class When_a_commit_to_the_memory_images_tables_is_in_doubt : Given_a_memory_image_state_store_kept_in_the_domain_database
{
   const string CommittedQuestion = "the question whose acknowledgement was lost";

   [PCT] public void the_first_index_lookup_recovers_the_committed_question_and_a_later_change_preserves_it()
   {
      AddTheVocab();
      LoseTheAcknowledgementOfTheChange(() => {});
      QuestionInTheDatabase().Must().Be(CommittedQuestion);

      IdsOfTheVocabsWithTheQuestion(TheMemoryImage, CommittedQuestion).Must().SequenceEqual([VocabId]);
      InUnitOfWorkOf(TheMemoryImage, updater => updater.GetForUpdate<StoredVocab>(VocabId).ChangeMeaning("a later meaning"));
      var reloaded = ReaderOf(TheNextMemoryImage()).Get<StoredVocab>(VocabId);
      new { reloaded.Question, reloaded.Meaning }.Must().Be(new { Question = CommittedQuestion, Meaning = "a later meaning" });
   }

   [PCT] public void a_rewrite_as_the_first_use_recovers_the_database_change_before_writing_every_row()
   {
      AddTheVocab();
      LoseTheAcknowledgementOfTheChange(() => {});
      TheStoreOf(TheMemoryImage).WriteAllToStorage();
      QuestionInTheDatabase().Must().Be(CommittedQuestion);
   }

   [PCT] public void a_failed_recovery_refuses_the_read_and_the_next_use_retries()
   {
      AddTheVocab();
      LoseTheAcknowledgementOfTheChange(() => {});
      using(var failure = InjectedDatabaseCommandFailure.OfTheNextCommand(ReservedDatabase, sql => sql.Contains("FROM MemoryImageStateStoreTaggregate", StringComparison.Ordinal)))
         Invoking(() => ReaderOf(TheMemoryImage).Get<StoredVocab>(VocabId)).Must().Throw<DbException>().Which.Message.Must().Contain(InjectedDatabaseCommandFailure.MissingTable);

      ReaderOf(TheMemoryImage).Get<StoredVocab>(VocabId).Question.Must().Be(CommittedQuestion);
   }

   [PCT] public async Task a_writer_already_waiting_for_the_taggregate_is_refused_when_the_lock_is_released()
   {
      AddTheVocab();
      using var holdsTheVocab = new ManualResetEventSlim();
      using var mayCommit = new ManualResetEventSlim();
      var writing = TaskCE.RunOnDedicatedThreadAsync(() => LoseTheAcknowledgementOfTheChange(() =>
      {
         holdsTheVocab.Set();
         if(!mayCommit.Wait(TimeSpan.FromSeconds(15))) throw new TimeoutException("The second unit of work did not reach the locked vocab.");
      }));
      try
      {
         await holdsTheVocab.AwaitUnlessItsSetterFails(writing);
         await InvokingAsync(() => TheMemoryImage.ScopeFactory.ExecuteUnitOfWorkAsync(async unitOfWork =>
         {
            var waiting = unitOfWork.Resolve<ITaggregateStoreUpdater>().GetForUpdateAsync<StoredVocab>(VocabId);
            waiting.IsCompleted.Must().BeFalse();
            mayCommit.Set();
            var refusal = await InvokingAsync(async () => await waiting).Must().ThrowAsync<InvalidOperationException>();
            refusal.Which.Message.Must().Contain("in doubt");
            //This unit of work still holds the gate. An ordinary reader may not serve the old question either.
            Invoking(() => ReaderOf(TheMemoryImage).Get<StoredVocab>(VocabId)).Must().Throw<InvalidOperationException>().Which.Message.Must().Contain("in doubt");
         })).Must().ThrowAsync<TransactionAbortedException>();
      }
      finally
      {
         mayCommit.Set();
         await writing;
      }
      ReaderOf(TheMemoryImage).Get<StoredVocab>(VocabId).Question.Must().Be(CommittedQuestion);
   }

   void AddTheVocab()
   {
      Xunit.Assert.SkipUnless(TestEnv.SqlLayer == SqlLayer.MySql, "This specification interrupts MySqlConnector's commit acknowledgement.");
      InUnitOfWorkOf(TheMemoryImage, updater => updater.Add(StoredVocab.Create(VocabId, "original")));
   }

   ///<summary>MySqlConnector ends its Commit activity after MySQL commits, just before its Commit method returns to Compze.
   /// Failing that return makes the transaction manager deliver a real in-doubt notification. Only this call's activity is interrupted.</summary>
   void LoseTheAcknowledgementOfTheChange(Action whileHoldingTheVocab)
   {
      using var thisWrite = new Activity("Write the vocab whose commit acknowledgement is lost");
      thisWrite.Start();
      using var listener = new ActivityListener
      {
         ShouldListenTo = source => source.Name == "MySqlConnector",
         Sample = (ref ActivityCreationOptions<ActivityContext> options) =>
                     options.Name == "Commit" && options.Parent.SpanId == thisWrite.SpanId ? ActivitySamplingResult.AllData : ActivitySamplingResult.None,
         ActivityStopped = activity =>
         {
            if(activity.OperationName == "Commit" && activity.ParentSpanId == thisWrite.SpanId) throw new IOException("The commit acknowledgement was lost.");
         }
      };
      ActivitySource.AddActivityListener(listener);
      Invoking(() => InUnitOfWorkOf(TheMemoryImage, updater =>
      {
         updater.GetForUpdate<StoredVocab>(VocabId).ChangeQuestion(CommittedQuestion);
         whileHoldingTheVocab();
      })).Must().Throw<TransactionInDoubtException>();
   }

   string QuestionInTheDatabase()
   {
      using var connection = ReservedDatabase.OpenASessionOfItsOwn();
      using var command = connection.CreateCommand();
      command.CommandText = "SELECT JSON_UNQUOTE(JSON_EXTRACT(Snapshot, '$.Question')) FROM MemoryImageStateStoreTaggregate";
      return (string)command.ExecuteScalar()!;
   }
}
