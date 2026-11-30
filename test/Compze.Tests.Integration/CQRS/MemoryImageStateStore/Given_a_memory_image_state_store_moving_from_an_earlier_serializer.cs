using Compze.Abstractions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Hosting.Testing;
using Compze.Hosting.Testing.Wiring;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Sql.Sqlite.Wiring;
using Compze.Tessaging.Engine.Wiring;
using Compze.Teventive.MemoryImageStateStore;
using Compze.Teventive.MemoryImageStateStore.Sqlite.Wiring;
using Compze.Teventive.TaggregateStores;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.XUnit;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.CQRS.MemoryImageStateStore;

///<summary>The migration build's move of a store's storage from what an earlier serializer wrote: a store that holds a vocab, "taberu",<br/>
/// which a store not reading what an earlier serializer wrote added, and then stores declared to read it once, each a container of its<br/>
/// own on the same storage, one after the other, as each start of an application is.</summary>
///<remarks>The earlier serializer here reads what Compze's serializer wrote, with the question in capitals, so that a specification sees<br/>
/// which snapshots it read, and counts its reads.</remarks>
public abstract class Given_a_memory_image_state_store_moving_from_an_earlier_serializer : UniversalTestBase
{
   readonly List<IDependencyInjectionContainer> _containers = [];
   int _readsByTheEarlierSerializer;

   protected TaggregateId VocabId { get; } = new(Guid.NewGuid());

   protected int ReadsByTheEarlierSerializer => Volatile.Read(ref _readsByTheEarlierSerializer);

   protected Given_a_memory_image_state_store_moving_from_an_earlier_serializer()
   {
      var first = AStartedStore(readingOnceWhatAnEarlierSerializerWrote: false);
      first.ScopeFactory.ExecuteUnitOfWork(unitOfWork => unitOfWork.Resolve<ITaggregateStoreUpdater>().Add(StoredVocab.Create(VocabId, "taberu")));
      DisposeOf(first);
   }

   ///<summary>A store on the storage, whose earlier starts have all been disposed.</summary>
   protected IDependencyInjectionContainer AStartedStore(bool readingOnceWhatAnEarlierSerializerWrote)
   {
      var builder = TestEnv.DIContainer.CreateTestingContainerBuilder();
      Compose(builder.Registrar);
      builder.Registrar.CurrentTestsSerializersIfNotClonedContainer().MemoryImageStateStore(store =>
      {
         store.Taggregate(() => new StoredVocab());
         if(readingOnceWhatAnEarlierSerializerWrote) store.ReadingOnceWhatAnEarlierSerializerWrote(ReadAsTheEarlierSerializerWroteIt);
         DeclareTheStorage(store);
      });
      builder.Registrar.LocalTessagingEngine(_ => {});
      var container = builder.Build();
      _containers.Add(container);
      container.RootResolver.Resolve<IMemoryImageStateStore>().LoadFromStorage();
      return container;
   }

   protected void DisposeOf(IDependencyInjectionContainer container)
   {
      _containers.Remove(container);
      container.Dispose();
   }

   protected static string QuestionOfTheVocabIn(IDependencyInjectionContainer store, TaggregateId id) => store.RootResolver.Resolve<ITaggregateStoreReader>().Get<StoredVocab>(id).Question;

   object? ReadAsTheEarlierSerializerWroteIt(Type snapshotType, string text)
   {
      snapshotType.Must().Be(typeof(StoredVocabSnapshot));
      Interlocked.Increment(ref _readsByTheEarlierSerializer);
      var vocab = SnapshotTexts.VocabIn(text);
      return new StoredVocabSnapshot(vocab.Id, vocab.Question.ToUpperInvariant(), vocab.Meaning);
   }

   protected virtual void Compose(IComponentRegistrar registrar) {}

   protected abstract void DeclareTheStorage(MemoryImageStateStoreBuilder store);

   protected override async Task DisposeAsyncInternal()
   {
      foreach(var container in _containers) await container.DisposeAsync();
   }

   public class kept_in_files : Given_a_memory_image_state_store_moving_from_an_earlier_serializer
   {
      readonly DirectoryInfo _folder = new(Path.Combine(Path.GetTempPath(), "compze-state-store-moving-from-an-earlier-serializer", Guid.NewGuid().ToString("N")));

      string VocabFile => Path.Combine(_folder.FullName, "vocab", VocabId.Value.ToString("N")[..2], $"{VocabId.Value}.json");

      protected override void DeclareTheStorage(MemoryImageStateStoreBuilder store) => store.StoredInJsonFiles(_folder, files => files.FolderOf<StoredVocab>("vocab"));

      protected override async Task DisposeAsyncInternal()
      {
         await base.DisposeAsyncInternal();
         if(_folder.Exists) _folder.Delete(recursive: true);
      }

      public class when_a_store_reading_once_what_an_earlier_serializer_wrote_starts : kept_in_files
      {
         readonly IDependencyInjectionContainer _store;

         public when_a_store_reading_once_what_an_earlier_serializer_wrote_starts() => _store = AStartedStore(readingOnceWhatAnEarlierSerializerWrote: true);

         [PCT] public void the_earlier_serializer_read_the_vocab_once() => ReadsByTheEarlierSerializer.Must().Be(1);
         [PCT] public void the_store_holds_the_vocab_as_the_earlier_serializer_read_it() => QuestionOfTheVocabIn(_store, VocabId).Must().Be("TABERU");
         [PCT] public void the_vocabs_file_holds_what_compzes_serializer_makes_of_it() =>
            File.ReadAllText(VocabFile).Must().Be(SnapshotTexts.AsCompzesSerializerWritesIt(new StoredVocabSnapshot(VocabId, "TABERU", "")));

         public class and_another_store_reading_once_what_an_earlier_serializer_wrote_starts_after_it : when_a_store_reading_once_what_an_earlier_serializer_wrote_starts
         {
            readonly IDependencyInjectionContainer _next;

            public and_another_store_reading_once_what_an_earlier_serializer_wrote_starts_after_it()
            {
               DisposeOf(_store);
               _next = AStartedStore(readingOnceWhatAnEarlierSerializerWrote: true);
            }

            [PCT] public void the_earlier_serializer_reads_nothing_more() => ReadsByTheEarlierSerializer.Must().Be(1);
            [PCT] public void the_store_holds_the_vocab_as_compzes_serializer_wrote_it() => QuestionOfTheVocabIn(_next, VocabId).Must().Be("TABERU");
         }

         ///<summary>As on a fresh clone of the files, after they were moved and committed: version control ignores the store's own folder.</summary>
         public class and_its_own_folder_is_gone_when_another_store_reading_once_what_an_earlier_serializer_wrote_starts : when_a_store_reading_once_what_an_earlier_serializer_wrote_starts
         {
            readonly IDependencyInjectionContainer _next;

            public and_its_own_folder_is_gone_when_another_store_reading_once_what_an_earlier_serializer_wrote_starts()
            {
               DisposeOf(_store);
               Directory.Delete(Path.Combine(_folder.FullName, ".state-store"), recursive: true);
               _next = AStartedStore(readingOnceWhatAnEarlierSerializerWrote: true);
            }

            [PCT] public void the_earlier_serializer_reads_nothing_more() => ReadsByTheEarlierSerializer.Must().Be(1);
            [PCT] public void the_store_holds_the_vocab_as_compzes_serializer_wrote_it() => QuestionOfTheVocabIn(_next, VocabId).Must().Be("TABERU");
         }

         public class and_a_store_not_reading_what_an_earlier_serializer_wrote_starts_after_it : when_a_store_reading_once_what_an_earlier_serializer_wrote_starts
         {
            readonly IDependencyInjectionContainer _next;

            public and_a_store_not_reading_what_an_earlier_serializer_wrote_starts_after_it()
            {
               DisposeOf(_store);
               _next = AStartedStore(readingOnceWhatAnEarlierSerializerWrote: false);
            }

            [PCT] public void the_store_holds_the_vocab_as_compzes_serializer_wrote_it() => QuestionOfTheVocabIn(_next, VocabId).Must().Be("TABERU");
         }
      }
   }

   public class kept_in_the_tables_of_a_SQLite_database_in_a_file : Given_a_memory_image_state_store_moving_from_an_earlier_serializer
   {
      static readonly DirectoryInfo Folders = new(Path.Combine(Path.GetTempPath(), "compze-state-store-moving-from-an-earlier-serializer-in-tables"));
      DirectoryInfo? _folder;

      DirectoryInfo Folder => _folder ??= Directory.CreateDirectory(Path.Combine(Folders.FullName, Guid.NewGuid().ToString("N")));

      protected override void Compose(IComponentRegistrar registrar) => registrar.SqliteDomainDatabase(new FileInfo(Path.Combine(Folder.FullName, "domain.sqlite"))).SqliteMemoryImageStateStoreSqlLayer();

      protected override void DeclareTheStorage(MemoryImageStateStoreBuilder store) => store.StoredInTheDomainDatabase(rows => rows.ClassNamed<StoredVocab>("vocab"));

      protected override async Task DisposeAsyncInternal()
      {
         await base.DisposeAsyncInternal();
         if(_folder is { Exists: true }) _folder.Delete(recursive: true);
      }

      public class when_a_store_reading_once_what_an_earlier_serializer_wrote_starts : kept_in_the_tables_of_a_SQLite_database_in_a_file
      {
         readonly IDependencyInjectionContainer _store;

         public when_a_store_reading_once_what_an_earlier_serializer_wrote_starts() => _store = AStartedStore(readingOnceWhatAnEarlierSerializerWrote: true);

         [PCT] public void the_earlier_serializer_read_the_vocab_once() => ReadsByTheEarlierSerializer.Must().Be(1);
         [PCT] public void the_store_holds_the_vocab_as_the_earlier_serializer_read_it() => QuestionOfTheVocabIn(_store, VocabId).Must().Be("TABERU");

         public class and_another_store_reading_once_what_an_earlier_serializer_wrote_starts_after_it : when_a_store_reading_once_what_an_earlier_serializer_wrote_starts
         {
            readonly IDependencyInjectionContainer _next;

            public and_another_store_reading_once_what_an_earlier_serializer_wrote_starts_after_it()
            {
               DisposeOf(_store);
               _next = AStartedStore(readingOnceWhatAnEarlierSerializerWrote: true);
            }

            [PCT] public void the_earlier_serializer_reads_nothing_more() => ReadsByTheEarlierSerializer.Must().Be(1);
            [PCT] public void the_store_holds_the_vocab_as_compzes_serializer_wrote_it() => QuestionOfTheVocabIn(_next, VocabId).Must().Be("TABERU");
         }

         public class and_a_store_not_reading_what_an_earlier_serializer_wrote_starts_after_it : when_a_store_reading_once_what_an_earlier_serializer_wrote_starts
         {
            readonly IDependencyInjectionContainer _next;

            public and_a_store_not_reading_what_an_earlier_serializer_wrote_starts_after_it()
            {
               DisposeOf(_store);
               _next = AStartedStore(readingOnceWhatAnEarlierSerializerWrote: false);
            }

            [PCT] public void the_store_holds_the_vocab_as_compzes_serializer_wrote_it() => QuestionOfTheVocabIn(_next, VocabId).Must().Be("TABERU");
         }
      }
   }
}
