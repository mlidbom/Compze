using Compze.Abstractions;
using Compze.DependencyInjection;
using Compze.Must;
using Compze.Teventive.MemoryImageStateStore;
using Compze.Teventive.TaggregateStores;
using Compze.Tests.Common.Teventive;
using Compze.Tests.Infrastructure.XUnit;
using Compze.UnitOfWork;

namespace Compze.Tests.Integration.CQRS.MemoryImageStateStore;

public partial class Given_a_memory_image_state_store_stored_in_the_domain_database
{
   int VocabVersion => GetReader(MemoryImage).Get<StoredVocab>(VocabId).Version;

   ///<summary>Changes the vocab's meaning in a unit of work, and returns the version of the tevent it publishes.</summary>
   int ChangeVocabMeaning(string meaning) => MemoryImage.ScopeFactory.ExecuteUnitOfWork(unitOfWork =>
   {
      var vocab = unitOfWork.Resolve<ITaggregateStoreUpdater>().GetForUpdate<StoredVocab>(VocabId);
      var published = new PublishedTeventRecorder(vocab);
      vocab.ChangeMeaning(meaning);
      return published.All.Single().Tevent.TaggregateVersion;
   });

   public class after_a_unit_of_work_adds_a_vocab_and_another_changes_its_meaning : Given_a_memory_image_state_store_stored_in_the_domain_database
   {
      public after_a_unit_of_work_adds_a_vocab_and_another_changes_its_meaning()
      {
         RunInUnitOfWork(MemoryImage, taggregates => StoredVocab.Create(taggregates, VocabId, "taberu"));
         ChangeVocabMeaning("to eat");
      }

      [PCT] public void the_vocab_is_at_version_2() => VocabVersion.Must().Be(2);

      public class and_the_memory_image_loads_from_its_tables_again : after_a_unit_of_work_adds_a_vocab_and_another_changes_its_meaning
      {
         readonly StorageChanges _changes;

         public and_the_memory_image_loads_from_its_tables_again() => _changes = GetStore(MemoryImage).LoadFromStorage();

         [PCT] public void the_vocab_is_still_at_version_2() => VocabVersion.Must().Be(2);
         [PCT] public void it_reports_nothing_changed() => _changes.Changed.Must().BeEmpty();
      }

      public class and_the_next_memory_image_starts : after_a_unit_of_work_adds_a_vocab_and_another_changes_its_meaning
      {
         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            await RestartMemoryImageAsync();
         }

         [PCT] public void the_vocab_is_at_version_2_there() => VocabVersion.Must().Be(2);

         public class and_a_unit_of_work_changes_its_meaning_again : and_the_next_memory_image_starts
         {
            int _teventVersion;

            protected override async Task InitializeAsyncInternal()
            {
               await base.InitializeAsyncInternal();
               _teventVersion = ChangeVocabMeaning("to dine");
            }

            [PCT] public void the_tevent_has_version_3() => _teventVersion.Must().Be(3);
            [PCT] public void the_vocab_is_at_version_3() => VocabVersion.Must().Be(3);
         }
      }

      public class and_the_memory_image_writes_every_taggregate_anew_and_the_next_one_starts : after_a_unit_of_work_adds_a_vocab_and_another_changes_its_meaning
      {
         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            GetStore(MemoryImage).WriteAllToStorage();
            await RestartMemoryImageAsync();
         }

         [PCT] public void the_vocab_is_at_version_2_there() => VocabVersion.Must().Be(2);
      }

      public class and_another_program_sets_the_version_in_its_row_back_to_1_and_the_memory_image_loads_from_its_tables_again : after_a_unit_of_work_adds_a_vocab_and_another_changes_its_meaning
      {
         readonly StorageChanges _changes;

         public and_another_program_sets_the_version_in_its_row_back_to_1_and_the_memory_image_loads_from_its_tables_again()
         {
            ExecuteScalar($"UPDATE {TaggregateTable} SET Version = 1");
            _changes = GetStore(MemoryImage).LoadFromStorage();
         }

         [PCT] public void the_vocab_is_at_the_version_its_row_holds() => VocabVersion.Must().Be(1);
         [PCT] public void it_reports_the_vocab_changed() => _changes.Changed.Must().SequenceEqual([VocabId]);
      }

      public class and_another_program_inserts_a_row_of_another_vocab_that_names_no_version_and_the_memory_image_loads_from_its_tables_again : after_a_unit_of_work_adds_a_vocab_and_another_changes_its_meaning
      {
         readonly EntityId _insertedId = new(Guid.NewGuid());

         public and_another_program_inserts_a_row_of_another_vocab_that_names_no_version_and_the_memory_image_loads_from_its_tables_again()
         {
            ExecuteScalar($"INSERT INTO {TaggregateTable} (Id, TypeId, Snapshot) SELECT @id, TypeId, @snapshot FROM {TaggregateTable}",
                          ("@id", _insertedId.Value),
                          ("@snapshot", $$"""{"Id":"{{_insertedId.Value}}","Question":"nomu","Meaning":"to drink"}"""));
            GetStore(MemoryImage).LoadFromStorage();
         }

         [PCT] public void the_inserted_vocab_is_at_version_1() => GetReader(MemoryImage).Get<StoredVocab>(_insertedId).Version.Must().Be(1);
      }
   }
}
