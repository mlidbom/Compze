using System.Diagnostics;
using System.Globalization;
using Compze.Abstractions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging.Engine.Wiring;
using Compze.Teventive.MemoryImageStateStore;
using Compze.Teventive.TaggregateStores;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.XUnit;
using static Compze.Must.MustActions;
using Compze.UnitOfWork;
using Compze.Tests.Common.Wiring;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.CQRS.MemoryImageStateStore;

///<summary>Taggregate-references, and an index defined by the taggregates' state that reads its own unit of work's changes, in a<br/>
/// memory image state store holding one vocab, "taberu". References and the index find their unit of work from the ambient transaction alone:<br/>
/// the units of work here resolve only the updater they change the vocab through.</summary>
public partial class Given_a_memory_image_state_store_with_an_index_by_question : UniversalTestBase
{
   readonly IDependencyInjectionContainer _container;
   IDependencyInjectionContainer Container => _container;
   protected EntityId VocabId { get; } = new(Guid.NewGuid());

   protected IMemoryImageStateStore MemoryImage => Container.RootResolver.Resolve<IMemoryImageStateStore>();

   protected Given_a_memory_image_state_store_with_an_index_by_question()
   {
      var builder = TestEnv.DIContainer.CreateTestingContainerBuilder();
      builder.Registrar.CurrentTestsSerializersIfNotClonedContainer().MemoryImageStateStore(store => store.Taggregate(dependencies => new StoredVocab(dependencies))
                                                 .Taggregate(dependencies => new StoredSentence(dependencies))
                                                 .Index<StoredVocab, string>(vocab => [vocab.Question]));
      builder.Registrar.LocalTessagingEngine(_ => {});
      _container = builder.Build();
      InUnitOfWorkWithItsUpdater(taggregates => StoredVocab.Create(taggregates, VocabId, "taberu"));
   }

   protected void InUnitOfWorkWithItsUpdater(Action<ITaggregateStoreUpdater> work) =>
      Container.ScopeFactory.ExecuteUnitOfWork(unitOfWork => work(unitOfWork.Resolve<ITaggregateStoreUpdater>()));

   ITaggregateStoreReader Reader => Container.RootResolver.Resolve<ITaggregateStoreReader>();

   ITaggregateIndex<StoredVocab, string> ByQuestion => Container.RootResolver.Resolve<ITaggregateIndex<StoredVocab, string>>();

   ITaggregateReference<StoredVocab> ReferenceTo(EntityId id) => Reader.Reference<StoredVocab>(id);

   IReadOnlyList<EntityId> IdsFiledUnder(string question) => [..ByQuestion.Lookup(question).Select(it => it.Id)];

   ///<summary>Runs <paramref name="read"/> on a thread of its own, with no ambient transaction flowing to it. Not a task: waiting<br/>
   /// for a task that hasn't started may run it inline, on the waiting thread, inside the transaction.</summary>
   static TResult OnAThreadOutsideTheUnitOfWork<TResult>(Func<TResult> read)
   {
      var result = default(TResult)!;
      var thread = new Thread(() => result = read());
      using(ExecutionContext.SuppressFlow()) thread.Start();
      thread.Join();
      return result;
   }

   protected override async Task DisposeAsyncInternal() => await _container.StopTheEngineAndDisposeAsync();

   public class after_three_units_of_work_each_add_a_vocab_with_the_same_question : Given_a_memory_image_state_store_with_an_index_by_question
   {
      readonly EntityId[] _firstThree = [EntityId.New(), EntityId.New(), EntityId.New()];
      readonly EntityId _fourth = EntityId.New();

      public after_three_units_of_work_each_add_a_vocab_with_the_same_question()
      {
         foreach(var id in _firstThree)
            InUnitOfWorkWithItsUpdater(taggregates => StoredVocab.Create(taggregates, id, "kuu"));
      }

      [PCT] public void the_lookup_gives_the_three() => IdsFiledUnder("kuu").Must().Satisfy(it => it.Count == 3 && _firstThree.All(it.Contains));

      public class and_a_unit_of_work_adds_a_fourth : after_three_units_of_work_each_add_a_vocab_with_the_same_question
      {
         IReadOnlyList<EntityId> _filedInsideTheUnitOfWork = [];

         public and_a_unit_of_work_adds_a_fourth() =>
            InUnitOfWorkWithItsUpdater(taggregates =>
            {
               StoredVocab.Create(taggregates, _fourth, "kuu");
               _filedInsideTheUnitOfWork = IdsFiledUnder("kuu");
            });

         [PCT] public void inside_the_unit_of_work_the_lookup_gives_all_four() => _filedInsideTheUnitOfWork.Must().Satisfy(it => it.Count == 4 && _firstThree.Append(_fourth).All(it.Contains));
         [PCT] public void after_it_commits_the_lookup_gives_all_four() => IdsFiledUnder("kuu").Must().Satisfy(it => it.Count == 4 && _firstThree.Append(_fourth).All(it.Contains));
      }
   }

   public class while_a_unit_of_work_renames_the_vocab_and_after_it_commits : Given_a_memory_image_state_store_with_an_index_by_question
   {
      readonly ITaggregateReference<StoredVocab> _referenceHeldThroughout;
      readonly IReadOnlyList<EntityId> _filedUnderTheOldQuestionInside;
      readonly IReadOnlyList<EntityId> _filedUnderTheNewQuestionInside;
      readonly IReadOnlyList<EntityId> _filedUnderTheOldQuestionOutside;
      readonly string _questionTheReferenceGaveInside;
      readonly string _questionTheReferenceGaveOutside;

      public while_a_unit_of_work_renames_the_vocab_and_after_it_commits()
      {
         _referenceHeldThroughout = ReferenceTo(VocabId);
         IReadOnlyList<EntityId> oldInside = [], newInside = [], oldOutside = [];
         string referenceInside = "", referenceOutside = "";
         InUnitOfWorkWithItsUpdater(taggregates =>
         {
            taggregates.GetForUpdate<StoredVocab>(_referenceHeldThroughout.Id).ChangeQuestion("kuu");
            oldInside = IdsFiledUnder("taberu");
            newInside = IdsFiledUnder("kuu");
            oldOutside = OnAThreadOutsideTheUnitOfWork(() => IdsFiledUnder("taberu"));
            referenceInside = _referenceHeldThroughout.Current.Question;
            referenceOutside = OnAThreadOutsideTheUnitOfWork(() => _referenceHeldThroughout.Current.Question);
         });
         (_filedUnderTheOldQuestionInside, _filedUnderTheNewQuestionInside, _filedUnderTheOldQuestionOutside) = (oldInside, newInside, oldOutside);
         (_questionTheReferenceGaveInside, _questionTheReferenceGaveOutside) = (referenceInside, referenceOutside);
      }

      [PCT] public void inside_the_unit_of_work_a_lookup_of_the_old_question_finds_nothing() => _filedUnderTheOldQuestionInside.Must().BeEmpty();
      [PCT] public void inside_the_unit_of_work_a_lookup_of_the_new_question_finds_the_vocab() => _filedUnderTheNewQuestionInside.Must().SequenceEqual([VocabId]);
      [PCT] public void outside_the_unit_of_work_a_lookup_of_the_old_question_still_finds_the_vocab() => _filedUnderTheOldQuestionOutside.Must().SequenceEqual([VocabId]);
      [PCT] public void inside_the_unit_of_work_the_reference_gives_its_copy() => _questionTheReferenceGaveInside.Must().Be("kuu");
      [PCT] public void outside_the_unit_of_work_the_reference_gives_the_committed_instance() => _questionTheReferenceGaveOutside.Must().Be("taberu");
      [PCT] public void after_the_commit_a_lookup_of_the_new_question_finds_the_vocab() => IdsFiledUnder("kuu").Must().SequenceEqual([VocabId]);
      [PCT] public void after_the_commit_a_lookup_of_the_old_question_finds_nothing() => IdsFiledUnder("taberu").Must().BeEmpty();
      [PCT] public void after_the_commit_the_reference_held_throughout_gives_the_new_committed_instance() => _referenceHeldThroughout.Current.Question.Must().Be("kuu");
   }

   public class after_a_unit_of_work_that_renamed_the_vocab_throws : Given_a_memory_image_state_store_with_an_index_by_question
   {
      public after_a_unit_of_work_that_renamed_the_vocab_throws() =>
         Invoking(() => InUnitOfWorkWithItsUpdater(taggregates =>
                 {
                    taggregates.GetForUpdate<StoredVocab>(VocabId).ChangeQuestion("kuu");
                    throw new InvalidOperationException("The unit of work fails.");
                 }))
           .Must().Throw<InvalidOperationException>();

      [PCT] public void a_lookup_of_the_old_question_finds_the_vocab() => IdsFiledUnder("taberu").Must().SequenceEqual([VocabId]);
      [PCT] public void a_lookup_of_the_new_question_finds_nothing() => IdsFiledUnder("kuu").Must().BeEmpty();
      [PCT] public void the_reference_gives_the_old_question() => ReferenceTo(VocabId).Current.Question.Must().Be("taberu");
   }

   public class after_a_unit_of_work_twice_creates_a_vocab_for_a_question_unless_one_is_filed_under_it : Given_a_memory_image_state_store_with_an_index_by_question
   {
      public after_a_unit_of_work_twice_creates_a_vocab_for_a_question_unless_one_is_filed_under_it() =>
         Container.ScopeFactory.ExecuteUnitOfWork(unitOfWork =>
         {
            var taggregates = unitOfWork.Resolve<ITaggregateStoreUpdater>();
            CreateUnlessOneIsFiledUnder("kuu");
            CreateUnlessOneIsFiledUnder("kuu");

            void CreateUnlessOneIsFiledUnder(string question)
            {
               if(ByQuestion.Lookup(question).Count == 0) StoredVocab.Create(taggregates, new EntityId(Guid.NewGuid()), question);
            }
         });

      [PCT] public void one_vocab_is_filed_under_the_question() => IdsFiledUnder("kuu").Must().HaveCount(1);
   }

   public class after_a_unit_of_work_deletes_the_vocab : Given_a_memory_image_state_store_with_an_index_by_question
   {
      readonly IReadOnlyList<EntityId> _filedUnderItsQuestionInside;

      public after_a_unit_of_work_deletes_the_vocab()
      {
         IReadOnlyList<EntityId> inside = [];
         Container.ScopeFactory.ExecuteUnitOfWork(unitOfWork =>
         {
            unitOfWork.Resolve<ITaggregateStoreUpdater>().GetForUpdate<StoredVocab>(VocabId).Delete();
            inside = IdsFiledUnder("taberu");
         });
         _filedUnderItsQuestionInside = inside;
      }

      [PCT] public void inside_the_unit_of_work_a_lookup_of_its_question_found_nothing() => _filedUnderItsQuestionInside.Must().BeEmpty();
      [PCT] public void a_lookup_of_its_question_finds_nothing() => IdsFiledUnder("taberu").Must().BeEmpty();
      [PCT] public void its_reference_throws() => Invoking(() => ReferenceTo(VocabId).Current).Must().Throw<Exception>();
   }

   public class after_looking_up_two_vocab_with_the_same_question : Given_a_memory_image_state_store_with_an_index_by_question
   {
      readonly EntityId _survivingId = EntityId.New();
      readonly IReadOnlyCollection<ITaggregateReference<StoredVocab>> _lookup;

      public after_looking_up_two_vocab_with_the_same_question()
      {
         InUnitOfWorkWithItsUpdater(taggregates => StoredVocab.Create(taggregates, _survivingId, "taberu"));
         _lookup = ByQuestion.Lookup("taberu");
      }

      [PCT] public void CurrentIfPresent_and_StillPresent_observe_the_deletion_inside_its_unit_of_work_and_after_commit()
      {
         var reference = _lookup.Single(it => it.Id == VocabId);
         var stillPresent = _lookup.StillPresent();

         InUnitOfWorkWithItsUpdater(taggregates =>
         {
            taggregates.GetForUpdate<StoredVocab>(VocabId).Delete();
            OnlyTheSurvivingVocabIsPresent();
            OnAThreadOutsideTheUnitOfWork(() => reference.CurrentIfPresent).Must().Satisfy(it => it is Option<StoredVocab>.Some);
         });
         OnlyTheSurvivingVocabIsPresent();

         void OnlyTheSurvivingVocabIsPresent()
         {
            reference.CurrentIfPresent.Must().Satisfy(it => it is Option<StoredVocab>.None);
            stillPresent.Select(it => it.Id).Must().SequenceEqual([_survivingId]);
         }
      }
   }

   public class outside_any_unit_of_work : Given_a_memory_image_state_store_with_an_index_by_question
   {
      [PCT] public void getting_the_vocab_for_update_through_an_updater_resolved_in_a_scope_throws() =>
         Invoking(() => Container.ExecuteInIsolatedScope(scope => scope.Resolve<ITaggregateStoreUpdater>().GetForUpdate<StoredVocab>(VocabId))).Must().Throw<Exception>();
   }

   public partial class when_measuring : Given_a_memory_image_state_store_with_an_index_by_question
   {
      [PCT] public void what_a_lookup_costs()
      {
         var reportFile = Environment.GetEnvironmentVariable("TAGGREGATE_STORE_MEASUREMENT_FILE");
         if(reportFile == null) return;

         var reference = ReferenceTo(VocabId);
         var byQuestion = ByQuestion; //Resolved once: resolving from the container allocates, and is no part of a lookup.
         var report = new List<string>
         {
            Measure("a lookup outside any unit of work", 20_000, () => byQuestion.Lookup("taberu")),
            Measure("a reference's Current outside any unit of work", 20_000, () => _ = reference.Current)
         };

         var sentenceId = new EntityId(Guid.NewGuid());
         InUnitOfWorkWithItsUpdater(taggregates => StoredSentence.Create(taggregates, sentenceId, "taberu"));
         InUnitOfWorkWithItsUpdater(taggregates =>
         {
            taggregates.GetForUpdate<StoredSentence>(sentenceId);
            report.Add(Measure("a lookup of vocab inside a unit of work holding only a sentence", 20_000, () => byQuestion.Lookup("taberu")));
         });

         foreach(var copiesHeld in (int[])[1, 100, 1_000])
         {
            var ids = Enumerable.Range(0, copiesHeld).Select(_ => new EntityId(Guid.NewGuid())).ToList();
            InUnitOfWorkWithItsUpdater(taggregates => ids.ForEach(id => StoredVocab.Create(taggregates, id, id.ToString())));
            InUnitOfWorkWithItsUpdater(taggregates =>
            {
               ids.ForEach(id => taggregates.GetForUpdate<StoredVocab>(id));
               report.Add(Measure($"a lookup inside a unit of work holding {copiesHeld.ToString(CultureInfo.InvariantCulture)} copies", 2_000, () => byQuestion.Lookup("taberu")));
            });
         }

         File.AppendAllLines(reportFile, report);
      }

      static string Measure(string what, int iterations, Action operation)
      {
         for(var iteration = 0; iteration < iterations / 10; iteration++) operation();
         var allocatedBefore = GC.GetAllocatedBytesForCurrentThread();
         var stopwatch = Stopwatch.StartNew();
         for(var iteration = 0; iteration < iterations; iteration++) operation();
         stopwatch.Stop();
         var allocated = GC.GetAllocatedBytesForCurrentThread() - allocatedBefore;
         return $"{what}: {stopwatch.Elapsed.TotalMicroseconds / iterations:F3} µs and {allocated / iterations:N0} B allocated, each, over {iterations:N0}";
      }
   }
}
