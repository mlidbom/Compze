using Compze.Threading.Tasks;
using System.Transactions;
using Compze.Abstractions;
using Compze.DbPool;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Tests.Infrastructure.Sql;
using Compze.Tests.Infrastructure.Matrix;
using static Compze.Hosting.Testing.Wiring.ContainerCloner;
using Compze.Internals.Testing;
using Compze.Internals.TransactionsBX.Testing;
using Compze.Must;
using Compze.Tessaging.Engine.Wiring;
using Compze.Teventive.MemoryImageStateStore;
using Compze.Teventive.TaggregateStores;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Diagnostics;
using Compze.Tests.Infrastructure.XUnit;
using static Compze.Must.MustActions;
using Compze.Sql.Testing;
using Compze.Tests.Infrastructure.Endpoints;
using Compze.UnitOfWork;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.CQRS.MemoryImageStateStore;

///<summary>A memory image state store persisting vocabs, sentences and decks in the tables of a domain database of the current test's<br/>
/// persistence layer, with an index of the vocabs by question. Each memory image is a container of its own on the database, as each<br/>
/// start of an application is, one after the other. The snapshots are written with Compze's serializer of snapshots, which the<br/>
/// testing container registers.</summary>
public partial class Given_a_memory_image_state_store_stored_in_the_domain_database : UniversalTestBase
{
   const string DomainDatabase = "memory-image-state-store-in-tables";
   protected const string TaggregateTable = "MemoryImageStateStoreTaggregate";

   ///<summary>The container each memory image is a clone of: clones share its database of the test database pool. It never uses the store itself.</summary>
   readonly IDependencyInjectionContainer _composition;

   IDependencyInjectionContainer? _memoryImage;

   protected EntityId VocabId { get; } = new(Guid.NewGuid());

   public Given_a_memory_image_state_store_stored_in_the_domain_database() : this(TestDatabaseSchemas.CreatedByPool) {}

   ///<summary>The memory images on a database whose test database pool sets its schema up, or leaves it to the memory images, as production<br/>
   /// does, as <paramref name="schemas"/> says.</summary>
   protected Given_a_memory_image_state_store_stored_in_the_domain_database(TestDatabaseSchemas schemas) : this(schemas, DeclareVocabSentenceAndDeck) {}

   ///<summary>The memory images, on a database whose schema is set up as <paramref name="schemas"/> says, of the store that<br/>
   /// <paramref name="declare"/> declares, which persists its changes in the domain database's tables.</summary>
   protected Given_a_memory_image_state_store_stored_in_the_domain_database(TestDatabaseSchemas schemas, Action<TaggregateRowsBuilder> declare) =>
      _composition = BuildComposition(schemas, declare);

   ///<summary>The memory image started last, starting one if none is.</summary>
   protected IDependencyInjectionContainer MemoryImage => _memoryImage ??= _composition.CloneAndBuild();

   ///<summary>Disposes the memory image started last, as an application's process does as it ends, and starts the next on the database, as<br/>
   /// the application's next start does.</summary>
   protected async Task<IDependencyInjectionContainer> RestartMemoryImageAsync()
   {
      if(_memoryImage != null) await _memoryImage.StopEngineAndDisposeAsync();
      return _memoryImage = _composition.CloneAndBuild();
   }

   ///<summary>Has the DbPool reserve the domain database, which it empties, before any memory image uses it.</summary>
   protected void ReserveDomainDatabase() => ReservedDatabase.Reserve();

   protected IReservedDatabase ReservedDatabase => _composition.RootResolver.Resolve<global::Compze.DbPool.IDbPool>().GetDatabase(DomainDatabase);

   ///<summary>Runs <paramref name="sql"/>, with <paramref name="parameters"/>, on a session of its own, as another program does, and returns the first<br/>
   /// column of its first row, if any.</summary>
   protected object? ExecuteScalar(string sql, params (string Name, object Value)[] parameters)
   {
      using var session = ReservedDatabase.OpenIndependentSession();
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

   static IDependencyInjectionContainer BuildComposition(TestDatabaseSchemas schemas, Action<TaggregateRowsBuilder> declare)
   {
      var builder = TestEnv.DIContainer.CreateTestingContainerBuilder();
      builder.Registrar.RegisterMatrixDbPoolIfNeeded(schemas);
      builder.Registrar.RequireIntegrationTestTypeMappings();
      builder.Registrar.RegisterTestDomainDatabaseWithMemoryImageSqlLayer(DomainDatabase);
      builder.Registrar.MemoryImageStateStore(store => store.StoreInDomainDatabase(declare));
      builder.Registrar.LocalTessagingEngine(_ => {});
      return builder.Build();
   }

   static void DeclareVocabSentenceAndDeck(TaggregateRowsBuilder database) =>
      database.Taggregate(dependencies => new StoredVocab(dependencies))
              .Index<StoredVocab, string>(it => [it.Question])
              .Taggregate(dependencies => new StoredSentence(dependencies))
              .Taggregate(StoredDeck.Empty);

   protected static void RunInUnitOfWork(IDependencyInjectionContainer memoryImage, Action<ITaggregateStoreUpdater> work) =>
      memoryImage.ScopeFactory.ExecuteUnitOfWork(unitOfWork => work(unitOfWork.Resolve<ITaggregateStoreUpdater>()));

   protected static ITaggregateStoreReader GetReader(IDependencyInjectionContainer memoryImage) => memoryImage.RootResolver.Resolve<ITaggregateStoreReader>();

   protected static IMemoryImageStateStore GetStore(IDependencyInjectionContainer memoryImage) => memoryImage.RootResolver.Resolve<IMemoryImageStateStore>();

   static IReadOnlySet<EntityId> GetSentenceIds(IDependencyInjectionContainer memoryImage) =>
      memoryImage.RootResolver.Resolve<ITaggregateStoreBulkReader>().GetAllReferences<StoredSentence>().Select(it => it.Id).ToHashSet();

   protected static IReadOnlyCollection<EntityId> GetVocabIdsByQuestion(IDependencyInjectionContainer memoryImage, string question) =>
      [..memoryImage.RootResolver.Resolve<ITaggregateIndex<StoredVocab, string>>().Lookup(question).Select(it => it.Id)];

   protected override async Task DisposeAsyncInternal()
   {
      if(_memoryImage != null) await _memoryImage.StopEngineAndDisposeAsync();
      await _composition.DisposeAsync();
   }

   public class after_a_unit_of_work_adds_a_vocab : Given_a_memory_image_state_store_stored_in_the_domain_database
   {
      public after_a_unit_of_work_adds_a_vocab() => RunInUnitOfWork(MemoryImage, taggregates => StoredVocab.Create(taggregates, VocabId, "taberu"));

      [PCT] public async Task the_next_memory_image_has_the_vocab_with_its_question() =>
         GetReader(await RestartMemoryImageAsync()).Get<StoredVocab>(VocabId).Question.Must().Be("taberu");

      [PCT] public async Task the_next_memory_images_index_finds_the_vocab_by_its_question() =>
         GetVocabIdsByQuestion(await RestartMemoryImageAsync(), "taberu").Must().SequenceEqual([VocabId]);

      [PCT] public async Task the_next_memory_image_has_the_vocab_with_the_id_its_snapshot_holds() =>
         GetReader(await RestartMemoryImageAsync()).Get<StoredVocab>(VocabId).Id.Must().Be(VocabId);

      public class and_the_memory_image_loads_from_its_tables_again : after_a_unit_of_work_adds_a_vocab
      {
         readonly StorageChanges _changes;

         public and_the_memory_image_loads_from_its_tables_again() => _changes = GetStore(MemoryImage).LoadFromStorage();

         [PCT] public void it_reports_nothing_added_changed_or_removed() =>
            new { _changes.Added, _changes.Changed, _changes.Removed }.Must().Satisfy(it => it.Added.Count == 0 && it.Changed.Count == 0 && it.Removed.Count == 0);

         [PCT] public void it_still_has_the_vocab() => GetReader(MemoryImage).Get<StoredVocab>(VocabId).Question.Must().Be("taberu");
      }

      public class and_a_unit_of_work_changes_its_meaning : after_a_unit_of_work_adds_a_vocab
      {
         public and_a_unit_of_work_changes_its_meaning() => RunInUnitOfWork(MemoryImage, taggregates => taggregates.GetForUpdate<StoredVocab>(VocabId).ChangeMeaning("to eat"));

         [PCT] public async Task the_next_memory_image_has_the_meaning() => GetReader(await RestartMemoryImageAsync()).Get<StoredVocab>(VocabId).Meaning.Must().Be("to eat");
      }

      public class and_a_unit_of_work_changes_its_question : after_a_unit_of_work_adds_a_vocab
      {
         public and_a_unit_of_work_changes_its_question() => RunInUnitOfWork(MemoryImage, taggregates => taggregates.GetForUpdate<StoredVocab>(VocabId).ChangeQuestion("nomu"));

         [PCT] public async Task the_next_memory_images_index_finds_the_vocab_by_its_new_question() => GetVocabIdsByQuestion(await RestartMemoryImageAsync(), "nomu").Must().SequenceEqual([VocabId]);

         [PCT] public async Task the_next_memory_images_index_finds_nothing_by_its_old_question() => GetVocabIdsByQuestion(await RestartMemoryImageAsync(), "taberu").Must().BeEmpty();
      }

      public class and_a_unit_of_work_deletes_it : after_a_unit_of_work_adds_a_vocab
      {
         public and_a_unit_of_work_deletes_it() => RunInUnitOfWork(MemoryImage, taggregates => taggregates.GetForUpdate<StoredVocab>(VocabId).Delete());

         [PCT] public async Task the_next_memory_image_has_no_such_vocab() => GetReader(await RestartMemoryImageAsync()).TryGet<StoredVocab>(VocabId, out _).Must().BeFalse();

         public class and_a_unit_of_work_adds_a_vocab_with_its_id_again : and_a_unit_of_work_deletes_it
         {
            public and_a_unit_of_work_adds_a_vocab_with_its_id_again() => RunInUnitOfWork(MemoryImage, taggregates => StoredVocab.Create(taggregates, VocabId, "nomu"));

            [PCT] public async Task the_next_memory_image_has_the_new_vocab() => GetReader(await RestartMemoryImageAsync()).Get<StoredVocab>(VocabId).Question.Must().Be("nomu");
         }
      }

      public class and_the_memory_image_writes_every_taggregate_anew : after_a_unit_of_work_adds_a_vocab
      {
         public and_the_memory_image_writes_every_taggregate_anew() => GetStore(MemoryImage).WriteAllToStorage();

         [PCT] public async Task the_next_memory_image_has_the_vocab() => GetReader(await RestartMemoryImageAsync()).Get<StoredVocab>(VocabId).Question.Must().Be("taberu");

         [PCT] public void loading_from_the_tables_again_reports_nothing_changed() => GetStore(MemoryImage).LoadFromStorage().Changed.Must().BeEmpty();
      }

      public class and_a_unit_of_work_that_changes_its_meaning_fails_as_its_transaction_prepares : after_a_unit_of_work_adds_a_vocab
      {
         public and_a_unit_of_work_that_changes_its_meaning_fails_as_its_transaction_prepares() =>
            Invoking(() => RunInUnitOfWork(MemoryImage, taggregates =>
            {
               taggregates.GetForUpdate<StoredVocab>(VocabId).ChangeMeaning("to eat");
               Transaction.Current!.FailOnPrepare();
            })).Must().Throw<TransactionAbortedException>();

         [PCT] public void the_memory_image_still_has_the_vocab_without_a_meaning() => GetReader(MemoryImage).Get<StoredVocab>(VocabId).Meaning.Must().Be("");

         [PCT] public async Task the_next_memory_image_has_the_vocab_without_a_meaning() => GetReader(await RestartMemoryImageAsync()).Get<StoredVocab>(VocabId).Meaning.Must().Be("");
      }
   }

   public class after_forty_units_of_work_add_cards_to_one_deck_from_many_threads_at_once : Given_a_memory_image_state_store_stored_in_the_domain_database
   {
      const int Cards = 40;
      readonly EntityId _deckId = new(Guid.NewGuid());

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         RunInUnitOfWork(MemoryImage, taggregates => StoredDeck.Create(taggregates, _deckId));
         //Each unit of work on a thread of its own, as a test's blocking actors are: forty of them blocked on thread-pool threads
         //starved the pool, and on Linux a synchronous socket read completes only once a pool thread handles the socket's event, so
         //the unit of work holding the deck waited for its database's response as long as the pool took to grow (2026-11-25).
         var cardAdditions = Enumerable.Range(0, Cards).Select(card => Task.RunOnDedicatedThreadAsync(() => AddCard($"card {card}"))).ToArray();
         //They take a second or two. Far longer means a unit of work holding the deck's lock is stalled: the dump shows on what.
         await Task.WhenAll(cardAdditions).WaitWithTimeoutDumpAsync(TimeSpan.FromSeconds(10), $"the {cardAdditions.Length} units of work adding cards to one deck");
      }

      void AddCard(string text) => RunInUnitOfWork(MemoryImage, taggregates => taggregates.GetForUpdate<StoredDeck>(_deckId).AddCard(text));

      [PCT] public void the_memory_image_has_every_card() => GetReader(MemoryImage).Get<StoredDeck>(_deckId).Cards.InCreationOrder.Count.Must().Be(Cards);

      [PCT] public async Task the_next_memory_image_has_every_card() => GetReader(await RestartMemoryImageAsync()).Get<StoredDeck>(_deckId).Cards.InCreationOrder.Count.Must().Be(Cards);
   }

   public class after_forty_units_of_work_each_add_a_sentence_from_many_threads_at_once : Given_a_memory_image_state_store_stored_in_the_domain_database
   {
      const int Sentences = 40;
      readonly IReadOnlyList<EntityId> _sentenceIds = [..Enumerable.Range(0, Sentences).Select(_ => new EntityId(Guid.NewGuid()))];

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         var memoryImage = MemoryImage;
         //Rows of taggregates of their own, written at once: each unit of work on a thread of its own, as the deck's are above.
         var sentenceAdditions = _sentenceIds.Select(id => Task.RunOnDedicatedThreadAsync(() => RunInUnitOfWork(memoryImage, taggregates => StoredSentence.Create(taggregates, id, $"sentence {id}")))).ToArray();
         await Task.WhenAll(sentenceAdditions).WaitWithTimeoutDumpAsync(TimeSpan.FromSeconds(10), $"the {sentenceAdditions.Length} units of work adding a sentence each");
      }

      [PCT] public async Task the_next_memory_image_has_every_sentence() =>
         GetSentenceIds(await RestartMemoryImageAsync()).Must().Satisfy(it => it.SetEquals(_sentenceIds));
   }
}
