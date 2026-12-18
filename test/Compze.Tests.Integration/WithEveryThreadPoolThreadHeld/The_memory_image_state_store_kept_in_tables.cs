using Compze.Abstractions;
using Compze.DbPool;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Must;
using Compze.Teventive.TaggregateStores;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.Threading;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Tests.Integration.CQRS.MemoryImageStateStore;
using static Compze.Must.MustActions;
using Xunit;
using Compze.Sql.Testing;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.WithEveryThreadPoolThreadHeld;

///<summary>The memory image state store kept in the tables of a domain database, as its specification composes it<br/>
/// (<see cref="Given_a_memory_image_state_store_kept_in_the_domain_database"/>): each synchronous operation runs while every thread-pool<br/>
/// thread is held (<see cref="EveryThreadPoolThreadHeld"/>). One that finishes needs no pool thread. One that waits for one stalls<br/>
/// whenever the pool is busy, as it is under load.</summary>
///<remarks>A memory image's first load takes the storage's lock, a database process lock: a database session of its own, which the<br/>
/// memory image holds until its container is disposed.</remarks>
public class The_memory_image_state_store_kept_in_tables : Given_a_memory_image_state_store_kept_in_the_domain_database
{
   const string QuestionOfTheVocab = "taberu";

   static IReadOnlyList<EntityId> IdsOfTheVocabsIn(IDependencyInjectionContainer memoryImage) =>
      [..memoryImage.RootResolver.Resolve<ITaggregateStoreBulkReader>().ReferencesToAll<StoredVocab>().Select(it => it.Id)];

   public The_memory_image_state_store_kept_in_tables() {}

   protected The_memory_image_state_store_kept_in_tables(TestDatabaseSchemas schemas) : base(schemas) {}

   ///<summary>The DbPool has reserved the domain database, and emptied it. The first memory image has started, and not used the store yet.<br/>
   /// The pool leaves the schema to the memory image, as production does, whose creation of the tables this specifies.</summary>
   [Collection(nameof(SpecificationsHoldingEveryThreadPoolThread))]
   public class on_an_empty_domain_database : The_memory_image_state_store_kept_in_tables
   {
      ///<summary>Longer than <see cref="EveryThreadPoolThreadHeld.PatienceForACallThatNeedsNoPoolThread"/>: creating the tables takes<br/>
      /// seconds on a busy database server.</summary>
      static readonly TimeSpan PatienceForCreatingTheTables = TimeSpan.FromSeconds(30);

      public on_an_empty_domain_database() : base(TestDatabaseSchemas.CreatedByTheirUsers)
      {
         ReserveTheDomainDatabase();
         _ = TheMemoryImage;
      }

      [PCT] public void the_memory_images_synchronous_first_load_creates_its_tables_and_finds_nothing_added() =>
         EveryThreadPoolThreadHeld.Run(() => TheStoreOf(TheMemoryImage).LoadFromStorage().Added, PatienceForCreatingTheTables).Must().BeEmpty();
   }

   ///<summary>A unit of work of the first memory image has added a vocab.</summary>
   public class holding_a_vocab : The_memory_image_state_store_kept_in_tables
   {
      public holding_a_vocab() => InUnitOfWorkOf(TheMemoryImage, taggregates => StoredVocab.Create(taggregates, VocabId, QuestionOfTheVocab));

      ///<summary>The memory image that added the vocab, which holds its tables' lock.</summary>
      [Collection(nameof(SpecificationsHoldingEveryThreadPoolThread))]
      public class in_the_memory_image_that_added_it : holding_a_vocab
      {
         [PCT] public void a_synchronous_read_gets_the_vocab() =>
            EveryThreadPoolThreadHeld.Run(() => ReaderOf(TheMemoryImage).Get<StoredVocab>(VocabId).Question).Must().Be(QuestionOfTheVocab);

         [PCT] public void a_synchronous_bulk_read_gets_the_vocab() =>
            EveryThreadPoolThreadHeld.Run(() => IdsOfTheVocabsIn(TheMemoryImage)).Must().SequenceEqual([VocabId]);

         [PCT] public void a_synchronous_lookup_in_its_index_finds_the_vocab_by_its_question() =>
            EveryThreadPoolThreadHeld.Run(() => IdsOfTheVocabsWithTheQuestion(TheMemoryImage, QuestionOfTheVocab)).Must().SequenceEqual([VocabId]);

         [PCT] public void a_synchronous_unit_of_work_adds_a_vocab() =>
            EveryThreadPoolThreadHeld.Run(() =>
            {
               var newVocabId = EntityId.New();
               InUnitOfWorkOf(TheMemoryImage, taggregates => StoredVocab.Create(taggregates, newVocabId, "nomu"));
               return ReaderOf(TheMemoryImage).Get<StoredVocab>(newVocabId).Question;
            }).Must().Be("nomu");

         [PCT] public void a_synchronous_unit_of_work_gets_the_vocab_for_update_and_changes_its_meaning() =>
            EveryThreadPoolThreadHeld.Run(() => TheMemoryImage.ScopeFactory.ExecuteUnitOfWork(unitOfWork =>
            {
               var vocab = unitOfWork.Resolve<ITaggregateStoreUpdater>().GetForUpdate<StoredVocab>(VocabId);
               vocab.ChangeMeaning("to eat");
               return vocab.Meaning;
            })).Must().Be("to eat");

         [PCT] public void a_synchronous_unit_of_work_deletes_the_vocab() =>
            EveryThreadPoolThreadHeld.Run(() =>
            {
               InUnitOfWorkOf(TheMemoryImage, taggregates => taggregates.GetForUpdate<StoredVocab>(VocabId).Delete());
               return IdsOfTheVocabsIn(TheMemoryImage);
            }).Must().BeEmpty();

         [PCT] public void a_synchronous_load_again_from_its_tables_reports_nothing_changed() =>
            EveryThreadPoolThreadHeld.Run(() => TheStoreOf(TheMemoryImage).LoadFromStorage().Changed).Must().BeEmpty();

         [PCT] public void a_synchronous_write_of_every_taggregate_anew_leaves_the_vocab_unchanged_in_its_tables() =>
            EveryThreadPoolThreadHeld.Run(() =>
            {
               TheStoreOf(TheMemoryImage).WriteAllToStorage();
               return TheStoreOf(TheMemoryImage).LoadFromStorage().Changed;
            }).Must().BeEmpty();

         [PCT] public void synchronous_disposal_refuses_without_waiting_for_the_keepalive_loop() =>
            EveryThreadPoolThreadHeld.Run(() => Invoking(TheMemoryImage.Dispose).Must().Throw<InvalidOperationException>().Which.Message)
                                     .Must().Contain(nameof(IAsyncDisposable.DisposeAsync));
      }

      ///<summary>The memory image that added the vocab is disposed, releasing its tables' lock, and the next one is started: its first use<br/>
      /// of the store loads every taggregate, taking the tables' lock.</summary>
      [Collection(nameof(SpecificationsHoldingEveryThreadPoolThread))]
      public class in_the_next_memory_image : holding_a_vocab
      {
         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            await TheNextMemoryImageAsync();
         }

         [PCT] public void its_synchronous_first_load_from_its_tables_finds_the_vocab_added() =>
            EveryThreadPoolThreadHeld.Run(() => TheStoreOf(TheMemoryImage).LoadFromStorage().Added).Must().Contain(VocabId);

         [PCT] public void its_synchronous_first_read_loads_the_vocab() =>
            EveryThreadPoolThreadHeld.Run(() => ReaderOf(TheMemoryImage).Get<StoredVocab>(VocabId).Question).Must().Be(QuestionOfTheVocab);
      }
   }
}
