using System.Text;
using System.Text.Json;
using System.Transactions;
using Compze.Abstractions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Tests.Infrastructure.FileSystem;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging.Engine.Wiring;
using Compze.Tessaging.Tests.Infrastructure.Wiring;
using Compze.Teventive.MemoryImageStateStore;
using Compze.Teventive.TaggregateStores;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.XUnit;
using static Compze.Must.MustActions;
using Compze.UnitOfWork;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.CQRS.MemoryImageStateStore;

///<summary>A memory image state store persisting vocabs and sentences in JSON files, in a fresh folder of its own: vocabs in "vocab", sentences in<br/>
/// "sentences", each taggregate's file &lt;first two hex digits of the id&gt;/&lt;id&gt;.json in its class's folder. Each store started is a<br/>
/// container of its own on the same folder, as each start of an application is.</summary>
public class Given_a_memory_image_state_store_stored_in_files : UniversalTestBase
{
   readonly List<IDependencyInjectionContainer> _containers = [];
   readonly DirectoryInfo _folder = TestProcessDirectory.GetUnusedSubdirectoryPath("compze-state-store-in-files");
   bool _useFolderService;
   IDependencyInjectionContainer? _store;

   EntityId VocabId { get; } = new(Guid.NewGuid());

   DirectoryInfo VocabFolder => new(Path.Combine(_folder.FullName, "vocab"));

   string MetadataFolder => Path.Combine(_folder.FullName, ".state-store");

   ///<summary>The vocab's file: &lt;first two hex digits of the id&gt;/&lt;id&gt;.json under the vocab folder.</summary>
   string DefaultVocabPath => Path.Combine(VocabFolder.FullName, VocabId.Value.ToString("N")[..2], $"{VocabId.Value}.json");

   ///<summary>The store last started, starting one if none is.</summary>
   IDependencyInjectionContainer Store => _store ??= StartStore();

   ITaggregateStoreReader Reader => Store.RootResolver.Resolve<ITaggregateStoreReader>();

   ///<summary>Disposes the store started last, if any, as a process does as it ends, and starts another on the folder, as the next process<br/>
   /// does: one memory image at a time uses a store's files.</summary>
   async Task StartAnotherStoreAsync()
   {
      await Store.StopEngineAndDisposeAsync();
      _containers.Remove(Store);
      _store = StartStore();
   }

   IDependencyInjectionContainer StartStore()
   {
      var builder = TestEnv.DIContainer.CreateTestingContainerBuilder();
      builder.Registrar.Register(Singleton.For<StoreFolder>().CreatedBy(() => new StoreFolder(_folder)));
      builder.Registrar.MemoryImageStateStore(store =>
      {
         store.Taggregate(dependencies => new StoredVocab(dependencies))
              .Taggregate(dependencies => new StoredSentence(dependencies));
         if(_useFolderService) store.StoreInJsonFiles((StoreFolder it) => it.Folder, DeclareFiles);
         else store.StoreInJsonFiles(_folder, DeclareFiles);
      });
      builder.Registrar.LocalTessagingEngine(_ => {});
      var container = builder.Build();
      _containers.Add(container);
      return container;
   }

   static void DeclareFiles(TaggregateFilesBuilder files) => files.UseFolder<StoredVocab>("vocab")
                                                          .UseFolder<StoredSentence>("sentences");

   void RunInUnitOfWork(Action<ITaggregateStoreUpdater> work) =>
      Store.ScopeFactory.ExecuteUnitOfWork(unitOfWork => work(unitOfWork.Resolve<ITaggregateStoreUpdater>()));

   void AddVocab(string question) => RunInUnitOfWork(taggregates => StoredVocab.Create(taggregates, VocabId, question));

   ///<summary>Every file under the vocab folder, at any depth, as paths relative to it.</summary>
   IReadOnlyList<string> VocabFiles => VocabFolder.Exists ? [..Directory.EnumerateFiles(VocabFolder.FullName, "*", SearchOption.AllDirectories).Select(it => Path.GetRelativePath(VocabFolder.FullName, it))] : [];

   ///<summary>Every file in the store's own folder but its lock's and its open marker's.</summary>
   IReadOnlyList<string> MetadataFilesExcludingLockAndMarker => Directory.Exists(MetadataFolder) ? [..new DirectoryInfo(MetadataFolder).EnumerateFiles().Select(it => it.Name).Where(it => !StoreLockAndMarkerFiles.IsLockOrMarkerFile(it))] : [];

   ///<summary>Whether the specifications run on Unix, where another program can replace the store's own folder while the store holds the lock<br/>
   /// in it: Windows rejects deletion of a file that is open, as the lock is.</summary>
   public static bool IsNonWindows => !OperatingSystem.IsWindows();

   const string LockedFolderReplacementSkipReason = "Only on Unix can a program replace the store's own folder while the store holds the lock in it.";

   static string GetExpectedVocabJson(EntityId id, string question, string meaning) => SnapshotTexts.GetExpectedSnapshotJson(new StoredVocabSnapshot(id, question, meaning));

   protected override async Task DisposeAsyncInternal()
   {
      foreach(var container in _containers) await container.StopEngineAndDisposeAsync();
      if(_folder.Exists) _folder.Delete(recursive: true);
   }

   public class after_a_unit_of_work_adds_a_vocab : Given_a_memory_image_state_store_stored_in_files
   {
      public after_a_unit_of_work_adds_a_vocab() => AddVocab("taberu");

      [PCT] public void the_vocab_folder_holds_one_file_named_by_the_vocabs_id_in_a_folder_named_by_its_first_two_hex_digits() =>
         VocabFiles.Must().SequenceEqual([Path.GetRelativePath(VocabFolder.FullName, DefaultVocabPath)]);

      [PCT] public void the_file_holds_exactly_what_compzes_serializer_makes_of_the_vocabs_snapshot_in_utf8_without_a_byte_order_mark() =>
         File.ReadAllBytes(DefaultVocabPath).Must().SequenceEqual(Encoding.UTF8.GetBytes(GetExpectedVocabJson(VocabId, "taberu", "")));

      [PCT] public void the_file_ends_its_lines_in_LF_alone_so_its_bytes_are_the_same_on_every_system() =>
         File.ReadAllText(DefaultVocabPath).Must().Contain("\n").NotContain("\r");

      [PCT] public void the_stores_own_folder_holds_no_temporary_file_or_journal() => MetadataFilesExcludingLockAndMarker.Must().BeEmpty();

      public class and_another_store_is_started_on_the_folder : after_a_unit_of_work_adds_a_vocab
      {
         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            await StartAnotherStoreAsync();
         }

         [PCT] public void it_has_the_vocab_with_its_question() => Reader.Get<StoredVocab>(VocabId).Question.Must().Be("taberu");

         [PCT] public void it_has_the_vocab_with_the_id_its_snapshot_holds() => Reader.Get<StoredVocab>(VocabId).Id.Must().Be(VocabId);
      }

      ///<summary>The store started on an empty folder, so the vocab folder didn't exist when it first loaded.</summary>
      public class and_the_store_reloads_from_its_files : after_a_unit_of_work_adds_a_vocab
      {
         readonly StorageChanges _reloaded;

         public and_the_store_reloads_from_its_files() => _reloaded = Store.RootResolver.Resolve<IMemoryImageStateStore>().LoadFromStorage();

         [PCT] public void the_reload_reports_nothing_removed() => _reloaded.Removed.Must().BeEmpty();

         [PCT] public void the_store_still_has_the_vocab() => Reader.Get<StoredVocab>(VocabId).Question.Must().Be("taberu");
      }

      public class and_a_unit_of_work_changes_its_meaning : after_a_unit_of_work_adds_a_vocab
      {
         public and_a_unit_of_work_changes_its_meaning() => RunInUnitOfWork(taggregates => taggregates.GetForUpdate<StoredVocab>(VocabId).ChangeMeaning("to eat"));

         [PCT] public void the_file_holds_the_new_meaning() => File.ReadAllText(DefaultVocabPath).Must().Be(GetExpectedVocabJson(VocabId, "taberu", "to eat"));

         public class and_the_store_then_reloads_from_its_files : and_a_unit_of_work_changes_its_meaning
         {
            readonly StorageChanges _reloaded;

            public and_the_store_then_reloads_from_its_files() => _reloaded = Store.RootResolver.Resolve<IMemoryImageStateStore>().LoadFromStorage();

            [PCT] public void the_reload_reports_nothing_changed() => _reloaded.Changed.Must().BeEmpty();
         }
      }

      public class and_another_program_writes_its_file_otherwise_and_the_store_writes_every_taggregate_anew : after_a_unit_of_work_adds_a_vocab
      {
         public and_another_program_writes_its_file_otherwise_and_the_store_writes_every_taggregate_anew()
         {
            File.WriteAllText(DefaultVocabPath, SnapshotTexts.SerializeWithAlternateFormatting(new StoredVocabSnapshot(VocabId, "taberu", "")));
            Store.RootResolver.Resolve<IMemoryImageStateStore>().WriteAllToStorage();
         }

         [PCT] public void the_file_again_holds_exactly_what_compzes_serializer_makes_of_the_vocabs_snapshot_in_utf8_without_a_byte_order_mark() =>
            File.ReadAllBytes(DefaultVocabPath).Must().SequenceEqual(Encoding.UTF8.GetBytes(GetExpectedVocabJson(VocabId, "taberu", "")));

         [PCT] public void the_stores_own_folder_again_holds_no_temporary_file_or_journal() => MetadataFilesExcludingLockAndMarker.Must().BeEmpty();

         [PCT] public async Task another_store_started_on_the_folder_has_the_vocab_as_before()
         {
            await StartAnotherStoreAsync();
            Reader.Get<StoredVocab>(VocabId).Question.Must().Be("taberu");
         }
      }

      public class and_a_unit_of_work_deletes_it : after_a_unit_of_work_adds_a_vocab
      {
         public and_a_unit_of_work_deletes_it() => RunInUnitOfWork(taggregates => taggregates.GetForUpdate<StoredVocab>(VocabId).Delete());

         [PCT] public void its_file_is_gone() => File.Exists(DefaultVocabPath).Must().BeFalse();

         [PCT] public async Task another_store_started_on_the_folder_doesnt_have_it()
         {
            await StartAnotherStoreAsync();
            Reader.TryGet(VocabId, out StoredVocab? _).Must().BeFalse();
         }
      }

      public class and_a_unit_of_work_changing_it_rolls_back_after_the_store_has_prepared_its_write : after_a_unit_of_work_adds_a_vocab
      {
         public and_a_unit_of_work_changing_it_rolls_back_after_the_store_has_prepared_its_write() =>
            Invoking(() => RunInUnitOfWork(taggregates =>
                    {
                       taggregates.GetForUpdate<StoredVocab>(VocabId).ChangeMeaning("to eat");
                       Transaction.Current!.EnlistVolatile(new RollbackParticipant(), EnlistmentOptions.None);
                    }))
              .Must().Throw<TransactionAbortedException>();

         [PCT] public void the_file_still_holds_the_meaning_committed_before() => File.ReadAllText(DefaultVocabPath).Must().Be(GetExpectedVocabJson(VocabId, "taberu", ""));

         [PCT] public void the_stores_own_folder_holds_no_temporary_file() => MetadataFilesExcludingLockAndMarker.Must().BeEmpty();
      }

      ///<summary>Another program puts a file where the store's own folder is, as it can on a consumer's disk, so the store can't write the<br/>
      /// temporary file of a change when the unit of work prepares. Only on Unix: on Windows, the lock the store holds in the folder prevents<br/>
      /// any program from deleting it. On Windows nothing is set up, and every specification is skipped.</summary>
      public class and_another_program_puts_a_file_where_the_stores_own_folder_is_so_a_unit_of_work_changing_it_fails_to_prepare_its_write : after_a_unit_of_work_adds_a_vocab
      {
         readonly Exception? _exception;

         public and_another_program_puts_a_file_where_the_stores_own_folder_is_so_a_unit_of_work_changing_it_fails_to_prepare_its_write()
         {
            if(!IsNonWindows) return;
            Directory.Delete(MetadataFolder, recursive: true);
            File.WriteAllText(MetadataFolder, "");
            _exception = Invoking(() => RunInUnitOfWork(taggregates => taggregates.GetForUpdate<StoredVocab>(VocabId).ChangeMeaning("to eat")))
                        .Must().Throw<TransactionAbortedException>().Which;
         }

         [PCT(Skip = LockedFolderReplacementSkipReason, SkipType = typeof(Given_a_memory_image_state_store_stored_in_files), SkipUnless = nameof(IsNonWindows))]
         public void the_unit_of_work_rolls_back_with_the_disks_exception() => _exception!.InnerException.Must().BeAssignableTo<IOException>();

         [PCT(Skip = LockedFolderReplacementSkipReason, SkipType = typeof(Given_a_memory_image_state_store_stored_in_files), SkipUnless = nameof(IsNonWindows))]
         public void the_reader_gets_the_meaning_committed_before() => Reader.Get<StoredVocab>(VocabId).Meaning.Must().Be("");

         [PCT(Skip = LockedFolderReplacementSkipReason, SkipType = typeof(Given_a_memory_image_state_store_stored_in_files), SkipUnless = nameof(IsNonWindows))]
         public void the_file_still_holds_the_meaning_committed_before() => File.ReadAllText(DefaultVocabPath).Must().Be(GetExpectedVocabJson(VocabId, "taberu", ""));
      }

      ///<summary>The files are a transaction's one durable participant, so a transaction that has another, as a SQL Server connection<br/>
      /// is, would have to become distributed, which .NET rejects. The files replace .NET's error with one of their own, which names them.</summary>
      public class and_a_unit_of_work_changing_it_holds_another_durable_participant_as_a_SQL_Server_connection_would_be : after_a_unit_of_work_adds_a_vocab
      {
         readonly Exception _exception;

         public and_a_unit_of_work_changing_it_holds_another_durable_participant_as_a_SQL_Server_connection_would_be() =>
            _exception = Invoking(() => RunInUnitOfWork(taggregates =>
                         {
                            Transaction.Current!.EnlistDurable(Guid.NewGuid(), new DurableDatabaseParticipant(), EnlistmentOptions.None);
                            taggregates.GetForUpdate<StoredVocab>(VocabId).ChangeMeaning("to eat");
                         }))
                        .Must().Throw<TransactionAbortedException>().Which;

         [PCT] public void the_unit_of_work_rolls_back_because_dotnet_rejects_a_distributed_transaction() => _exception.InnerException!.InnerException.Must().BeAssignableTo<NotSupportedException>();

         [PCT] public void the_rejection_names_the_memory_image_state_stores_folder_and_the_declaration_that_allows_it() =>
            _exception.InnerException!.Message.Must().Satisfy(it => it.Contains(_folder.FullName, StringComparison.Ordinal)
                                                                  && it.Contains(nameof(TaggregateFilesBuilder.AllowNonAtomicCommitsWithDatabase), StringComparison.Ordinal));

         [PCT] public void the_reader_gets_the_meaning_committed_before() => Reader.Get<StoredVocab>(VocabId).Meaning.Must().Be("");

         [PCT] public void the_file_still_holds_the_meaning_committed_before() => File.ReadAllText(DefaultVocabPath).Must().Be(GetExpectedVocabJson(VocabId, "taberu", ""));

         [PCT] public void the_stores_own_folder_holds_no_temporary_file() => MetadataFilesExcludingLockAndMarker.Must().BeEmpty();
      }

      ///<summary>Another program puts a file where the store's own folder is, after the unit of work's write has prepared and before its<br/>
      /// commit, so the commit can't write its journal: the commit hasn't happened, and the unit of work can still roll back. Only on Unix,<br/>
      /// as above: on Windows nothing is set up, and every specification is skipped.</summary>
      public class and_a_unit_of_work_changing_it_fails_to_write_its_journal : after_a_unit_of_work_adds_a_vocab
      {
         readonly Exception? _exception;

         public and_a_unit_of_work_changing_it_fails_to_write_its_journal()
         {
            if(!IsNonWindows) return;
            _exception = Invoking(() => RunInUnitOfWork(taggregates =>
                         {
                            taggregates.GetForUpdate<StoredVocab>(VocabId).ChangeMeaning("to eat");
                            Transaction.Current!.EnlistVolatile(new FolderReplacementParticipant(MetadataFolder), EnlistmentOptions.None);
                         }))
                        .Must().Throw<TransactionAbortedException>().Which;
         }

         [PCT(Skip = LockedFolderReplacementSkipReason, SkipType = typeof(Given_a_memory_image_state_store_stored_in_files), SkipUnless = nameof(IsNonWindows))]
         public void the_unit_of_work_rolls_back_with_the_disks_exception() => _exception!.InnerException.Must().BeAssignableTo<IOException>();

         [PCT(Skip = LockedFolderReplacementSkipReason, SkipType = typeof(Given_a_memory_image_state_store_stored_in_files), SkipUnless = nameof(IsNonWindows))]
         public void the_reader_gets_the_meaning_committed_before() => Reader.Get<StoredVocab>(VocabId).Meaning.Must().Be("");

         [PCT(Skip = LockedFolderReplacementSkipReason, SkipType = typeof(Given_a_memory_image_state_store_stored_in_files), SkipUnless = nameof(IsNonWindows))]
         public void the_file_still_holds_the_meaning_committed_before() => File.ReadAllText(DefaultVocabPath).Must().Be(GetExpectedVocabJson(VocabId, "taberu", ""));

         [PCT(Skip = LockedFolderReplacementSkipReason, SkipType = typeof(Given_a_memory_image_state_store_stored_in_files), SkipUnless = nameof(IsNonWindows))]
         public void once_the_file_is_gone_a_unit_of_work_changing_it_commits()
         {
            File.Delete(MetadataFolder);
            RunInUnitOfWork(taggregates => taggregates.GetForUpdate<StoredVocab>(VocabId).ChangeMeaning("to drink"));
            File.ReadAllText(DefaultVocabPath).Must().Be(GetExpectedVocabJson(VocabId, "taberu", "to drink"));
         }
      }
   }

   public class whose_folder_a_service_of_the_container_gives : Given_a_memory_image_state_store_stored_in_files
   {
      protected whose_folder_a_service_of_the_container_gives() => _useFolderService = true;

      public class after_a_unit_of_work_adds_a_vocab_there : whose_folder_a_service_of_the_container_gives
      {
         public after_a_unit_of_work_adds_a_vocab_there() => AddVocab("taberu");

         [PCT] public void the_vocab_is_in_its_file_under_the_folder_the_service_gives() =>
            VocabFiles.Must().SequenceEqual([Path.GetRelativePath(VocabFolder.FullName, DefaultVocabPath)]);
      }
   }

   ///<summary>A file stands where the store's own folder goes, as it can on a consumer's disk, before any store has started on the folder.</summary>
   public class when_a_file_stands_where_the_stores_own_folder_goes : Given_a_memory_image_state_store_stored_in_files
   {
      readonly IOException _exception;

      public when_a_file_stands_where_the_stores_own_folder_goes()
      {
         _folder.Create();
         File.WriteAllText(MetadataFolder, "");
         _exception = Invoking(() => Reader.TryGet(VocabId, out StoredVocab? _)).Must().Throw<IOException>().Which;
      }

      [PCT] public void the_first_use_of_a_store_started_on_the_folder_fails_with_the_disks_exception_naming_the_own_folder() => _exception.Message.Must().Contain(MetadataFolder);
   }

   public class when_a_crash_left_a_journal_and_the_temporary_file_it_renames : Given_a_memory_image_state_store_stored_in_files
   {
      public when_a_crash_left_a_journal_and_the_temporary_file_it_renames()
      {
         Directory.CreateDirectory(MetadataFolder);
         File.WriteAllText(Path.Combine(MetadataFolder, "1.being-written"), GetExpectedVocabJson(VocabId, "taberu", "to eat"));
         var journal = new { Renames = new[] { new { From = Path.Combine(".state-store", "1.being-written"), To = Path.GetRelativePath(_folder.FullName, DefaultVocabPath) } }, Deletions = Array.Empty<string>() };
         File.WriteAllText(Path.Combine(MetadataFolder, "1.journal"), JsonSerializer.Serialize(journal));
      }

      [PCT] public void a_store_started_on_the_folder_has_the_vocab() => Reader.Get<StoredVocab>(VocabId).Meaning.Must().Be("to eat");

      [PCT] public void once_the_store_has_started_the_vocabs_file_is_in_place()
      {
         _ = Reader.Get<StoredVocab>(VocabId);
         File.ReadAllText(DefaultVocabPath).Must().Be(GetExpectedVocabJson(VocabId, "taberu", "to eat"));
      }

      [PCT] public void once_the_store_has_started_its_own_folder_holds_no_file()
      {
         _ = Reader.Get<StoredVocab>(VocabId);
         MetadataFilesExcludingLockAndMarker.Must().BeEmpty();
      }
   }

   public class when_a_crash_left_temporary_files_and_no_journal : Given_a_memory_image_state_store_stored_in_files
   {
      public when_a_crash_left_temporary_files_and_no_journal()
      {
         Directory.CreateDirectory(MetadataFolder);
         File.WriteAllText(Path.Combine(MetadataFolder, "1.being-written"), GetExpectedVocabJson(VocabId, "taberu", "to eat"));
         File.WriteAllText(Path.Combine(MetadataFolder, "1.journal-being-written"), "{\"Renames\":[");
      }

      [PCT] public void a_store_started_on_the_folder_doesnt_have_the_vocab() => Reader.TryGet(VocabId, out StoredVocab? _).Must().BeFalse();

      [PCT] public void once_the_store_has_started_its_own_folder_holds_no_file()
      {
         _ = Reader.TryGet(VocabId, out StoredVocab? _);
         MetadataFilesExcludingLockAndMarker.Must().BeEmpty();
      }
   }

   public class when_a_vocabs_file_isnt_json : Given_a_memory_image_state_store_stored_in_files
   {
      public when_a_vocabs_file_isnt_json()
      {
         Directory.CreateDirectory(Path.GetDirectoryName(DefaultVocabPath)!);
         File.WriteAllText(DefaultVocabPath, "not json");
      }

      [PCT] public void the_store_fails_at_its_first_use_naming_the_file() =>
         Invoking(() => Reader.TryGet(VocabId, out StoredVocab? _)).Must().Throw<InvalidOperationException>().Which.Message.Must().Contain(DefaultVocabPath);
   }

   public class when_a_program_wrote_a_vocabs_file_with_a_byte_order_mark_before_its_json : Given_a_memory_image_state_store_stored_in_files
   {
      public when_a_program_wrote_a_vocabs_file_with_a_byte_order_mark_before_its_json()
      {
         Directory.CreateDirectory(Path.GetDirectoryName(DefaultVocabPath)!);
         File.WriteAllText(DefaultVocabPath, GetExpectedVocabJson(VocabId, "taberu", "to eat"), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
      }

      [PCT] public void a_store_started_on_the_folder_has_the_vocab() => Reader.Get<StoredVocab>(VocabId).Meaning.Must().Be("to eat");
   }

   public class when_two_files_hold_one_vocab : Given_a_memory_image_state_store_stored_in_files
   {
      readonly string _otherFile;

      public when_two_files_hold_one_vocab()
      {
         _otherFile = Path.Combine(VocabFolder.FullName, "copy.json");
         Directory.CreateDirectory(Path.GetDirectoryName(DefaultVocabPath)!);
         File.WriteAllText(DefaultVocabPath, GetExpectedVocabJson(VocabId, "taberu", ""));
         File.WriteAllText(_otherFile, GetExpectedVocabJson(VocabId, "taberu", ""));
      }

      [PCT] public void the_store_fails_at_its_first_use_naming_both_files() =>
         Invoking(() => Reader.TryGet(VocabId, out StoredVocab? _)).Must().Throw<InvalidOperationException>().Which.Message.Must().Satisfy(it => it.Contains(DefaultVocabPath, StringComparison.Ordinal) && it.Contains(_otherFile, StringComparison.Ordinal));
   }

   public class when_composed : Given_a_memory_image_state_store_stored_in_files
   {
      static void Compose(Action<MemoryImageStateStoreBuilder> declare) => TestEnv.DIContainer.CreateTestingContainerBuilder().Registrar.MemoryImageStateStore(declare);

      [PCT] public void without_the_files_of_a_class_it_persists_fails_naming_the_class() =>
         Invoking(() => Compose(store => store.Taggregate(dependencies => new StoredVocab(dependencies))
                                              .Taggregate(dependencies => new StoredSentence(dependencies))
                                              .StoreInJsonFiles(_folder, files => files.UseFolder<StoredVocab>("vocab"))))
           .Must().Throw<InvalidOperationException>().Which.Message.Must().Contain(nameof(StoredSentence));

      [PCT] public void with_two_classes_in_one_folder_fails() =>
         Invoking(() => Compose(store => store.Taggregate(dependencies => new StoredVocab(dependencies))
                                              .Taggregate(dependencies => new StoredSentence(dependencies))
                                              .StoreInJsonFiles(_folder, files => files.UseFolder<StoredVocab>("notes").UseFolder<StoredSentence>("notes"))))
           .Must().Throw<InvalidOperationException>();

      [PCT] public void with_a_classs_folder_inside_another_classs_fails() =>
         Invoking(() => Compose(store => store.Taggregate(dependencies => new StoredVocab(dependencies))
                                              .Taggregate(dependencies => new StoredSentence(dependencies))
                                              .StoreInJsonFiles(_folder, files => files.UseFolder<StoredVocab>("notes").UseFolder<StoredSentence>("notes/sentences"))))
           .Must().Throw<InvalidOperationException>();

      [PCT] public void with_the_stores_own_folder_as_a_classs_folder_fails() =>
         Invoking(() => Compose(store => store.Taggregate(dependencies => new StoredVocab(dependencies))
                                              .StoreInJsonFiles(_folder, files => files.UseFolder<StoredVocab>(".state-store"))))
           .Must().Throw<ArgumentException>();
   }

   ///<summary>A participant of the transaction that rolls it back when it prepares, after the store, which enlisted first, has.</summary>
   sealed class RollbackParticipant : IEnlistmentNotification
   {
      public void Prepare(PreparingEnlistment preparingEnlistment) => preparingEnlistment.ForceRollback();
      public void Commit(Enlistment enlistment) => enlistment.Done();
      public void Rollback(Enlistment enlistment) => enlistment.Done();
      public void InDoubt(Enlistment enlistment) => enlistment.Done();
   }

   ///<summary>A durable participant of a transaction, as a SQL Server connection is: it commits in a single phase when it is the<br/>
   /// transaction's one durable participant, and votes to commit otherwise.</summary>
   sealed class DurableDatabaseParticipant : ISinglePhaseNotification
   {
      public void SinglePhaseCommit(SinglePhaseEnlistment singlePhaseEnlistment) => singlePhaseEnlistment.Committed();
      public void Prepare(PreparingEnlistment preparingEnlistment) => preparingEnlistment.Prepared();
      public void Commit(Enlistment enlistment) => enlistment.Done();
      public void Rollback(Enlistment enlistment) => enlistment.Done();
      public void InDoubt(Enlistment enlistment) => enlistment.Done();
   }

   ///<summary>Another program, which, when the transaction prepares, replaces the folder <paramref name="folder"/> with a file of the same name.</summary>
   sealed class FolderReplacementParticipant(string folder) : IEnlistmentNotification
   {
      readonly string _folder = folder;

      public void Prepare(PreparingEnlistment preparingEnlistment)
      {
         Directory.Delete(_folder, recursive: true);
         File.WriteAllText(_folder, "");
         preparingEnlistment.Prepared();
      }

      public void Commit(Enlistment enlistment) => enlistment.Done();
      public void Rollback(Enlistment enlistment) => enlistment.Done();
      public void InDoubt(Enlistment enlistment) => enlistment.Done();
   }

   ///<summary>A service of the container that knows the store's folder, as a host that learns its paths once it has started does.</summary>
   sealed class StoreFolder
   {
      internal StoreFolder(DirectoryInfo folder) => Folder = folder;

      internal DirectoryInfo Folder { get; }
   }
}
