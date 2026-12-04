using Compze.Abstractions;
using Compze.DependencyInjection;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Internals.SystemCE.TransactionsCE;
using Compze.Must;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Teventive.TaggregateStores;
using Compze.Threading;
using Compze.Threading.Testing;
using static Compze.Must.MustActions;

namespace Compze.Tests.Integration.CQRS.MemoryImageStateStore;

public partial class Given_a_memory_image_state_store_with_an_index_by_question
{
   public class during_a_consistent_read : Given_a_memory_image_state_store_with_an_index_by_question
   {
      [PCT] public async Task a_commit_waits_while_the_reader_sees_both_vocabs_and_their_index_as_they_were_before_it()
      {
         var second = EntityId.New();
         InUnitOfWorkWithItsUpdater(updater => updater.Add(StoredVocab.Create(second, "taberu")));
         var commitPrepared = IThreadGate.NewClosed(WaitTimeout.Seconds(10));
         var commitReturned = IThreadGate.NewOpen(WaitTimeout.Seconds(10));
         var writer = TaskCE.RunOnDedicatedThreadAsync(() =>
         {
            InUnitOfWorkWithItsUpdater(updater =>
            {
               updater.GetForUpdate<StoredVocab>(VocabId).ChangeQuestion("kuu");
               updater.GetForUpdate<StoredVocab>(second).ChangeQuestion("kuu");
               new VolatileLambdaTransactionParticipant(onPrepare: () => commitPrepared.AwaitPassThrough()).EnsureEnlistedInAnyAmbientTransaction();
            });
            commitReturned.AwaitPassThrough();
         });

         try
         {
            await commitPrepared.AwaitQueueLengthEqualToAsync(1);
            var before = MemoryImage.ConsistentRead(() =>
            {
               var firstQuestion = Reader.Get<StoredVocab>(VocabId).Question;
               commitPrepared.Open().AwaitPassedThroughCountEqualTo(1);
               commitReturned.TryAwaitPassedThroughCountEqualTo(1, WaitTimeout.Milliseconds(100)).Must().BeFalse();
               return (firstQuestion, ReferenceTo(second).Current.Question, ByQuestion.Lookup("taberu").Count, ByQuestion.Lookup("kuu").Count);
            });
            before.Must().Be(("taberu", "taberu", 2, 0));
         } finally
         {
            commitPrepared.Open();
            await writer;
         }

         MemoryImage.ConsistentRead(() => (Reader.Get<StoredVocab>(VocabId).Question, ReferenceTo(second).Current.Question,
                                            ByQuestion.Lookup("taberu").Count, ByQuestion.Lookup("kuu").Count)).Must().Be(("kuu", "kuu", 0, 2));
      }

      [PCT] public void reads_committed_instances_references_and_index_entries_through_uncommitted_additions_changes_and_deletions()
      {
         var removed = EntityId.New();
         var added = EntityId.New();
         InUnitOfWorkWithItsUpdater(updater => updater.Add(StoredVocab.Create(removed, "taberu")));
         var bulk = Container.RootResolver.Resolve<ITaggregateStoreBulkReader>();
         var reference = ReferenceTo(VocabId);
         InUnitOfWorkWithItsUpdater(updater =>
         {
            updater.GetForUpdate<StoredVocab>(VocabId).ChangeQuestion("kuu");
            updater.GetForUpdate<StoredVocab>(removed).Delete();
            updater.Add(StoredVocab.Create(added, "kuu"));
            var committed = MemoryImage.ConsistentRead(() =>
            {
               var question = MemoryImage.ConsistentRead(() => reference.Current.Question);
               return (question, FoundAdded: Reader.TryGet<StoredVocab>(added, out _), FoundRemoved: Reader.TryGet<StoredVocab>(removed, out _),
                       All: bulk.ReferencesToAll<StoredVocab>().Select(it => it.Id).ToHashSet(), Filed: IdsFiledUnder("taberu").ToHashSet(),
                       UnderNewQuestion: ByQuestion.Lookup("kuu").Count);
            });
            (committed.question, committed.FoundAdded, committed.FoundRemoved, committed.UnderNewQuestion).Must().Be(("taberu", false, true, 0));
            committed.All.Must().Satisfy(it => it.SetEquals(new[] { VocabId, removed }));
            committed.Filed.Must().Satisfy(it => it.SetEquals(new[] { VocabId, removed }));
            reference.Current.Question.Must().Be("kuu");
            IdsFiledUnder("kuu").ToHashSet().Must().Satisfy(it => it.SetEquals(new[] { VocabId, added }));
         });
      }

      [PCT] public void a_callback_exception_releases_the_read_and_restores_the_unit_of_works_view()
      {
         InUnitOfWorkWithItsUpdater(updater =>
         {
            updater.GetForUpdate<StoredVocab>(VocabId).ChangeQuestion("kuu");
            Invoking(() => MemoryImage.ConsistentRead<int>(() => throw new FormatException())).Must().Throw<FormatException>();
            ReferenceTo(VocabId).Current.Question.Must().Be("kuu");
         });
         MemoryImage.ConsistentRead(() => ReferenceTo(VocabId).Current.Question).Must().Be("kuu");
      }

      [PCT] public void a_consistent_read_refuses_getting_a_vocab_for_update_even_when_the_unit_of_work_already_holds_it()
      {
         InUnitOfWorkWithItsUpdater(updater =>
         {
            updater.GetForUpdate<StoredVocab>(VocabId);
            Invoking(() => MemoryImage.ConsistentRead(() => updater.GetForUpdate<StoredVocab>(VocabId))).Must().Throw<InvalidOperationException>();
         });
      }

      [PCT] public void a_consistent_read_refuses_a_new_unit_of_works_first_update()
      {
         MemoryImage.ConsistentRead(() =>
         {
            Invoking(() => InUnitOfWorkWithItsUpdater(updater => updater.Add(StoredVocab.Create(EntityId.New(), "kuu")))).Must().Throw<InvalidOperationException>();
            return ByQuestion.Lookup("kuu").Count;
         }).Must().Be(0);
      }

      [PCT] public void refuses_task_and_value_task_callbacks_before_any_of_them_runs()
      {
         var calls = 0;
         Invoking(() => MemoryImage.ConsistentRead(ReturnTask)).Must().Throw<ArgumentException>();
         Invoking(() => MemoryImage.ConsistentRead(ReturnTaskOfInt)).Must().Throw<ArgumentException>();
         Invoking(() => MemoryImage.ConsistentRead(ReturnValueTask)).Must().Throw<ArgumentException>();
         Invoking(() => MemoryImage.ConsistentRead(ReturnValueTaskOfInt)).Must().Throw<ArgumentException>();
         calls.Must().Be(0);

         Task ReturnTask() { calls++; return Task.CompletedTask; }
         Task<int> ReturnTaskOfInt() => Task.FromResult(++calls);
         ValueTask ReturnValueTask() { calls++; return ValueTask.CompletedTask; }
         ValueTask<int> ReturnValueTaskOfInt() => ValueTask.FromResult(++calls);
      }
   }
}
