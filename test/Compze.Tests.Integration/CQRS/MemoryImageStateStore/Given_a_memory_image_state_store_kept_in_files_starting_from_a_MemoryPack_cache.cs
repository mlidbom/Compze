using Compze.Abstractions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Tests.Infrastructure.FileSystem;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.SystemBX.CollectionsBX.GenericBX;
using Compze.Tessaging.Engine.Wiring;
using Compze.Teventive.MemoryImageStateStore;
using Compze.Teventive.MemoryImageStateStore.MemoryPack;
using Compze.Teventive.TaggregateStores;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.XUnit;
using static Compze.Must.MustActions;
using Compze.UnitOfWork;
using Compze.Tests.Common.Wiring;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.CQRS.MemoryImageStateStore;

///<summary>A memory image state store keeping vocabs in JSON files, in a fresh folder of its own, starting from a MemoryPack cache. Each store<br/>
/// started is a container of its own on the same folder, as each start of an application is.</summary>
public class Given_a_memory_image_state_store_kept_in_files_starting_from_a_MemoryPack_cache : UniversalTestBase
{
   readonly List<IDependencyInjectionContainer> _containers = [];
   readonly DirectoryInfo _folder = TestProcessDirectory.NotYetCreatedDirectoryIn("compze-state-store-memorypack-cache");
   bool _keepsVocabsWithTags;
   IDependencyInjectionContainer? _store;

   EntityId VocabId { get; } = new(Guid.NewGuid());

   string VocabFile => Path.Combine(_folder.FullName, "vocab", VocabId.Value.ToString("N")[..2], $"{VocabId.Value}.json");

   string StoresOwnFolder => Path.Combine(_folder.FullName, ".state-store");

   ///<summary>Every file in the store's own folder but its lock's and its open marker's.</summary>
   IReadOnlyList<string> FilesInTheStoresOwnFolder => Directory.Exists(StoresOwnFolder) ? [..new DirectoryInfo(StoresOwnFolder).EnumerateFiles().Select(it => it.Name).Where(it => !TheStoresLockAndOpenMarker.Include(it))] : [];

   ///<summary>The store last started.</summary>
   IDependencyInjectionContainer Store => _store!;

   ITaggregateStoreReader Reader => Store.RootResolver.Resolve<ITaggregateStoreReader>();

   IReadOnlyList<Guid> IdsOfAllVocabs => [..Store.RootResolver.Resolve<ITaggregateStoreBulkReader>().ReferencesToAll<CachedVocab>().Select(it => it.Id.Value).Order()];

   ///<summary>Disposes the store started last, if any, as a process does as it ends, and starts another on the folder, as the next process<br/>
   /// does, and has it load the files, as its first use does: one memory image at a time uses a store's files.</summary>
   async Task StartAStoreAsync()
   {
      if(_store != null)
      {
         await _store.StopTheEngineAndDisposeAsync();
         _containers.Remove(_store);
      }

      var builder = TestEnv.DIContainer.CreateTestingContainerBuilder();
      builder.Registrar.CurrentTestsSerializersIfNotClonedContainer().MemoryImageStateStore(store =>
      {
         if(_keepsVocabsWithTags)
            store.Taggregate(dependencies => new CachedVocabWithTags(dependencies))
                 .StoredInJsonFiles(_folder, files => files.StartingFromAMemoryPackCache().FolderOf<CachedVocabWithTags>("vocab"));
         else
            store.Taggregate(dependencies => new CachedVocab(dependencies))
                 .StoredInJsonFiles(_folder, files => files.StartingFromAMemoryPackCache().FolderOf<CachedVocab>("vocab"));
      });
      builder.Registrar.LocalTessagingEngine(_ => {});
      _store = builder.Build();
      _containers.Add(_store);
      LoadTheFiles();

      void LoadTheFiles()
      {
         var bulkReader = Store.RootResolver.Resolve<ITaggregateStoreBulkReader>();
         _ = _keepsVocabsWithTags ? bulkReader.ReferencesToAll<CachedVocabWithTags>().Count : bulkReader.ReferencesToAll<CachedVocab>().Count;
      }
   }

   void InUnitOfWork(Action<ITaggregateStoreUpdater> work) =>
      Store.ScopeFactory.ExecuteUnitOfWork(unitOfWork => work(unitOfWork.Resolve<ITaggregateStoreUpdater>()));

   ///<summary>Changes the vocab's meaning in its file behind the store, as another program could, to text of the same length.</summary>
   void ChangeTheMeaningInTheVocabsFile(bool keepingItsLastWriteTime)
   {
      var lastWriteTime = File.GetLastWriteTimeUtc(VocabFile);
      File.WriteAllText(VocabFile, File.ReadAllText(VocabFile).Replace("\"to eat\"", "\"to EAT\"", StringComparison.Ordinal));
      File.SetLastWriteTimeUtc(VocabFile, keepingItsLastWriteTime ? lastWriteTime : lastWriteTime.AddMinutes(1));
   }

   protected override async Task DisposeAsyncInternal()
   {
      foreach(var container in _containers) await container.StopTheEngineAndDisposeAsync();
      if(_folder.Exists) _folder.Delete(recursive: true);
   }

   public class after_a_store_adds_a_vocab_and_a_second_store_starts_on_the_folder : Given_a_memory_image_state_store_kept_in_files_starting_from_a_MemoryPack_cache
   {
      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         await StartAStoreAsync();
         InUnitOfWork(taggregates => CachedVocab.Create(taggregates, VocabId, "taberu", "to eat"));
         await StartAStoreAsync();
      }

      [PCT] public void the_second_store_has_the_vocab() => Reader.Get<CachedVocab>(VocabId).Meaning.Must().Be("to eat");

      [PCT] public void the_stores_own_folder_holds_one_cache_file_and_no_temporary_file() =>
         FilesInTheStoresOwnFolder.Must().Satisfy(it => it.Count == 1 && !it[0].EndsWith(".being-written", StringComparison.Ordinal));

      public class and_the_vocabs_file_changes_behind_the_stores_keeping_its_length_and_last_write_time : after_a_store_adds_a_vocab_and_a_second_store_starts_on_the_folder
      {
         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            ChangeTheMeaningInTheVocabsFile(keepingItsLastWriteTime: true);
            await StartAStoreAsync();
         }

         [PCT] public void a_third_store_has_the_meaning_the_cache_holds_since_it_didnt_read_the_file() => Reader.Get<CachedVocab>(VocabId).Meaning.Must().Be("to eat");
      }

      public class and_the_vocabs_file_changes_behind_the_stores_with_a_new_last_write_time : after_a_store_adds_a_vocab_and_a_second_store_starts_on_the_folder
      {
         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            ChangeTheMeaningInTheVocabsFile(keepingItsLastWriteTime: false);
            await StartAStoreAsync();
         }

         [PCT] public void a_third_store_reads_the_changed_file() => Reader.Get<CachedVocab>(VocabId).Meaning.Must().Be("to EAT");
      }

      public class and_the_second_store_adds_another_vocab : after_a_store_adds_a_vocab_and_a_second_store_starts_on_the_folder
      {
         readonly EntityId _otherVocabId = new(Guid.NewGuid());

         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            InUnitOfWork(taggregates => CachedVocab.Create(taggregates, _otherVocabId, "nomu", "to drink"));
            await StartAStoreAsync();
         }

         [PCT] public void a_third_store_has_both_vocabs() => IdsOfAllVocabs.Must().SequenceEqual(new[] { VocabId.Value, _otherVocabId.Value }.Order());
      }

      public class and_the_second_store_deletes_the_vocab : after_a_store_adds_a_vocab_and_a_second_store_starts_on_the_folder
      {
         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            InUnitOfWork(taggregates => taggregates.GetForUpdate<CachedVocab>(VocabId).Delete());
            await StartAStoreAsync();
         }

         [PCT] public void a_third_store_has_no_vocab() => IdsOfAllVocabs.Must().BeEmpty();
      }

      public class and_the_vocabs_file_changes_behind_the_stores_keeping_its_length_and_last_write_time_and_a_store_keeping_vocabs_with_tags_starts
         : after_a_store_adds_a_vocab_and_a_second_store_starts_on_the_folder
      {
         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            ChangeTheMeaningInTheVocabsFile(keepingItsLastWriteTime: true);
            _keepsVocabsWithTags = true;
            await StartAStoreAsync();
         }

         [PCT] public void it_reads_the_file_since_the_cache_holds_snapshots_of_another_shape() => Reader.Get<CachedVocabWithTags>(VocabId).Meaning.Must().Be("to EAT");

         [PCT] public void the_stores_own_folder_still_holds_one_cache_file() => FilesInTheStoresOwnFolder.Must().HaveCount(1);
      }
   }

   public class after_a_store_adds_a_vocab_and_a_synonym_of_it_and_two_more_stores_start_on_the_folder : Given_a_memory_image_state_store_kept_in_files_starting_from_a_MemoryPack_cache
   {
      readonly EntityId _synonymId = new(Guid.NewGuid());
      readonly ImmutableValueEqualityList<string> _examples = ["pan o taberu", "gohan o taberu", "gohan o taberu"];
      readonly ImmutableValueEqualityList<EntityId> _deckIds = [new(Guid.NewGuid()), new(Guid.NewGuid())];

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         await StartAStoreAsync();
         InUnitOfWork(taggregates =>
         {
            CachedVocab.Create(taggregates, VocabId, "taberu", "to eat", examples: _examples, deckIds: _deckIds);
            CachedVocab.Create(taggregates, _synonymId, "kuu", "to eat", synonymOf: VocabId, deckIds: []);
         });
         await StartAStoreAsync();
         VocabSnapshotsReadFromJson.Forget(VocabId.Value);
         VocabSnapshotsReadFromJson.Forget(_synonymId.Value);
         await StartAStoreAsync();
      }

      [PCT] public void the_last_store_takes_both_vocabs_from_the_cache_reading_neither_ones_file() =>
         (VocabSnapshotsReadFromJson.TimesReadOf(VocabId.Value) + VocabSnapshotsReadFromJson.TimesReadOf(_synonymId.Value)).Must().Be(0);

      [PCT] public void the_vocab_has_its_id() => Reader.Get<CachedVocab>(VocabId).Id.Must().Be(VocabId);

      [PCT] public void the_vocab_is_a_synonym_of_no_vocab() => Reader.Get<CachedVocab>(VocabId).SynonymOf.Must().BeNull();

      [PCT] public void the_synonym_has_its_id() => Reader.Get<CachedVocab>(_synonymId).Id.Must().Be(_synonymId);

      [PCT] public void the_synonym_is_a_synonym_of_the_vocab() => Reader.Get<CachedVocab>(_synonymId).SynonymOf.Must().Be(VocabId);

      [PCT] public void the_vocab_keeps_its_examples_in_order_including_repetitions() => Reader.Get<CachedVocab>(VocabId).Examples.Must().Be(_examples);

      [PCT] public void the_vocab_keeps_its_deck_ids_in_order() => Reader.Get<CachedVocab>(VocabId).DeckIds.Must().Be(_deckIds);

      [PCT] public void the_synonyms_examples_are_null() => Reader.Get<CachedVocab>(_synonymId).Examples.Must().BeNull();

      [PCT] public void the_synonyms_deck_ids_are_an_empty_list() => Reader.Get<CachedVocab>(_synonymId).DeckIds.Must().BeEmpty();
   }

   public class composed_to_keep_a_class_whose_snapshot_type_MemoryPack_doesnt_serialize : Given_a_memory_image_state_store_kept_in_files_starting_from_a_MemoryPack_cache
   {
      [PCT] public void fails_naming_the_snapshot_type() =>
         Invoking(() => TestEnv.DIContainer.CreateTestingContainerBuilder()
                               .Registrar.CurrentTestsSerializersIfNotClonedContainer().MemoryImageStateStore(store => store.Taggregate(dependencies => new StoredVocab(dependencies))
                                                                   .StoredInJsonFiles(_folder, files => files.StartingFromAMemoryPackCache().FolderOf<StoredVocab>("vocab"))))
           .Must().Throw<InvalidOperationException>()
           .Which.Message.Must().Contain(nameof(StoredVocabSnapshot));
   }
}
