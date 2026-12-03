using Compze.Abstractions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Must;
using Compze.Teventive.TaggregateStores;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.Threading;
using Compze.Tests.Infrastructure.XUnit;
using Compze.xUnitMatrix;
using Xunit;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.CQRS.MemoryImageStateStore;

///<summary>The memory image state store's synchronous load, reads, units of work and disposal, each run while every thread-pool thread<br/>
/// is held (<see cref="EveryThreadPoolThreadHeld"/>): a call that finishes needs no pool thread. One that waits for one stalls whenever<br/>
/// the pool is busy, as it is under load.</summary>
///<remarks>A memory image's first load takes the storage's lock, a database process lock: a database session of its own, which the<br/>
/// memory image holds until its container is disposed.</remarks>
public partial class Given_a_memory_image_state_store_kept_in_the_domain_database
{
   static IReadOnlyList<EntityId> IdsOfTheVocabsIn(IDependencyInjectionContainer memoryImage) =>
      [..memoryImage.RootResolver.Resolve<ITaggregateStoreBulkReader>().ReferencesToAll<StoredVocab>().Select(it => it.Id)];

   ///<summary>The DbPool has reserved the domain database, and emptied it. The first memory image has started, and not used the store yet.</summary>
   public class whose_domain_database_the_DbPool_has_reserved_empty : Given_a_memory_image_state_store_kept_in_the_domain_database
   {
      ///<summary>Longer than <see cref="EveryThreadPoolThreadHeld.PatienceForACallThatNeedsNoPoolThread"/>: creating the tables takes<br/>
      /// seconds on a busy database server.</summary>
      static readonly TimeSpan PatienceForCreatingTheTables = TimeSpan.FromSeconds(30);

      public whose_domain_database_the_DbPool_has_reserved_empty()
      {
         _composition.Resolve<global::Compze.DbPool.DbPool>().ConnectionStringFor(DomainDatabase);
         _ = TheMemoryImage;
      }

      [Collection(nameof(SpecificationsHoldingEveryThreadPoolThread))]
      public class while_every_thread_pool_thread_is_held : whose_domain_database_the_DbPool_has_reserved_empty
      {
         [PCT] public void the_memory_images_synchronous_first_load_creates_its_tables_and_finds_nothing_added() =>
            EveryThreadPoolThreadHeld.Run(() => TheStoreOf(TheMemoryImage).LoadFromStorage().Added, PatienceForCreatingTheTables).Must().BeEmpty();
      }
   }

   public partial class after_a_unit_of_work_adds_a_vocab
   {
      ///<summary>The memory image that added the vocab, which holds its tables' lock.</summary>
      public class and_the_memory_image_that_added_it_keeps_running : after_a_unit_of_work_adds_a_vocab
      {
         [Collection(nameof(SpecificationsHoldingEveryThreadPoolThread))]
         public class while_every_thread_pool_thread_is_held : and_the_memory_image_that_added_it_keeps_running
         {
            [PCT] public void a_synchronous_read_gets_the_vocab() =>
               EveryThreadPoolThreadHeld.Run(() => ReaderOf(TheMemoryImage).Get<StoredVocab>(VocabId).Question).Must().Be("taberu");

            [PCT] public void a_synchronous_unit_of_work_gets_the_vocab_for_update_and_changes_its_meaning() =>
               EveryThreadPoolThreadHeld.Run(() => TheMemoryImage.ScopeFactory.ExecuteUnitOfWork(unitOfWork =>
               {
                  var vocab = unitOfWork.Resolve<ITaggregateStoreUpdater>().GetForUpdate<StoredVocab>(VocabId);
                  vocab.ChangeMeaning("to eat");
                  return vocab.Meaning;
               })).Must().Be("to eat");

            [PCT] public void a_synchronous_unit_of_work_adds_a_vocab() =>
               EveryThreadPoolThreadHeld.Run(() =>
               {
                  var newVocabId = EntityId.New();
                  InUnitOfWorkOf(TheMemoryImage, taggregates => taggregates.Add(StoredVocab.Create(newVocabId, "nomu")));
                  return ReaderOf(TheMemoryImage).Get<StoredVocab>(newVocabId).Question;
               }).Must().Be("nomu");

            [PCT] public void a_synchronous_unit_of_work_deletes_the_vocab() =>
               EveryThreadPoolThreadHeld.Run(() =>
               {
                  InUnitOfWorkOf(TheMemoryImage, taggregates => taggregates.GetForUpdate<StoredVocab>(VocabId).Delete());
                  return IdsOfTheVocabsIn(TheMemoryImage);
               }).Must().BeEmpty();

            [PCT] public void a_synchronous_bulk_read_gets_the_vocab() =>
               EveryThreadPoolThreadHeld.Run(() => IdsOfTheVocabsIn(TheMemoryImage)).Must().SequenceEqual([VocabId]);

            [PCT] public void a_synchronous_lookup_in_its_index_finds_the_vocab_by_its_question() =>
               EveryThreadPoolThreadHeld.Run(() => IdsOfTheVocabsWithTheQuestion(TheMemoryImage, "taberu")).Must().SequenceEqual([VocabId]);

            [PCT] public void a_synchronous_load_again_from_its_tables_reports_nothing_changed() =>
               EveryThreadPoolThreadHeld.Run(() => TheStoreOf(TheMemoryImage).LoadFromStorage().Changed).Must().BeEmpty();

            [PCT] public void a_synchronous_write_of_every_taggregate_anew_leaves_the_vocab_unchanged_in_its_tables() =>
               EveryThreadPoolThreadHeld.Run(() =>
               {
                  TheStoreOf(TheMemoryImage).WriteAllToStorage();
                  return TheStoreOf(TheMemoryImage).LoadFromStorage().Changed;
               }).Must().BeEmpty();

            [Skip<SqlLayer>([SqlLayer.MsSql, SqlLayer.MySql, SqlLayer.PgSql], "Stalls: DatabaseProcessLockSession.Dispose waits for the keepalive loop of the tables' lock, which ends on a pool thread. Topic 8b02c60da62a484099be31acc26b5128.")]
            [PCT] public void a_synchronous_disposal_of_the_memory_image_releases_its_tables_lock() =>
               EveryThreadPoolThreadHeld.Run(() => TheMemoryImage.Dispose());
         }
      }

      ///<summary>The memory image that added the vocab is disposed, releasing its tables' lock, and the next one is started: its first use<br/>
      /// of the store loads every taggregate, taking the tables' lock.</summary>
      public class and_the_next_memory_image_starts : after_a_unit_of_work_adds_a_vocab
      {
         public and_the_next_memory_image_starts() => TheNextMemoryImage();

         [Collection(nameof(SpecificationsHoldingEveryThreadPoolThread))]
         public class while_every_thread_pool_thread_is_held : and_the_next_memory_image_starts
         {
            [PCT] public void its_synchronous_first_load_from_its_tables_finds_the_vocab_added() =>
               EveryThreadPoolThreadHeld.Run(() => TheStoreOf(TheMemoryImage).LoadFromStorage().Added).Must().Contain(VocabId);

            [PCT] public void its_synchronous_first_read_loads_the_vocab() =>
               EveryThreadPoolThreadHeld.Run(() => ReaderOf(TheMemoryImage).Get<StoredVocab>(VocabId).Question).Must().Be("taberu");
         }
      }
   }
}
