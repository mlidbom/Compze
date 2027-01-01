using Compze.Abstractions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Sql.Testing;
using Compze.Tests.Infrastructure.FileSystem;
using Compze.Teventive.MemoryImageStateStore;
using Compze.Teventive.MemoryImageStateStore.MemoryPack;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.Sql;
using Compze.Tests.Infrastructure.XUnit;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.CQRS.MemoryImageStateStore;

///<summary>A memory image state store persisting vocabs in the tables of a domain database of the current test's persistence layer, with an index of<br/>
/// the vocabs by question, starting from a MemoryPack cache in a fresh folder of its own. Each memory image is a container of its own on the<br/>
/// database and the folder, as each start of an application is, one after the other.</summary>
public class Given_a_memory_image_state_store_stored_in_the_domain_database_starting_from_a_MemoryPack_cache : Given_a_memory_image_state_store_stored_in_the_domain_database
{
   readonly DirectoryInfo _cacheFolder;

   public Given_a_memory_image_state_store_stored_in_the_domain_database_starting_from_a_MemoryPack_cache() : this(TestDatabaseSchemas.CreatedByPool) {}

   ///<summary>The memory images on a database whose schema is set up as <paramref name="schemas"/> says.</summary>
   protected Given_a_memory_image_state_store_stored_in_the_domain_database_starting_from_a_MemoryPack_cache(TestDatabaseSchemas schemas)
      : this(schemas, TestProcessDirectory.GetUnusedSubdirectoryPath("compze-memory-image-rows-cache")) {}

   Given_a_memory_image_state_store_stored_in_the_domain_database_starting_from_a_MemoryPack_cache(TestDatabaseSchemas schemas, DirectoryInfo cacheFolder)
      : base(schemas, database => database.UseMemoryPackCache(cacheFolder)
                                          .Taggregate(dependencies => new CachedVocab(dependencies))
                                          .Index<CachedVocab, string>(it => [it.Question])) =>
      _cacheFolder = cacheFolder;

   ///<summary>Starts the next memory image, as <see cref="Given_a_memory_image_state_store_stored_in_the_domain_database.RestartMemoryImageAsync"/> does,<br/>
   /// and has it load, as an application's start does, having forgotten which vocab snapshots were read from their JSON before.</summary>
   protected async Task RestartAndLoadMemoryImageAsync()
   {
      VocabSnapshotJsonReads.ResetReadCount(VocabId.Value);
      GetStore(await RestartMemoryImageAsync()).LoadFromStorage();
   }

   protected string GetVocabMeaning(IDependencyInjectionContainer memoryImage) => GetReader(memoryImage).Get<CachedVocab>(VocabId).Meaning;

   protected int GetVocabVersion(IDependencyInjectionContainer memoryImage) => GetReader(memoryImage).Get<CachedVocab>(VocabId).Version;

   ///<summary>How many times the memory images started since <see cref="RestartAndLoadMemoryImageAsync"/> last did read the vocab's snapshot from its JSON.</summary>
   protected int VocabJsonReadCount => VocabSnapshotJsonReads.GetReadCount(VocabId.Value);

   protected static IReadOnlyCollection<EntityId> GetCachedVocabIdsByQuestion(IDependencyInjectionContainer memoryImage, string question) =>
      [..memoryImage.RootResolver.Resolve<ITaggregateIndex<CachedVocab, string>>().Lookup(question).Select(it => it.Id)];

   ///<summary>The files in the cache's folder.</summary>
   protected IReadOnlyList<string> CacheFiles => Directory.Exists(_cacheFolder.FullName) ? [..new DirectoryInfo(_cacheFolder.FullName).EnumerateFiles().Select(it => it.Name)] : [];

   protected void DeleteCacheFolder() => Directory.Delete(_cacheFolder.FullName, recursive: true);

   ///<summary>The snapshot the vocab's row holds, as another program reads it.</summary>
   protected string ReadVocabSnapshot() => (string)ExecuteScalar($"SELECT Snapshot FROM {TaggregateTable} WHERE Id = @id", ("@id", VocabId.Value))!;

   ///<summary>Writes <paramref name="snapshot"/> to the vocab's row, as another program does: a restored backup, or someone changing it by hand.</summary>
   protected void WriteVocabSnapshot(string snapshot) => ExecuteScalar($"UPDATE {TaggregateTable} SET Snapshot = @snapshot WHERE Id = @id", ("@id", VocabId.Value), ("@snapshot", snapshot));

   protected override async Task DisposeAsyncInternal()
   {
      await base.DisposeAsyncInternal();
      if(Directory.Exists(_cacheFolder.FullName)) DeleteCacheFolder();
   }

   public class after_a_unit_of_work_adds_a_vocab_and_the_next_memory_image_starts : Given_a_memory_image_state_store_stored_in_the_domain_database_starting_from_a_MemoryPack_cache
   {
      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         RunInUnitOfWork(MemoryImage, taggregates => CachedVocab.Create(taggregates, VocabId, "taberu", "to eat"));
         await RestartAndLoadMemoryImageAsync();
      }

      [PCT] public void it_has_the_vocab() => GetVocabMeaning(MemoryImage).Must().Be("to eat");

      [PCT] public void it_reads_the_vocabs_snapshot_from_its_row_since_the_cache_holds_nothing_yet() => VocabJsonReadCount.Must().Be(1);

      [PCT] public void the_cache_folder_holds_one_cache_file_and_no_temporary_file() =>
         CacheFiles.Must().Satisfy(it => it.Count == 1 && it[0].EndsWith(".load-cache", StringComparison.Ordinal));

      public class and_a_third_memory_image_starts : after_a_unit_of_work_adds_a_vocab_and_the_next_memory_image_starts
      {
         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            await RestartAndLoadMemoryImageAsync();
         }

         [PCT] public void it_has_the_vocab_with_its_meaning() => GetVocabMeaning(MemoryImage).Must().Be("to eat");

         [PCT] public void it_has_the_vocab_with_the_version_its_two_tevents_gave_it() => GetVocabVersion(MemoryImage).Must().Be(2);

         [PCT] public void it_has_the_vocab_with_its_id() => GetReader(MemoryImage).Get<CachedVocab>(VocabId).Id.Must().Be(VocabId);

         [PCT] public void it_takes_the_vocab_from_the_cache_reading_none_of_its_rows_json() => VocabJsonReadCount.Must().Be(0);

         [PCT] public void its_index_finds_the_vocab_by_its_question() =>
            GetCachedVocabIdsByQuestion(MemoryImage, "taberu").Must().SequenceEqual([VocabId]);

         [PCT] public void loading_from_the_tables_again_reports_nothing_changed() =>
            GetStore(MemoryImage).LoadFromStorage().Must().Satisfy(it => it.Added.Count == 0 && it.Changed.Count == 0 && it.Removed.Count == 0);
      }

      public class and_a_unit_of_work_adds_a_synonym_of_the_vocab_and_two_more_memory_images_start : after_a_unit_of_work_adds_a_vocab_and_the_next_memory_image_starts
      {
         readonly EntityId _synonymId = new(Guid.NewGuid());

         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            RunInUnitOfWork(MemoryImage, taggregates => CachedVocab.Create(taggregates, _synonymId, "kuu", "to eat", synonymOf: VocabId));
            await RestartAndLoadMemoryImageAsync();
            VocabSnapshotJsonReads.ResetReadCount(_synonymId.Value);
            await RestartAndLoadMemoryImageAsync();
         }

         CachedVocab Synonym => GetReader(MemoryImage).Get<CachedVocab>(_synonymId);

         [PCT] public void the_last_memory_image_takes_both_vocabs_from_the_cache_reading_neither_ones_row() =>
            (VocabJsonReadCount + VocabSnapshotJsonReads.GetReadCount(_synonymId.Value)).Must().Be(0);

         [PCT] public void the_vocab_is_a_synonym_of_no_vocab() => GetReader(MemoryImage).Get<CachedVocab>(VocabId).SynonymOf.Must().BeNull();

         [PCT] public void the_synonym_has_its_id() => Synonym.Id.Must().Be(_synonymId);

         [PCT] public void the_synonym_is_a_synonym_of_the_vocab() => Synonym.SynonymOf.Must().Be(VocabId);
      }

      public class and_a_unit_of_work_changes_the_vocabs_meaning_and_a_third_memory_image_starts : after_a_unit_of_work_adds_a_vocab_and_the_next_memory_image_starts
      {
         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            RunInUnitOfWork(MemoryImage, taggregates => taggregates.GetForUpdate<CachedVocab>(VocabId).ChangeMeaning("to drink"));
            await RestartAndLoadMemoryImageAsync();
         }

         [PCT] public void it_has_the_new_meaning() => GetVocabMeaning(MemoryImage).Must().Be("to drink");

         [PCT] public void it_reads_the_vocabs_snapshot_from_its_row_since_the_row_changed() => VocabJsonReadCount.Must().Be(1);
      }

      ///<summary>The vocab's row then holds the snapshot the cache holds, and another version.</summary>
      public class and_a_unit_of_work_changes_the_vocabs_meaning_and_another_changes_it_back_and_a_third_memory_image_starts : after_a_unit_of_work_adds_a_vocab_and_the_next_memory_image_starts
      {
         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            RunInUnitOfWork(MemoryImage, taggregates => taggregates.GetForUpdate<CachedVocab>(VocabId).ChangeMeaning("to drink"));
            RunInUnitOfWork(MemoryImage, taggregates => taggregates.GetForUpdate<CachedVocab>(VocabId).ChangeMeaning("to eat"));
            await RestartAndLoadMemoryImageAsync();
         }

         [PCT] public void it_has_the_vocab_at_version_4_as_its_row_does() => GetVocabVersion(MemoryImage).Must().Be(4);

         [PCT] public async Task the_memory_image_after_it_has_the_vocab_at_version_4_from_the_cache()
         {
            await RestartAndLoadMemoryImageAsync();
            new { Version = GetVocabVersion(MemoryImage), VocabJsonReadCount }.Must().Be(new { Version = 4, VocabJsonReadCount = 0 });
         }
      }

      public class and_a_unit_of_work_deletes_the_vocab_and_a_third_memory_image_starts : after_a_unit_of_work_adds_a_vocab_and_the_next_memory_image_starts
      {
         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            RunInUnitOfWork(MemoryImage, taggregates => taggregates.GetForUpdate<CachedVocab>(VocabId).Delete());
            await RestartAndLoadMemoryImageAsync();
         }

         [PCT] public void it_has_no_such_vocab() => GetReader(MemoryImage).TryGet<CachedVocab>(VocabId, out _).Must().BeFalse();
      }

      public class and_the_memory_image_writes_every_taggregate_anew_and_a_third_memory_image_starts : after_a_unit_of_work_adds_a_vocab_and_the_next_memory_image_starts
      {
         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            GetStore(MemoryImage).WriteAllToStorage();
            await RestartAndLoadMemoryImageAsync();
         }

         [PCT] public void it_takes_the_vocab_from_the_cache_since_its_row_holds_the_same_snapshot() => VocabJsonReadCount.Must().Be(0);
      }

      public class and_the_vocabs_row_is_changed_by_hand_and_a_third_memory_image_starts : after_a_unit_of_work_adds_a_vocab_and_the_next_memory_image_starts
      {
         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            WriteVocabSnapshot(ReadVocabSnapshot().Replace("to eat", "to EAT", StringComparison.Ordinal));
            await RestartAndLoadMemoryImageAsync();
         }

         [PCT] public void it_has_the_meaning_written_by_hand() => GetVocabMeaning(MemoryImage).Must().Be("to EAT");
      }

      public class and_the_cache_folder_is_deleted_and_a_third_memory_image_starts : after_a_unit_of_work_adds_a_vocab_and_the_next_memory_image_starts
      {
         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            DeleteCacheFolder();
            await RestartAndLoadMemoryImageAsync();
         }

         [PCT] public void it_has_the_vocab_read_from_its_row() => GetVocabMeaning(MemoryImage).Must().Be("to eat");

         [PCT] public void the_cache_folder_holds_a_cache_file_again() => CacheFiles.Must().HaveCount(1);
      }
   }

   public class after_a_backup_of_the_tables_is_taken_and_a_unit_of_work_changes_a_vocabs_meaning_and_the_next_memory_image_starts
      : Given_a_memory_image_state_store_stored_in_the_domain_database_starting_from_a_MemoryPack_cache
   {
      ///<summary>What the backup holds of the vocab's row: all a restore of it changes.</summary>
      string _backupVocabRow = null!;

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         RunInUnitOfWork(MemoryImage, taggregates => CachedVocab.Create(taggregates, VocabId, "taberu", "to eat"));
         _backupVocabRow = ReadVocabSnapshot();
         RunInUnitOfWork(MemoryImage, taggregates => taggregates.GetForUpdate<CachedVocab>(VocabId).ChangeMeaning("to drink"));
         await RestartAndLoadMemoryImageAsync();
      }

      [PCT] public void it_has_the_new_meaning() => GetVocabMeaning(MemoryImage).Must().Be("to drink");

      public class and_the_backup_is_restored_and_a_third_memory_image_starts
         : after_a_backup_of_the_tables_is_taken_and_a_unit_of_work_changes_a_vocabs_meaning_and_the_next_memory_image_starts
      {
         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            WriteVocabSnapshot(_backupVocabRow);
            await RestartAndLoadMemoryImageAsync();
         }

         [PCT] public void it_has_the_meaning_the_backup_holds_not_the_one_the_cache_holds() => GetVocabMeaning(MemoryImage).Must().Be("to eat");
      }
   }

   public class after_a_memory_image_has_loaded_a_vocab_into_the_cache : Given_a_memory_image_state_store_stored_in_the_domain_database_starting_from_a_MemoryPack_cache
   {
      const string CommittedQuestion = "the question whose acknowledgement was lost";

      [PCT] public async Task a_commit_changing_its_question_whose_outcome_is_in_doubt_is_recovered_from_its_row_not_the_cache()
      {
         Xunit.Assert.SkipUnless(TestEnv.SqlLayer == SqlLayer.MySql, "This specification interrupts MySqlConnector's commit acknowledgement.");
         RunInUnitOfWork(MemoryImage, taggregates => CachedVocab.Create(taggregates, VocabId, "taberu", "to eat"));
         await RestartAndLoadMemoryImageAsync();

         LostCommitAcknowledgement.Simulate(() => RunInUnitOfWork(MemoryImage, taggregates => taggregates.GetForUpdate<CachedVocab>(VocabId).ChangeQuestion(CommittedQuestion)));

         GetCachedVocabIdsByQuestion(MemoryImage, CommittedQuestion).Must().SequenceEqual([VocabId]);
      }
   }
}
