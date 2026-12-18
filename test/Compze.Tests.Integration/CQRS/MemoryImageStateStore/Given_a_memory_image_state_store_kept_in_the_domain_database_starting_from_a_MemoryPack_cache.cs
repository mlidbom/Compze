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
using System.Diagnostics;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.CQRS.MemoryImageStateStore;

///<summary>A memory image state store keeping vocabs in the tables of a domain database of the current test's persistence layer, with an index of<br/>
/// the vocabs by question, starting from a MemoryPack cache in a fresh folder of its own. Each memory image is a container of its own on the<br/>
/// database and the folder, as each start of an application is, one after the other.</summary>
public class Given_a_memory_image_state_store_kept_in_the_domain_database_starting_from_a_MemoryPack_cache : Given_a_memory_image_state_store_kept_in_the_domain_database
{
   const string TheTable = "MemoryImageStateStoreTaggregate";

   readonly DirectoryInfo _cacheFolder;

   public Given_a_memory_image_state_store_kept_in_the_domain_database_starting_from_a_MemoryPack_cache() : this(TestDatabaseSchemas.SetUpByThePool) {}

   ///<summary>The memory images on a database whose schema is set up as <paramref name="schemas"/> says.</summary>
   protected Given_a_memory_image_state_store_kept_in_the_domain_database_starting_from_a_MemoryPack_cache(TestDatabaseSchemas schemas)
      : this(schemas, TestProcessDirectory.NotYetCreatedDirectoryIn("compze-memory-image-rows-cache")) {}

   Given_a_memory_image_state_store_kept_in_the_domain_database_starting_from_a_MemoryPack_cache(TestDatabaseSchemas schemas, DirectoryInfo cacheFolder)
      : base(schemas, store => store.Taggregate(dependencies => new CachedVocab(dependencies))
                                    .Index<CachedVocab, string>(it => [it.Question])
                                    .StoredInTheDomainDatabase(rows => rows.StartingFromAMemoryPackCache(cacheFolder).ClassNamed<CachedVocab>("vocab"))) =>
      _cacheFolder = cacheFolder;

   ///<summary>Starts the next memory image, as <see cref="Given_a_memory_image_state_store_kept_in_the_domain_database.TheNextMemoryImageAsync"/> does,<br/>
   /// and has it load, as an application's start does, having forgotten which vocab snapshots were read from their JSON before.</summary>
   protected async Task StartTheNextMemoryImageAsync()
   {
      VocabSnapshotsReadFromJson.Forget(VocabId.Value);
      TheStoreOf(await TheNextMemoryImageAsync()).LoadFromStorage();
   }

   protected string TheVocabsMeaningIn(IDependencyInjectionContainer memoryImage) => ReaderOf(memoryImage).Get<CachedVocab>(VocabId).Meaning;

   ///<summary>How many times the memory images started since <see cref="StartTheNextMemoryImageAsync"/> last did read the vocab's snapshot from its JSON.</summary>
   protected int TimesTheVocabsJsonWasRead => VocabSnapshotsReadFromJson.TimesReadOf(VocabId.Value);

   protected static IReadOnlyCollection<EntityId> IdsOfTheCachedVocabsWithTheQuestion(IDependencyInjectionContainer memoryImage, string question) =>
      [..memoryImage.RootResolver.Resolve<ITaggregateIndex<CachedVocab, string>>().Lookup(question).Select(it => it.Id)];

   ///<summary>The files in the cache's folder.</summary>
   protected IReadOnlyList<string> FilesInTheCacheFolder => Directory.Exists(_cacheFolder.FullName) ? [..new DirectoryInfo(_cacheFolder.FullName).EnumerateFiles().Select(it => it.Name)] : [];

   protected void DeleteTheCacheFolder() => Directory.Delete(_cacheFolder.FullName, recursive: true);

   ///<summary>The snapshot the vocab's row holds, as another program reads it.</summary>
   protected string SnapshotInTheVocabsRow() => (string)OnTheDatabase($"SELECT Snapshot FROM {TheTable} WHERE Id = @id", ("@id", VocabId.Value))!;

   ///<summary>Writes <paramref name="snapshot"/> to the vocab's row, as another program does: a restored backup, or someone changing it by hand.</summary>
   protected void WriteToTheVocabsRow(string snapshot) => OnTheDatabase($"UPDATE {TheTable} SET Snapshot = @snapshot WHERE Id = @id", ("@id", VocabId.Value), ("@snapshot", snapshot));

   ///<summary>Runs <paramref name="sql"/>, with <paramref name="parameters"/>, on a session of its own, as another program does, and returns the first<br/>
   /// column of its first row, if any.</summary>
   protected object? OnTheDatabase(string sql, params (string Name, object Value)[] parameters)
   {
      using var session = ReservedDatabase.OpenASessionOfItsOwn();
      using var command = session.CreateCommand();
      command.CommandText = sql;
      foreach(var (name, value) in parameters)
      {
         var parameter = command.CreateParameter();
         parameter.ParameterName = name;
         parameter.Value = value;
         command.Parameters.Add(parameter);
      }

      return command.ExecuteScalar();
   }

   protected override async Task DisposeAsyncInternal()
   {
      await base.DisposeAsyncInternal();
      if(Directory.Exists(_cacheFolder.FullName)) DeleteTheCacheFolder();
   }

   public class after_a_unit_of_work_adds_a_vocab_and_the_next_memory_image_starts : Given_a_memory_image_state_store_kept_in_the_domain_database_starting_from_a_MemoryPack_cache
   {
      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         InUnitOfWorkOf(TheMemoryImage, taggregates => CachedVocab.Create(taggregates, VocabId, "taberu", "to eat"));
         await StartTheNextMemoryImageAsync();
      }

      [PCT] public void it_has_the_vocab() => TheVocabsMeaningIn(TheMemoryImage).Must().Be("to eat");

      [PCT] public void it_reads_the_vocabs_snapshot_from_its_row_since_the_cache_holds_nothing_yet() => TimesTheVocabsJsonWasRead.Must().Be(1);

      [PCT] public void the_cache_folder_holds_one_cache_file_and_no_temporary_file() =>
         FilesInTheCacheFolder.Must().Satisfy(it => it.Count == 1 && it[0].EndsWith(".load-cache", StringComparison.Ordinal));

      public class and_a_third_memory_image_starts : after_a_unit_of_work_adds_a_vocab_and_the_next_memory_image_starts
      {
         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            await StartTheNextMemoryImageAsync();
         }

         [PCT] public void it_has_the_vocab_with_its_meaning() => TheVocabsMeaningIn(TheMemoryImage).Must().Be("to eat");

         [PCT] public void it_has_the_vocab_with_its_id() => ReaderOf(TheMemoryImage).Get<CachedVocab>(VocabId).Id.Must().Be(VocabId);

         [PCT] public void it_takes_the_vocab_from_the_cache_reading_none_of_its_rows_json() => TimesTheVocabsJsonWasRead.Must().Be(0);

         [PCT] public void its_index_finds_the_vocab_by_its_question() =>
            IdsOfTheCachedVocabsWithTheQuestion(TheMemoryImage, "taberu").Must().SequenceEqual([VocabId]);

         [PCT] public void loading_from_the_tables_again_reports_nothing_changed() =>
            TheStoreOf(TheMemoryImage).LoadFromStorage().Must().Satisfy(it => it.Added.Count == 0 && it.Changed.Count == 0 && it.Removed.Count == 0);
      }

      public class and_a_unit_of_work_adds_a_synonym_of_the_vocab_and_two_more_memory_images_start : after_a_unit_of_work_adds_a_vocab_and_the_next_memory_image_starts
      {
         readonly EntityId _synonymId = new(Guid.NewGuid());

         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            InUnitOfWorkOf(TheMemoryImage, taggregates => CachedVocab.Create(taggregates, _synonymId, "kuu", "to eat", synonymOf: VocabId));
            await StartTheNextMemoryImageAsync();
            VocabSnapshotsReadFromJson.Forget(_synonymId.Value);
            await StartTheNextMemoryImageAsync();
         }

         CachedVocab TheSynonym => ReaderOf(TheMemoryImage).Get<CachedVocab>(_synonymId);

         [PCT] public void the_last_memory_image_takes_both_vocabs_from_the_cache_reading_neither_ones_row() =>
            (TimesTheVocabsJsonWasRead + VocabSnapshotsReadFromJson.TimesReadOf(_synonymId.Value)).Must().Be(0);

         [PCT] public void the_vocab_is_a_synonym_of_no_vocab() => ReaderOf(TheMemoryImage).Get<CachedVocab>(VocabId).SynonymOf.Must().BeNull();

         [PCT] public void the_synonym_has_its_id() => TheSynonym.Id.Must().Be(_synonymId);

         [PCT] public void the_synonym_is_a_synonym_of_the_vocab() => TheSynonym.SynonymOf.Must().Be(VocabId);
      }

      public class and_a_unit_of_work_changes_the_vocabs_meaning_and_a_third_memory_image_starts : after_a_unit_of_work_adds_a_vocab_and_the_next_memory_image_starts
      {
         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            InUnitOfWorkOf(TheMemoryImage, taggregates => taggregates.GetForUpdate<CachedVocab>(VocabId).ChangeMeaning("to drink"));
            await StartTheNextMemoryImageAsync();
         }

         [PCT] public void it_has_the_new_meaning() => TheVocabsMeaningIn(TheMemoryImage).Must().Be("to drink");

         [PCT] public void it_reads_the_vocabs_snapshot_from_its_row_since_the_row_changed() => TimesTheVocabsJsonWasRead.Must().Be(1);
      }

      public class and_a_unit_of_work_deletes_the_vocab_and_a_third_memory_image_starts : after_a_unit_of_work_adds_a_vocab_and_the_next_memory_image_starts
      {
         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            InUnitOfWorkOf(TheMemoryImage, taggregates => taggregates.GetForUpdate<CachedVocab>(VocabId).Delete());
            await StartTheNextMemoryImageAsync();
         }

         [PCT] public void it_has_no_such_vocab() => ReaderOf(TheMemoryImage).TryGet<CachedVocab>(VocabId, out _).Must().BeFalse();
      }

      public class and_the_memory_image_writes_every_taggregate_anew_and_a_third_memory_image_starts : after_a_unit_of_work_adds_a_vocab_and_the_next_memory_image_starts
      {
         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            TheStoreOf(TheMemoryImage).WriteAllToStorage();
            await StartTheNextMemoryImageAsync();
         }

         [PCT] public void it_takes_the_vocab_from_the_cache_since_its_row_holds_the_same_snapshot() => TimesTheVocabsJsonWasRead.Must().Be(0);
      }

      public class and_the_vocabs_row_is_changed_by_hand_and_a_third_memory_image_starts : after_a_unit_of_work_adds_a_vocab_and_the_next_memory_image_starts
      {
         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            WriteToTheVocabsRow(SnapshotInTheVocabsRow().Replace("to eat", "to EAT", StringComparison.Ordinal));
            await StartTheNextMemoryImageAsync();
         }

         [PCT] public void it_has_the_meaning_written_by_hand() => TheVocabsMeaningIn(TheMemoryImage).Must().Be("to EAT");
      }

      public class and_the_cache_folder_is_deleted_and_a_third_memory_image_starts : after_a_unit_of_work_adds_a_vocab_and_the_next_memory_image_starts
      {
         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            DeleteTheCacheFolder();
            await StartTheNextMemoryImageAsync();
         }

         [PCT] public void it_has_the_vocab_read_from_its_row() => TheVocabsMeaningIn(TheMemoryImage).Must().Be("to eat");

         [PCT] public void the_cache_folder_holds_a_cache_file_again() => FilesInTheCacheFolder.Must().HaveCount(1);
      }
   }

   public class after_a_backup_of_the_tables_is_taken_and_a_unit_of_work_changes_a_vocabs_meaning_and_the_next_memory_image_starts
      : Given_a_memory_image_state_store_kept_in_the_domain_database_starting_from_a_MemoryPack_cache
   {
      ///<summary>What the backup holds of the vocab's row: all a restore of it changes.</summary>
      string _theVocabsRowInTheBackup = null!;

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         InUnitOfWorkOf(TheMemoryImage, taggregates => CachedVocab.Create(taggregates, VocabId, "taberu", "to eat"));
         _theVocabsRowInTheBackup = SnapshotInTheVocabsRow();
         InUnitOfWorkOf(TheMemoryImage, taggregates => taggregates.GetForUpdate<CachedVocab>(VocabId).ChangeMeaning("to drink"));
         await StartTheNextMemoryImageAsync();
      }

      [PCT] public void it_has_the_new_meaning() => TheVocabsMeaningIn(TheMemoryImage).Must().Be("to drink");

      public class and_the_backup_is_restored_and_a_third_memory_image_starts
         : after_a_backup_of_the_tables_is_taken_and_a_unit_of_work_changes_a_vocabs_meaning_and_the_next_memory_image_starts
      {
         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            WriteToTheVocabsRow(_theVocabsRowInTheBackup);
            await StartTheNextMemoryImageAsync();
         }

         [PCT] public void it_has_the_meaning_the_backup_holds_not_the_one_the_cache_holds() => TheVocabsMeaningIn(TheMemoryImage).Must().Be("to eat");
      }
   }

   public class whose_first_memory_image_starts_on_tables_created_before_rows_held_the_hash_of_their_snapshot
      : Given_a_memory_image_state_store_kept_in_the_domain_database_starting_from_a_MemoryPack_cache
   {
      public whose_first_memory_image_starts_on_tables_created_before_rows_held_the_hash_of_their_snapshot() : base(TestDatabaseSchemas.CreatedByTheirUsers) {}

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         ReserveTheDomainDatabase();
         OnTheDatabase(TheTableAsAnEarlierVersionCreatedIt);
         OnTheDatabase($"INSERT INTO {TheTable} (Id, ClassName, Snapshot) VALUES (@id, 'vocab', @snapshot)",
                       ("@id", VocabId.Value),
                       ("@snapshot", $$"""{"Id":"{{VocabId.Value}}","Question":"taberu","Meaning":"to eat"}"""));
         await StartTheNextMemoryImageAsync();
      }

      [PCT] public void it_has_the_vocab_the_tables_held() => TheVocabsMeaningIn(TheMemoryImage).Must().Be("to eat");

      public class and_the_next_memory_image_starts : whose_first_memory_image_starts_on_tables_created_before_rows_held_the_hash_of_their_snapshot
      {
         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            await StartTheNextMemoryImageAsync();
         }

         [PCT] public void it_takes_the_vocab_from_the_cache_by_the_hash_the_database_computed_for_the_row_it_already_held() => TimesTheVocabsJsonWasRead.Must().Be(0);
      }

      ///<summary>The taggregate table as the store created it before its rows held the hash of their snapshot.</summary>
      static string TheTableAsAnEarlierVersionCreatedIt => TestEnv.SqlLayer switch
      {
         SqlLayer.PgSql => $"CREATE TABLE {TheTable} (Id UUID NOT NULL PRIMARY KEY, ClassName VARCHAR(400) NOT NULL, Snapshot TEXT NOT NULL)",
         SqlLayer.MsSql => $"CREATE TABLE {TheTable} (Id uniqueidentifier NOT NULL, ClassName nvarchar(400) NOT NULL, Snapshot nvarchar(max) NOT NULL, CONSTRAINT PK_{TheTable} PRIMARY KEY CLUSTERED (Id))",
         SqlLayer.MySql => $"CREATE TABLE {TheTable} (Id CHAR(36) NOT NULL, ClassName VARCHAR(400) NOT NULL, Snapshot LONGTEXT NOT NULL, PRIMARY KEY (Id)) ENGINE = InnoDB DEFAULT CHARACTER SET = utf8mb4",
         _              => throw new UnreachableException($"{TestEnv.SqlLayer} is not a {nameof(SqlLayer)}.")
      };
   }

   public class after_a_memory_image_has_loaded_a_vocab_into_the_cache : Given_a_memory_image_state_store_kept_in_the_domain_database_starting_from_a_MemoryPack_cache
   {
      const string CommittedQuestion = "the question whose acknowledgement was lost";

      [PCT] public async Task a_commit_changing_its_question_whose_outcome_is_in_doubt_is_recovered_from_its_row_not_the_cache()
      {
         Xunit.Assert.SkipUnless(TestEnv.SqlLayer == SqlLayer.MySql, "This specification interrupts MySqlConnector's commit acknowledgement.");
         InUnitOfWorkOf(TheMemoryImage, taggregates => CachedVocab.Create(taggregates, VocabId, "taberu", "to eat"));
         await StartTheNextMemoryImageAsync();

         LostCommitAcknowledgement.Of(() => InUnitOfWorkOf(TheMemoryImage, taggregates => taggregates.GetForUpdate<CachedVocab>(VocabId).ChangeQuestion(CommittedQuestion)));

         IdsOfTheCachedVocabsWithTheQuestion(TheMemoryImage, CommittedQuestion).Must().SequenceEqual([VocabId]);
      }
   }
}
