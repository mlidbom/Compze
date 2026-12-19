using Compze.Threading.Tasks;
using Compze.Abstractions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging.Engine.Wiring;
using Compze.Teventive.MemoryImageStateStore;
using Compze.Teventive.MemoryImageStateStore.Testing;
using Compze.Teventive.TaggregateStores;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading;
using Compze.Threading.Testing;
using static Compze.Must.MustActions;
using Compze.UnitOfWork;
using Compze.Tests.Common.Wiring;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.CQRS.MemoryImageStateStore;

///<summary>A memory image state store keeping vocabs and sentences in JSON files on a file system in memory, under a folder that doesn't exist on the disk and<br/>
/// must never come to: vocabs in "vocab", sentences in "sentences", each in the default layout.</summary>
public class Given_a_memory_image_state_store_whose_files_are_on_a_file_system_in_memory : UniversalTestBase
{
   readonly DirectoryInfo _folder = new(Path.Combine(Path.GetTempPath(), "compze-state-store-files-in-memory", Guid.NewGuid().ToString("N")));
   readonly IDependencyInjectionContainer _store;

   protected Given_a_memory_image_state_store_whose_files_are_on_a_file_system_in_memory(Action<MemoryImageStateStoreBuilder>? declareIndexes = null)
   {
      var builder = TestEnv.DIContainer.CreateTestingContainerBuilder();
      builder.Registrar.CurrentTestsSerializersIfNotClonedContainer().MemoryImageStateStore(store =>
      {
         store.Taggregate(dependencies => new StoredVocab(dependencies)).Taggregate(dependencies => new StoredSentence(dependencies))
              .StoredInJsonFiles(_folder, files => files.OnAFileSystemInMemory()
                                                        .FolderOf<StoredVocab>("vocab")
                                                        .FolderOf<StoredSentence>("sentences"));
         declareIndexes?.Invoke(store);
      });
      builder.Registrar.LocalTessagingEngine(_ => {});
      _store = builder.Build();
   }

   EntityId VocabId { get; } = new(Guid.NewGuid());

   ///<summary>The vocab's file in the default layout: &lt;first two hex digits of the id&gt;/&lt;id&gt;.json under the vocab folder.</summary>
   string VocabFile => Path.Combine(_folder.FullName, "vocab", VocabId.Value.ToString("N")[..2], $"{VocabId.Value}.json");

   IFileSystemInMemory Files => _store.RootResolver.Resolve<IFileSystemInMemory>();

   ///<summary>Every file but the store's open marker.</summary>
   IReadOnlyList<string> PathsOfWhatTheStoreWrote => [..Files.Paths.Where(it => !TheStoresLockAndOpenMarker.Include(it))];

   ITaggregateStoreReader Reader => _store.RootResolver.Resolve<ITaggregateStoreReader>();

   ChangesFoundInStorage Reload() => _store.RootResolver.Resolve<IMemoryImageStateStore>().LoadFromStorage();

   void InUnitOfWork(Action<ITaggregateStoreUpdater> work) =>
      _store.ScopeFactory.ExecuteUnitOfWork(unitOfWork => work(unitOfWork.Resolve<ITaggregateStoreUpdater>()));

   static string SerializedVocab(EntityId id, string question, string meaning) => SnapshotTexts.AsCompzesSerializerWritesIt(new StoredVocabSnapshot(id, question, meaning));

   protected override async Task DisposeAsyncInternal() => await _store.StopTheEngineAndDisposeAsync();

   public class when_a_reload_cannot_file_a_vocab_in_its_second_index() : Given_a_memory_image_state_store_whose_files_are_on_a_file_system_in_memory(
      store => store.Index<StoredVocab, string>(it => [it.Question]).Index<StoredVocab, char>(it => [it.Question[0]]))
   {
      [PCT] public void a_consistent_read_still_sees_the_previous_vocab_and_both_previous_indexes()
      {
         InUnitOfWork(updater => StoredVocab.Create(updater, VocabId, "taberu"));
         Files.WriteAllText(VocabFile, SerializedVocab(VocabId, "", ""));
         Invoking(() => Reload()).Must().Throw<IndexOutOfRangeException>();

         var byQuestion = _store.RootResolver.Resolve<ITaggregateIndex<StoredVocab, string>>();
         var byFirstLetter = _store.RootResolver.Resolve<ITaggregateIndex<StoredVocab, char>>();
         var store = _store.RootResolver.Resolve<IMemoryImageStateStore>();
         store.ConsistentRead(() => (Reader.Get<StoredVocab>(VocabId).Question, byQuestion.Lookup("taberu").Single().Id,
                                     byFirstLetter.Lookup('t').Single().Id, byQuestion.Lookup("").Count)).Must().Be(("taberu", VocabId, VocabId, 0));
      }
   }

   public class after_a_unit_of_work_adds_a_vocab : Given_a_memory_image_state_store_whose_files_are_on_a_file_system_in_memory
   {
      public after_a_unit_of_work_adds_a_vocab() => InUnitOfWork(taggregates => StoredVocab.Create(taggregates, VocabId, "taberu"));

      [PCT] public void the_files_are_the_vocabs_file_alone_in_the_default_layout() => PathsOfWhatTheStoreWrote.Must().SequenceEqual([VocabFile]);

      [PCT] public void the_vocabs_file_holds_exactly_what_compzes_serializer_makes_of_its_snapshot() => Files.ReadAllText(VocabFile).Must().Be(SerializedVocab(VocabId, "taberu", ""));

      [PCT] public void nothing_is_written_to_the_disk() => Directory.Exists(_folder.FullName).Must().BeFalse();

      [PCT] public async Task a_reload_installs_the_changed_file_only_after_a_consistent_read_returns()
      {
         var store = _store.RootResolver.Resolve<IMemoryImageStateStore>();
         Files.WriteAllText(VocabFile, SerializedVocab(VocabId, "taberu", "to eat"));
         var loadStarted = IThreadGate.NewClosed(WaitTimeout.Seconds(10));
         var loadReturned = IThreadGate.NewOpen(WaitTimeout.Seconds(10));
         var reloading = Task.RunOnDedicatedThreadAsync(() =>
         {
            store.LoadFromStorage(() => loadStarted.AwaitPassThrough());
            loadReturned.AwaitPassThrough();
         });
         try
         {
            await loadStarted.AwaitQueueLengthEqualToAsync(1);
            store.ConsistentRead(() =>
            {
               loadStarted.Open().AwaitPassedThroughCountEqualTo(1);
               loadReturned.TryAwaitPassedThroughCountEqualTo(1, WaitTimeout.Milliseconds(100)).Must().BeFalse();
               return Reader.Get<StoredVocab>(VocabId).Meaning;
            }).Must().Be("");
         } finally
         {
            loadStarted.Open();
            await reloading;
         }
         Reader.Get<StoredVocab>(VocabId).Meaning.Must().Be("to eat");
      }

      public class and_the_store_reloads : after_a_unit_of_work_adds_a_vocab
      {
         readonly ChangesFoundInStorage _reloaded;

         public and_the_store_reloads() => _reloaded = Reload();

         [PCT] public void the_reload_reports_nothing_removed() => _reloaded.Removed.Must().BeEmpty();

         [PCT] public void the_reload_reports_nothing_changed() => _reloaded.Changed.Must().BeEmpty();

         [PCT] public void the_store_has_the_vocab() => Reader.Get<StoredVocab>(VocabId).Question.Must().Be("taberu");
      }

      public class and_its_file_is_changed_behind_the_store_and_the_store_reloads : after_a_unit_of_work_adds_a_vocab
      {
         readonly ChangesFoundInStorage _reloaded;

         public and_its_file_is_changed_behind_the_store_and_the_store_reloads()
         {
            Files.WriteAllText(VocabFile, SerializedVocab(VocabId, "taberu", "to eat"));
            _reloaded = Reload();
         }

         [PCT] public void the_reload_reports_the_vocab_changed() => _reloaded.Changed.Must().SequenceEqual([VocabId]);

         [PCT] public void the_store_has_the_meaning_written_behind_it() => Reader.Get<StoredVocab>(VocabId).Meaning.Must().Be("to eat");
      }

      public class and_its_file_is_deleted_behind_the_store_and_the_store_reloads : after_a_unit_of_work_adds_a_vocab
      {
         readonly ChangesFoundInStorage _reloaded;

         public and_its_file_is_deleted_behind_the_store_and_the_store_reloads()
         {
            Files.Delete(VocabFile);
            _reloaded = Reload();
         }

         [PCT] public void the_reload_reports_the_vocab_removed() => _reloaded.Removed.Must().SequenceEqual([VocabId]);
      }

      public class and_a_unit_of_work_deletes_it : after_a_unit_of_work_adds_a_vocab
      {
         public and_a_unit_of_work_deletes_it() => InUnitOfWork(taggregates => taggregates.GetForUpdate<StoredVocab>(VocabId).Delete());

         [PCT] public void there_are_no_files() => PathsOfWhatTheStoreWrote.Must().BeEmpty();
      }
   }

   public class whose_files_hold_a_vocab_written_before_the_stores_first_use_which_then_gets_it : Given_a_memory_image_state_store_whose_files_are_on_a_file_system_in_memory
   {
      readonly StoredVocab _gotten;

      public whose_files_hold_a_vocab_written_before_the_stores_first_use_which_then_gets_it()
      {
         Files.WriteAllText(VocabFile, SerializedVocab(VocabId, "nomu", "to drink"));
         _gotten = Reader.Get<StoredVocab>(VocabId);
      }

      [PCT] public void the_store_loaded_it() => _gotten.Meaning.Must().Be("to drink");

      [PCT] public void nothing_is_written_to_the_disk() => Directory.Exists(_folder.FullName).Must().BeFalse();
   }

   ///<summary>A power loss or a system crash came as a commit adding a vocab had written its temporary file and its journal: the journal's<br/>
   /// rename reached the disk, and its text didn't, so it holds as many zero bytes as it was long, as such a loss can leave a file.</summary>
   public class when_a_power_loss_tore_the_journal_of_a_commit : Given_a_memory_image_state_store_whose_files_are_on_a_file_system_in_memory
   {
      readonly InvalidOperationException _failure;

      public when_a_power_loss_tore_the_journal_of_a_commit()
      {
         Files.WriteAllText(TemporaryFile, SerializedVocab(VocabId, "taberu", "to eat"));
         Files.WriteAllText(Journal, new string('\0', 200));
         _failure = Invoking(() => Reader.TryGet(VocabId, out StoredVocab? _)).Must().Throw<InvalidOperationException>().Which;
      }

      string Journal => Path.Combine(_folder.FullName, ".state-store", "1.journal");

      string TemporaryFile => Path.Combine(_folder.FullName, ".state-store", "1.being-written");

      [PCT] public void the_stores_first_use_fails_naming_the_journal() => _failure.Message.Must().Contain(Journal);

      [PCT] public void the_failure_says_a_power_loss_or_a_system_crash_most_likely_tore_it() => _failure.Message.Must().Contain("A power loss or a system crash most likely tore it");

      [PCT] public void the_failure_says_to_restore_the_files_from_version_control_if_they_are_in_it_and_delete_the_journal() =>
         _failure.Message.Must().Contain("If the store's files are in version control, restore them from there, and delete the journal.");

      public class and_the_journal_is_deleted : when_a_power_loss_tore_the_journal_of_a_commit
      {
         public and_the_journal_is_deleted() => Files.Delete(Journal);

         [PCT] public void the_store_starts_without_the_commit() => Reader.TryGet(VocabId, out StoredVocab? _).Must().BeFalse();

         [PCT] public void once_the_store_has_started_the_commits_temporary_file_is_gone()
         {
            _ = Reader.TryGet(VocabId, out StoredVocab? _);
            PathsOfWhatTheStoreWrote.Must().BeEmpty();
         }
      }
   }
}
