using System.Text;
using Compze.Abstractions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging.Engine.Wiring;
using Compze.Teventive.MemoryImageStateStore;
using Compze.Teventive.MemoryImageStateStore.Testing;
using Compze.Teventive.MemoryImageStateStore.MemoryPack;
using Compze.Teventive.TaggregateStores;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.XUnit;
using Microsoft.Extensions.Time.Testing;
using static Compze.Must.MustActions;
using Compze.UnitOfWork;
using Compze.Tests.Common.Wiring;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.CQRS.MemoryImageStateStore;

///<summary>A memory image state store keeping vocabs in JSON files on a file system in memory, starting from a MemoryPack cache that is on it too, under<br/>
/// a folder that doesn't exist on the disk and must never come to. Each store started next is a container of its own on the same file system in<br/>
/// memory, as the next start of an application is, and the store started before it stays open unless a specification closes it, as a process<br/>
/// that crashed or lost its power leaves its store.</summary>
public class Given_a_memory_image_state_store_whose_files_are_on_a_file_system_in_memory_starting_from_a_MemoryPack_cache : UniversalTestBase
{
   readonly DirectoryInfo _folder = new(Path.Combine(Path.GetTempPath(), "compze-state-store-files-in-memory-cached", Guid.NewGuid().ToString("N")));
   readonly List<IDependencyInjectionContainer> _containers = [];
   readonly IFileSystemInMemory _files;
   readonly FakeTimeProvider _clock = new();
   IDependencyInjectionContainer _store;

   protected Given_a_memory_image_state_store_whose_files_are_on_a_file_system_in_memory_starting_from_a_MemoryPack_cache()
   {
      _store = StartAStore(files => files.OnAFileSystemInMemory());
      _files = _store.RootResolver.Resolve<IFileSystemInMemory>();
   }

   IDependencyInjectionContainer StartAStore(Func<TaggregateFilesBuilder, TaggregateFilesBuilder> onAFileSystemInMemory)
   {
      var builder = TestEnv.DIContainer.CreateTestingContainerBuilder();
      builder.Registrar.Register(Singleton.For<TimeProvider>().Instance(_clock));
      builder.Registrar.CurrentTestsSerializersIfNotClonedContainer().MemoryImageStateStore(store => store.Taggregate(dependencies => new CachedVocab(dependencies))
                                                 .StoredInJsonFiles(_folder, files => onAFileSystemInMemory(files.StartingFromAMemoryPackCache())
                                                                                                .FolderOf<CachedVocab>("vocab")));
      builder.Registrar.LocalTessagingEngine(_ => {});
      var container = builder.Build();
      _containers.Add(container);
      return container;
   }

   ///<summary>Starts a store on the same files, leaving the store started before as it is.</summary>
   public class when_a_second_store_reuses_the_files_and_the_clock_advances : Given_a_memory_image_state_store_whose_files_are_on_a_file_system_in_memory_starting_from_a_MemoryPack_cache
   {
      string _path = null!;

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         await CloseTheStoreAsync();
         StartTheNextStore();
         _clock.Advance(TimeSpan.FromDays(1));
         _path = Path.Combine(_folder.FullName, "note");
         _store.RootResolver.Resolve<IFileSystemInMemory>().WriteAllText(_path, "first");
      }

      [PCT] public void the_first_write_has_the_time_on_the_clock() =>
         Files.GetLastWriteTimeUtc(_path).Must().Be(_clock.GetUtcNow().UtcDateTime);

      [PCT] public void a_second_write_while_the_clock_is_still_gets_a_later_stamp()
      {
         Files.WriteAllText(_path, "second");
         (Files.GetLastWriteTimeUtc(_path) > _clock.GetUtcNow().UtcDateTime).Must().BeTrue();
      }
   }

   void StartTheNextStore() => _store = StartAStore(files => files.OnAFileSystemInMemory(_files));

   ///<summary>Closes the store started last, as a process does as it ends.</summary>
   async Task CloseTheStoreAsync()
   {
      await _store.StopTheEngineAndDisposeAsync();
      _containers.Remove(_store);
   }

   EntityId VocabId { get; } = new(Guid.NewGuid());

   string VocabFile => Path.Combine(_folder.FullName, "vocab", VocabId.Value.ToString("N")[..2], $"{VocabId.Value}.json");

   string CacheFile => Path.Combine(_folder.FullName, ".state-store", "vocab.load-cache");

   IFileSystemInMemory Files => _files;

   ITaggregateStoreReader Reader => _store.RootResolver.Resolve<ITaggregateStoreReader>();

   string MeaningOfTheVocab => Reader.Get<CachedVocab>(VocabId).Meaning;

   void Reload() => _store.RootResolver.Resolve<IMemoryImageStateStore>().LoadFromStorage();

   ///<summary>Changes the vocab's meaning in its file behind the store, from <paramref name="meaning"/> to <paramref name="changedMeaning"/>,<br/>
   /// text of the same length, and sets the file's last write time back to what it was.</summary>
   void ChangeTheMeaningInTheVocabsFileKeepingItsLengthAndLastWriteTime(string meaning, string changedMeaning)
   {
      var lastWriteTime = Files.GetLastWriteTimeUtc(VocabFile);
      Files.WriteAllText(VocabFile, Files.ReadAllText(VocabFile).Replace($"\"{meaning}\"", $"\"{changedMeaning}\"", StringComparison.Ordinal));
      Files.SetLastWriteTimeUtc(VocabFile, lastWriteTime);
   }

   ///<summary>Replaces the vocab's file with as many zero bytes as it held, and sets its last write time back to what it was, as a power loss<br/>
   /// can leave a file whose text hadn't reached the disk.</summary>
   void TearTheVocabsFileKeepingItsLengthAndLastWriteTime()
   {
      var lastWriteTime = Files.GetLastWriteTimeUtc(VocabFile);
      Files.WriteAllText(VocabFile, new string('\0', Encoding.UTF8.GetByteCount(Files.ReadAllText(VocabFile))));
      Files.SetLastWriteTimeUtc(VocabFile, lastWriteTime);
   }

   protected override async Task DisposeAsyncInternal()
   {
      foreach(var container in _containers) await container.StopTheEngineAndDisposeAsync();
   }

   public class after_a_unit_of_work_adds_a_vocab_and_the_store_reloads_reading_its_file : Given_a_memory_image_state_store_whose_files_are_on_a_file_system_in_memory_starting_from_a_MemoryPack_cache
   {
      public after_a_unit_of_work_adds_a_vocab_and_the_store_reloads_reading_its_file()
      {
         _store.ScopeFactory.ExecuteUnitOfWork(unitOfWork => CachedVocab.Create(unitOfWork.Resolve<ITaggregateStoreUpdater>(), VocabId, "taberu", "to eat"));
         Reload();
      }

      [PCT] public void the_files_are_the_vocabs_file_and_the_cache_in_the_stores_own_folder() =>
         Files.Paths.Where(it => !TheStoresLockAndOpenMarker.Include(it)).Order(StringComparer.Ordinal).Must().SequenceEqual([CacheFile, VocabFile]);

      [PCT] public void nothing_is_written_to_the_disk() => Directory.Exists(_folder.FullName).Must().BeFalse();

      public class and_the_store_reloads_with_nothing_changed : after_a_unit_of_work_adds_a_vocab_and_the_store_reloads_reading_its_file
      {
         public and_the_store_reloads_with_nothing_changed() => Reload();

         [PCT] public void the_store_has_the_vocab() => MeaningOfTheVocab.Must().Be("to eat");
      }

      ///<summary>Written behind the store at once, so possibly within the same tick of the system's clock as the store's own write.</summary>
      public class and_its_file_is_changed_behind_the_store_to_text_of_the_same_length_and_the_store_reloads : after_a_unit_of_work_adds_a_vocab_and_the_store_reloads_reading_its_file
      {
         public and_its_file_is_changed_behind_the_store_to_text_of_the_same_length_and_the_store_reloads()
         {
            Files.WriteAllText(VocabFile, Files.ReadAllText(VocabFile).Replace("\"to eat\"", "\"to EAT\"", StringComparison.Ordinal));
            Reload();
         }

         [PCT] public void the_store_has_the_meaning_written_behind_it_not_the_cached_one() => MeaningOfTheVocab.Must().Be("to EAT");
      }

      ///<summary>The store stays open, as when its process lost its power or its system crashed, and the machine restarts. The power loss tore<br/>
      /// the vocab's file: as many zero bytes as it held, with its length and last write time as they were, which the load cache compares.</summary>
      public class and_a_power_loss_while_the_store_is_open_tears_its_file_keeping_its_length_and_last_write_time_and_the_next_store_starts : after_a_unit_of_work_adds_a_vocab_and_the_store_reloads_reading_its_file
      {
         public and_a_power_loss_while_the_store_is_open_tears_its_file_keeping_its_length_and_last_write_time_and_the_next_store_starts()
         {
            TearTheVocabsFileKeepingItsLengthAndLastWriteTime();
            Files.RestartTheMachine();
            StartTheNextStore();
         }

         [PCT] public void the_next_stores_first_use_fails_naming_the_vocabs_file() =>
            Invoking(() => Reader.TryGet(VocabId, out CachedVocab? _)).Must().Throw<InvalidOperationException>().Which.Message.Must().Contain(VocabFile);

         public class and_its_first_use_fails_and_a_store_is_started_again_with_the_file_still_torn : and_a_power_loss_while_the_store_is_open_tears_its_file_keeping_its_length_and_last_write_time_and_the_next_store_starts
         {
            public and_its_first_use_fails_and_a_store_is_started_again_with_the_file_still_torn()
            {
               Invoking(() => Reader.TryGet(VocabId, out CachedVocab? _)).Must().Throw<InvalidOperationException>();
               StartTheNextStore();
            }

            [PCT] public void that_stores_first_use_fails_too_naming_the_vocabs_file() =>
               Invoking(() => Reader.TryGet(VocabId, out CachedVocab? _)).Must().Throw<InvalidOperationException>().Which.Message.Must().Contain(VocabFile);
         }
      }

      ///<summary>The store stays open, as when its process lost its power or its system crashed, and the machine restarts, after the vocab's file<br/>
      /// was changed behind the store with its length and last write time kept, which the load cache compares.</summary>
      public class and_the_machine_restarts_while_the_store_is_open_after_its_file_changed_keeping_its_length_and_last_write_time_and_the_next_store_starts : after_a_unit_of_work_adds_a_vocab_and_the_store_reloads_reading_its_file
      {
         public and_the_machine_restarts_while_the_store_is_open_after_its_file_changed_keeping_its_length_and_last_write_time_and_the_next_store_starts()
         {
            ChangeTheMeaningInTheVocabsFileKeepingItsLengthAndLastWriteTime("to eat", "to EAT");
            Files.RestartTheMachine();
            StartTheNextStore();
         }

         [PCT] public void the_next_store_reads_the_file_rather_than_trust_the_load_cache() => MeaningOfTheVocab.Must().Be("to EAT");

         ///<summary>That store stays open in its turn, as when its process crashed, with no restart of the machine.</summary>
         public class and_once_it_has_started_its_process_crashes_and_the_file_changes_back_keeping_its_length_and_last_write_time_and_a_store_is_started_again :
            and_the_machine_restarts_while_the_store_is_open_after_its_file_changed_keeping_its_length_and_last_write_time_and_the_next_store_starts
         {
            public and_once_it_has_started_its_process_crashes_and_the_file_changes_back_keeping_its_length_and_last_write_time_and_a_store_is_started_again()
            {
               _ = MeaningOfTheVocab;
               ChangeTheMeaningInTheVocabsFileKeepingItsLengthAndLastWriteTime("to EAT", "to eat");
               StartTheNextStore();
            }

            [PCT] public void that_store_trusts_the_load_cache_again() => MeaningOfTheVocab.Must().Be("to EAT");
         }
      }

      ///<summary>The store stays open, as when its process crashed, with no restart of the machine, after the vocab's file was changed behind<br/>
      /// the store with its length and last write time kept, which the load cache compares.</summary>
      public class and_its_process_crashes_after_its_file_changed_keeping_its_length_and_last_write_time_and_the_next_store_starts : after_a_unit_of_work_adds_a_vocab_and_the_store_reloads_reading_its_file
      {
         public and_its_process_crashes_after_its_file_changed_keeping_its_length_and_last_write_time_and_the_next_store_starts()
         {
            ChangeTheMeaningInTheVocabsFileKeepingItsLengthAndLastWriteTime("to eat", "to EAT");
            StartTheNextStore();
         }

         [PCT] public void the_next_store_trusts_the_load_cache() => MeaningOfTheVocab.Must().Be("to eat");
      }

      ///<summary>The vocab's file may not be on the disk yet as the store closes, as a file written in the minute before may not be.</summary>
      public class and_the_store_closes_right_after_its_file_is_written_and_a_power_loss_tears_the_file_keeping_its_length_and_last_write_time_and_the_next_store_starts : after_a_unit_of_work_adds_a_vocab_and_the_store_reloads_reading_its_file
      {
         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            await CloseTheStoreAsync();
            TearTheVocabsFileKeepingItsLengthAndLastWriteTime();
            Files.RestartTheMachine();
            StartTheNextStore();
         }

         [PCT] public void the_next_stores_first_use_fails_naming_the_vocabs_file() =>
            Invoking(() => Reader.TryGet(VocabId, out CachedVocab? _)).Must().Throw<InvalidOperationException>().Which.Message.Must().Contain(VocabFile);
      }

      public class and_the_store_closes_over_a_minute_after_its_file_is_written_and_the_machine_restarts_after_the_file_changed_keeping_its_length_and_last_write_time_and_the_next_store_starts : after_a_unit_of_work_adds_a_vocab_and_the_store_reloads_reading_its_file
      {
         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            _clock.Advance(TimeSpan.FromMinutes(2));
            await CloseTheStoreAsync();
            ChangeTheMeaningInTheVocabsFileKeepingItsLengthAndLastWriteTime("to eat", "to EAT");
            Files.RestartTheMachine();
            StartTheNextStore();
         }

         [PCT] public void the_next_store_trusts_the_load_cache() => MeaningOfTheVocab.Must().Be("to eat");
      }
   }
}
