using System.Transactions;
using Compze.Abstractions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Testing;
using Compze.Internals.TransactionsBX.Testing;
using Compze.Must;
using Compze.Tessaging.Engine.Wiring;
using Compze.Teventive.MemoryImageStateStore;
using Compze.Teventive.TaggregateStores;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Endpoints;
using Compze.Tests.Infrastructure.FileSystem;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Compze.UnitOfWork;
using static Compze.Hosting.Testing.Wiring.ContainerCloner;
using static Compze.Must.MustActions;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.CQRS.MemoryImageStateStore;

///<summary>A memory image state store persisting decks in the tables of a domain database of the current test's persistence layer, and vocabs, with<br/>
/// an index by question, in JSON files. Each memory image is a container of its own on the database and the files, as each start of an<br/>
/// application is, one after the other.</summary>
public abstract class Given_a_memory_image_state_store_persisting_decks_in_the_domain_database_and_vocabs_in_json_files : UniversalTestBase
{
   const string DomainDatabase = "memory-image-state-store-in-tables-and-files";

   readonly DirectoryInfo _folder = TestProcessDirectory.GetUnusedSubdirectoryPath("compze-state-store-in-tables-and-files");

   ///<summary>The container each memory image is a clone of: clones share its database of the test database pool. It never uses the store itself.</summary>
   readonly IDependencyInjectionContainer _composition;

   IDependencyInjectionContainer? _memoryImage;

   EntityId DeckId { get; } = new(Guid.NewGuid());
   EntityId VocabId { get; } = new(Guid.NewGuid());

   ///<summary>The store, whose files accept units of work that also write the database if <paramref name="allowNonAtomicCommits"/>.</summary>
   protected Given_a_memory_image_state_store_persisting_decks_in_the_domain_database_and_vocabs_in_json_files(bool allowNonAtomicCommits)
   {
      var builder = TestEnv.DIContainer.CreateTestingContainerBuilder();
      builder.Registrar.RegisterMatrixDbPoolIfNeeded();
      builder.Registrar.RequireIntegrationTestTypeMappings();
      builder.Registrar.RegisterTestDomainDatabaseWithMemoryImageSqlLayer(DomainDatabase);
      builder.Registrar.MemoryImageStateStore(store => store
         .StoreInJsonFiles(_folder, files =>
          {
             if(allowNonAtomicCommits) files.AllowNonAtomicCommitsWithDatabase();
             files.Taggregate(dependencies => new StoredVocab(dependencies), folder: "vocab")
                  .Index<StoredVocab, string>(it => [it.Question]);
          })
         .StoreInDomainDatabase(database => database.Taggregate(StoredDeck.Empty)));
      builder.Registrar.LocalTessagingEngine(_ => {});
      _composition = builder.Build();
   }

   protected override async Task DisposeAsyncInternal()
   {
      if(_memoryImage != null) await _memoryImage.StopEngineAndDisposeAsync();
      await _composition.DisposeAsync();
   }

   ///<summary>The memory image started last, starting one if none is.</summary>
   IDependencyInjectionContainer MemoryImage => _memoryImage ??= _composition.CloneAndBuild();

   ///<summary>Disposes the memory image started last, as an application's process does as it ends, and starts the next on the database and the<br/>
   /// files, as the application's next start does.</summary>
   async Task RestartMemoryImageAsync()
   {
      if(_memoryImage != null) await _memoryImage.StopEngineAndDisposeAsync();
      _memoryImage = _composition.CloneAndBuild();
   }

   ITaggregateStoreReader Reader => MemoryImage.RootResolver.Resolve<ITaggregateStoreReader>();

   IMemoryImageStateStore Store => MemoryImage.RootResolver.Resolve<IMemoryImageStateStore>();

   ITaggregateJsonFiles JsonFiles => MemoryImage.RootResolver.Resolve<ITaggregateJsonFiles>();

   string VocabFile => JsonFiles.GetPath<StoredVocab>(VocabId);

   IReadOnlyList<string> CardTexts => GetCardTexts(Reader.Get<StoredDeck>(DeckId));

   static IReadOnlyList<string> GetCardTexts(StoredDeck deck) => [..deck.Cards.InCreationOrder.Select(it => it.Text)];

   IReadOnlyCollection<EntityId> GetVocabIdsByQuestion(string question) =>
      [..MemoryImage.RootResolver.Resolve<ITaggregateIndex<StoredVocab, string>>().Lookup(question).Select(it => it.Id)];

   void RunInUnitOfWork(Action<ITaggregateStoreUpdater> work) =>
      MemoryImage.ScopeFactory.ExecuteUnitOfWork(unitOfWork => work(unitOfWork.Resolve<ITaggregateStoreUpdater>()));

   void AddDeckAndVocab(ITaggregateStoreUpdater taggregates)
   {
      StoredDeck.Create(taggregates, DeckId).AddCard("taberu");
      StoredVocab.Create(taggregates, VocabId, "taberu");
   }

   void ChangeDeckAndVocab(ITaggregateStoreUpdater taggregates)
   {
      taggregates.GetForUpdate<StoredDeck>(DeckId).AddCard("nomu");
      taggregates.GetForUpdate<StoredVocab>(VocabId).ChangeQuestion("nomu");
   }

   public class whose_files_accept_non_atomic_commits_with_the_database : Given_a_memory_image_state_store_persisting_decks_in_the_domain_database_and_vocabs_in_json_files
   {
      protected whose_files_accept_non_atomic_commits_with_the_database() : base(allowNonAtomicCommits: true) {}

      public class after_a_unit_of_work_adds_a_deck_and_a_vocab : whose_files_accept_non_atomic_commits_with_the_database
      {
         public after_a_unit_of_work_adds_a_deck_and_a_vocab() => RunInUnitOfWork(AddDeckAndVocab);

         [PCT] public void the_vocabs_file_holds_its_version_and_snapshot() => File.ReadAllText(VocabFile).Must().Be(TaggregateFileTexts.GetExpectedFileText(new StoredVocabSnapshot(VocabId, "taberu", ""), version: 1));

         [PCT] public void the_vocab_has_the_only_taggregate_file() =>
            Directory.EnumerateFiles(_folder.FullName, "*.json", SearchOption.AllDirectories).Must().SequenceEqual([VocabFile]);

         [PCT] public void asking_for_the_decks_file_fails_naming_the_deck_class() =>
            Invoking(() => JsonFiles.GetPath<StoredDeck>(DeckId)).Must().Throw<ArgumentException>().Which.Message.Must().Contain(typeof(StoredDeck).FullName!);

         public class and_the_next_memory_image_starts : after_a_unit_of_work_adds_a_deck_and_a_vocab
         {
            protected override async Task InitializeAsyncInternal()
            {
               await base.InitializeAsyncInternal();
               await RestartMemoryImageAsync();
            }

            [PCT] public void it_has_the_deck() => CardTexts.Must().SequenceEqual(["taberu"]);
            [PCT] public void it_has_the_vocab() => Reader.Get<StoredVocab>(VocabId).Question.Must().Be("taberu");
            [PCT] public void its_index_finds_the_vocab_by_its_question() => GetVocabIdsByQuestion("taberu").Must().SequenceEqual([VocabId]);
         }

         public class and_an_asynchronous_unit_of_work_changes_both : after_a_unit_of_work_adds_a_deck_and_a_vocab
         {
            protected override async Task InitializeAsyncInternal()
            {
               await base.InitializeAsyncInternal();
               await MemoryImage.ScopeFactory.ExecuteUnitOfWorkAsync(async unitOfWork =>
               {
                  var taggregates = unitOfWork.Resolve<ITaggregateStoreUpdater>();
                  (await taggregates.GetForUpdateAsync<StoredDeck>(DeckId)).AddCard("nomu");
                  (await taggregates.GetForUpdateAsync<StoredVocab>(VocabId)).ChangeQuestion("nomu");
               });
            }

            [PCT] public void the_deck_has_the_new_card() => CardTexts.Must().SequenceEqual(["taberu", "nomu"]);
            [PCT] public void the_vocab_has_the_new_question() => Reader.Get<StoredVocab>(VocabId).Question.Must().Be("nomu");
            [PCT] public void the_index_finds_the_vocab_by_its_new_question() => GetVocabIdsByQuestion("nomu").Must().SequenceEqual([VocabId]);

            [PCT] public async Task the_next_memory_image_has_the_new_card()
            {
               await RestartMemoryImageAsync();
               CardTexts.Must().SequenceEqual(["taberu", "nomu"]);
            }

            [PCT] public async Task the_next_memory_image_has_the_new_question()
            {
               await RestartMemoryImageAsync();
               Reader.Get<StoredVocab>(VocabId).Question.Must().Be("nomu");
            }
         }

         public class and_a_unit_of_work_that_changes_both_fails_as_its_transaction_prepares : after_a_unit_of_work_adds_a_deck_and_a_vocab
         {
            public and_a_unit_of_work_that_changes_both_fails_as_its_transaction_prepares() =>
               Invoking(() => RunInUnitOfWork(taggregates =>
               {
                  ChangeDeckAndVocab(taggregates);
                  Transaction.Current!.FailOnPrepare();
               })).Must().Throw<TransactionAbortedException>();

            [PCT] public void the_deck_doesnt_have_the_new_card() => CardTexts.Must().SequenceEqual(["taberu"]);
            [PCT] public void the_vocab_doesnt_have_the_new_question() => Reader.Get<StoredVocab>(VocabId).Question.Must().Be("taberu");

            [PCT] public async Task the_next_memory_images_deck_doesnt_have_the_new_card()
            {
               await RestartMemoryImageAsync();
               CardTexts.Must().SequenceEqual(["taberu"]);
            }

            [PCT] public async Task the_next_memory_images_vocab_doesnt_have_the_new_question()
            {
               await RestartMemoryImageAsync();
               Reader.Get<StoredVocab>(VocabId).Question.Must().Be("taberu");
            }
         }

         public class and_a_unit_of_work_that_has_changed_both_reads_them_consistently : after_a_unit_of_work_adds_a_deck_and_a_vocab
         {
            IReadOnlyList<string> _cardTexts = [];
            string _question = "";

            public and_a_unit_of_work_that_has_changed_both_reads_them_consistently() =>
               RunInUnitOfWork(taggregates =>
               {
                  ChangeDeckAndVocab(taggregates);
                  (_cardTexts, _question) = Store.ConsistentRead(() => (CardTexts, Reader.Get<StoredVocab>(VocabId).Question));
               });

            [PCT] public void it_reads_the_deck_as_committed_before() => _cardTexts.Must().SequenceEqual(["taberu"]);
            [PCT] public void it_reads_the_vocab_as_committed_before() => _question.Must().Be("taberu");
         }

         public class and_a_unit_of_work_deletes_the_vocab : after_a_unit_of_work_adds_a_deck_and_a_vocab
         {
            public and_a_unit_of_work_deletes_the_vocab() => RunInUnitOfWork(taggregates => taggregates.GetForUpdate<StoredVocab>(VocabId).Delete());

            [PCT] public void its_file_is_gone() => File.Exists(VocabFile).Must().BeFalse();

            [PCT] public async Task the_next_memory_image_has_the_deck()
            {
               await RestartMemoryImageAsync();
               CardTexts.Must().SequenceEqual(["taberu"]);
            }
         }

         public class and_another_program_changes_the_vocabs_file_and_the_store_loads_again : after_a_unit_of_work_adds_a_deck_and_a_vocab
         {
            readonly StorageChanges _changes;

            public and_another_program_changes_the_vocabs_file_and_the_store_loads_again() =>
               _changes = Store.LoadFromStorage(beforeLoad: () => File.WriteAllText(VocabFile, TaggregateFileTexts.GetExpectedFileText(new StoredVocabSnapshot(VocabId, "nomu", "to drink"), version: 2)));

            [PCT] public void it_reports_only_the_vocab_changed() => _changes.Changed.Must().SequenceEqual([VocabId]);
            [PCT] public void it_reports_nothing_added() => _changes.Added.Must().BeEmpty();
            [PCT] public void it_reports_nothing_removed() => _changes.Removed.Must().BeEmpty();
            [PCT] public void the_vocab_has_the_question_its_file_holds() => Reader.Get<StoredVocab>(VocabId).Question.Must().Be("nomu");
            [PCT] public void the_deck_is_as_it_was() => CardTexts.Must().SequenceEqual(["taberu"]);
         }

         public class and_the_store_writes_every_taggregate_anew : after_a_unit_of_work_adds_a_deck_and_a_vocab
         {
            public and_the_store_writes_every_taggregate_anew()
            {
               File.WriteAllText(VocabFile, "");
               Store.WriteAllToStorage();
            }

            [PCT] public void the_vocabs_file_holds_its_version_and_snapshot_again() => File.ReadAllText(VocabFile).Must().Be(TaggregateFileTexts.GetExpectedFileText(new StoredVocabSnapshot(VocabId, "taberu", ""), version: 1));

            [PCT] public async Task the_next_memory_image_has_the_deck()
            {
               await RestartMemoryImageAsync();
               CardTexts.Must().SequenceEqual(["taberu"]);
            }
         }

         public class and_a_file_of_a_vocab_with_the_decks_id_appears : after_a_unit_of_work_adds_a_deck_and_a_vocab
         {
            public and_a_file_of_a_vocab_with_the_decks_id_appears()
            {
               var file = JsonFiles.GetPath<StoredVocab>(DeckId);
               Directory.CreateDirectory(Path.GetDirectoryName(file)!);
               File.WriteAllText(file, TaggregateFileTexts.GetExpectedFileText(new StoredVocabSnapshot(DeckId, "nomu", ""), version: 1));
            }

            [PCT] public void loading_from_the_storages_again_fails_naming_both_classes() =>
               Invoking(() => Store.LoadFromStorage()).Must().Throw<InvalidOperationException>().Which.Message.Must()
                                                      .Satisfy(it => it.Contains(typeof(StoredDeck).FullName!, StringComparison.Ordinal) && it.Contains(typeof(StoredVocab).FullName!, StringComparison.Ordinal));
         }

         public class while_the_memory_image_is_open : after_a_unit_of_work_adds_a_deck_and_a_vocab
         {
            readonly IDependencyInjectionContainer _secondImage;

            public while_the_memory_image_is_open() => _secondImage = _composition.CloneAndBuild();

            protected override async Task DisposeAsyncInternal()
            {
               await _secondImage.StopEngineAndDisposeAsync();
               await base.DisposeAsyncInternal();
            }

            void LoadSecondImage() => _secondImage.RootResolver.Resolve<IMemoryImageStateStore>().LoadFromStorage();

            [PCT] public void a_second_memory_image_is_rejected() => Invoking(LoadSecondImage).Must().Throw<TimeoutException>();

            [PCT] public async Task a_second_memory_image_loads_both_once_the_first_is_disposed()
            {
               await MemoryImage.StopEngineAndDisposeAsync();
               _memoryImage = null;
               LoadSecondImage();
               var reader = _secondImage.RootResolver.Resolve<ITaggregateStoreReader>();
               new { Cards = GetCardTexts(reader.Get<StoredDeck>(DeckId)).Count, reader.Get<StoredVocab>(VocabId).Question }.Must().Satisfy(it => it.Cards == 1 && it.Question == "taberu");
            }
         }
      }
   }

   public class whose_files_reject_non_atomic_commits_with_the_database : Given_a_memory_image_state_store_persisting_decks_in_the_domain_database_and_vocabs_in_json_files
   {
      protected whose_files_reject_non_atomic_commits_with_the_database() : base(allowNonAtomicCommits: false) {}

      public class after_a_deck_and_a_vocab_are_added_in_units_of_work_of_their_own : whose_files_reject_non_atomic_commits_with_the_database
      {
         public after_a_deck_and_a_vocab_are_added_in_units_of_work_of_their_own()
         {
            RunInUnitOfWork(taggregates => StoredDeck.Create(taggregates, DeckId).AddCard("taberu"));
            RunInUnitOfWork(taggregates => StoredVocab.Create(taggregates, VocabId, "taberu"));
         }

         [PCT] public async Task the_next_memory_image_has_the_deck()
         {
            await RestartMemoryImageAsync();
            CardTexts.Must().SequenceEqual(["taberu"]);
         }

         [PCT] public async Task the_next_memory_image_has_the_vocab()
         {
            await RestartMemoryImageAsync();
            Reader.Get<StoredVocab>(VocabId).Question.Must().Be("taberu");
         }

         public class and_a_unit_of_work_changes_both : after_a_deck_and_a_vocab_are_added_in_units_of_work_of_their_own
         {
            readonly Exception _rejection;

            public and_a_unit_of_work_changes_both() => _rejection = Invoking(() => RunInUnitOfWork(ChangeDeckAndVocab)).Must().Throw<TransactionAbortedException>().Which;

            [PCT] public void it_is_rejected_naming_the_declaration_that_allows_it() => _rejection.Message.Must().Contain(nameof(TaggregateFilesBuilder.AllowNonAtomicCommitsWithDatabase));

            [PCT] public async Task the_next_memory_images_deck_doesnt_have_the_new_card()
            {
               await RestartMemoryImageAsync();
               CardTexts.Must().SequenceEqual(["taberu"]);
            }

            [PCT] public async Task the_next_memory_images_vocab_doesnt_have_the_new_question()
            {
               await RestartMemoryImageAsync();
               Reader.Get<StoredVocab>(VocabId).Question.Must().Be("taberu");
            }
         }
      }
   }
}
