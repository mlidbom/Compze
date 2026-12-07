using Compze.Abstractions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging.Engine.Wiring;
using Compze.Teventive.MemoryImageStateStore;
using Compze.Teventive.MemoryImageStateStore.MemoryPack;
using Compze.Teventive.MemoryImageStateStore.Testing;
using Compze.Teventive.TaggregateStores;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.XUnit;
using static Compze.Must.MustActions;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.CQRS.MemoryImageStateStore;

///<summary>A memory image state store keeping 2,500 vocabs in JSON files on a file system in memory, starting from a MemoryPack cache: more vocabs<br/>
/// than a loading thread takes at a time, and than one part of the cache holds. A unit of work added them, each with a meaning of its own. Each<br/>
/// vocab's restore tells the container's <see cref="RestoringThreads"/> the thread it runs on.</summary>
public class Given_a_memory_image_state_store_kept_in_files_holding_2500_vocabs : UniversalTestBase
{
   const int Vocabs = 2_500;

   readonly DirectoryInfo _folder = new(Path.Combine(Path.GetTempPath(), "compze-state-store-loading-threads", Guid.NewGuid().ToString("N")));
   readonly IDependencyInjectionContainer _store;
   readonly IReadOnlyList<EntityId> _vocabIds = [..Enumerable.Range(0, Vocabs).Select(_ => new EntityId(Guid.NewGuid()))];

   ///<summary>The store, loading on at most <paramref name="loadingOnThreads"/> threads.</summary>
   protected Given_a_memory_image_state_store_kept_in_files_holding_2500_vocabs(int loadingOnThreads)
   {
      var builder = TestEnv.DIContainer.CreateTestingContainerBuilder();
      builder.Registrar.Register(Singleton.For<RestoringThreads>().CreatedBy(() => new RestoringThreads()));
      builder.Registrar.CurrentTestsSerializersIfNotClonedContainer().MemoryImageStateStore(store => store.Taggregate(TrackedTransient.For<ThreadRecordingVocab>().CreatedBy((RestoringThreads threads) => new ThreadRecordingVocab(threads)))
                                                 .LoadingOnThreads(loadingOnThreads)
                                                 .StoredInJsonFiles(_folder, files => files.StartingFromAMemoryPackCache()
                                                                                                .OnAFileSystemInMemory()
                                                                                                .FolderOf<ThreadRecordingVocab>("vocab")));
      builder.Registrar.LocalTessagingEngine(_ => {});
      _store = builder.Build();
      _store.ScopeFactory.ExecuteUnitOfWork(unitOfWork =>
      {
         var taggregates = unitOfWork.Resolve<ITaggregateStoreUpdater>();
         foreach(var (id, index) in _vocabIds.Select((id, index) => (id, index))) taggregates.Add(ThreadRecordingVocab.Create(RestoringThreads, id, $"question {index}", $"meaning {index}"));
      });
   }

   RestoringThreads RestoringThreads => _store.RootResolver.Resolve<RestoringThreads>();

   IFileSystemInMemory Files => _store.RootResolver.Resolve<IFileSystemInMemory>();

   string CacheFile => Path.Combine(_folder.FullName, ".state-store", "vocab.load-cache");

   string FileOfVocab(int index) => _store.RootResolver.Resolve<ITaggregateJsonFiles>().PathOf<ThreadRecordingVocab>(_vocabIds[index]);

   ///<summary>Each vocab's id with its meaning, as the store holds them, in the order of the ids.</summary>
   IReadOnlyList<string> MeaningsOfTheVocabs =>
      [.._store.RootResolver.Resolve<ITaggregateStoreBulkReader>().ReferencesToAll<ThreadRecordingVocab>().Select(it => $"{it.Id.Value}: {it.Current.Meaning}").Order(StringComparer.Ordinal)];

   ///<summary>Each vocab's id with the meaning the unit of work gave it, the vocab of index <paramref name="changedIndex"/>, if any, with<br/>
   /// <paramref name="changedMeaning"/> instead, in the order of the ids.</summary>
   IReadOnlyList<string> MeaningsGiven(int? changedIndex = null, string? changedMeaning = null) =>
      [.._vocabIds.Select((id, index) => $"{id.Value}: {(index == changedIndex ? changedMeaning : $"meaning {index}")}").Order(StringComparer.Ordinal)];

   void Reload() => _store.RootResolver.Resolve<IMemoryImageStateStore>().LoadFromStorage();

   protected override async Task DisposeAsyncInternal() => await _store.DisposeAsync();

   public class loading_on_four_threads : Given_a_memory_image_state_store_kept_in_files_holding_2500_vocabs
   {
      public loading_on_four_threads() : base(loadingOnThreads: 4) {}

      public class when_each_restore_waits_for_one_on_another_thread_and_the_store_reloads_reading_every_file : loading_on_four_threads
      {
         public when_each_restore_waits_for_one_on_another_thread_and_the_store_reloads_reading_every_file()
         {
            RestoringThreads.BeginRecording(eachRestoreWaitsForOneOnAnotherThread: true);
            Reload();
         }

         [PCT] public void the_store_has_every_vocab_with_its_meaning() => MeaningsOfTheVocabs.Must().SequenceEqual(MeaningsGiven());

         [PCT] public void the_restores_ran_on_more_than_one_thread() => RestoringThreads.Threads.Must().Satisfy(it => it.Count > 1);

         public class and_reloads_again_from_its_load_cache : when_each_restore_waits_for_one_on_another_thread_and_the_store_reloads_reading_every_file
         {
            public and_reloads_again_from_its_load_cache()
            {
               RestoringThreads.BeginRecording(eachRestoreWaitsForOneOnAnotherThread: true);
               Reload();
            }

            [PCT] public void the_store_still_has_every_vocab_with_its_meaning() => MeaningsOfTheVocabs.Must().SequenceEqual(MeaningsGiven());

            [PCT] public void the_restores_from_the_cache_ran_on_more_than_one_thread() => RestoringThreads.Threads.Must().Satisfy(it => it.Count > 1);
         }
      }

      public class when_the_store_reloads_reading_every_file : loading_on_four_threads
      {
         public when_the_store_reloads_reading_every_file() => Reload();

         public class and_one_vocabs_file_is_changed_behind_it_and_it_reloads : when_the_store_reloads_reading_every_file
         {
            public and_one_vocabs_file_is_changed_behind_it_and_it_reloads()
            {
               Files.WriteAllText(FileOfVocab(1_234), Files.ReadAllText(FileOfVocab(1_234)).Replace("\"meaning 1234\"", "\"changed\"", StringComparison.Ordinal));
               Reload();
            }

            [PCT] public void the_store_has_the_changed_meaning_and_every_other_vocab_with_its_meaning() =>
               MeaningsOfTheVocabs.Must().SequenceEqual(MeaningsGiven(changedIndex: 1_234, changedMeaning: "changed"));
         }

         public class and_its_load_cache_is_replaced_by_content_of_another_format_as_an_earlier_version_wrote_and_it_reloads : when_the_store_reloads_reading_every_file
         {
            public and_its_load_cache_is_replaced_by_content_of_another_format_as_an_earlier_version_wrote_and_it_reloads()
            {
               Files.WriteAllText(CacheFile, "A load cache of a format this version doesn't write.");
               Reload();
            }

            [PCT] public void the_store_has_every_vocab_with_its_meaning() => MeaningsOfTheVocabs.Must().SequenceEqual(MeaningsGiven());

            [PCT] public void the_store_wrote_the_load_cache_anew() => Files.ReadAllText(CacheFile).Must().NotBe("A load cache of a format this version doesn't write.");
         }

         public class and_one_vocabs_file_is_replaced_by_text_that_isnt_json : when_the_store_reloads_reading_every_file
         {
            public and_one_vocabs_file_is_replaced_by_text_that_isnt_json() => Files.WriteAllText(FileOfVocab(1_234), "Not JSON.");

            [PCT] public void reloading_fails_naming_the_file() => Invoking(Reload).Must().Throw<InvalidOperationException>().Which.Message.Must().Contain(FileOfVocab(1_234));
         }
      }
   }

   public class loading_on_one_thread : Given_a_memory_image_state_store_kept_in_files_holding_2500_vocabs
   {
      public loading_on_one_thread() : base(loadingOnThreads: 1) {}

      public class when_the_store_reloads_reading_every_file : loading_on_one_thread
      {
         readonly int _theThreadThatReloads = Environment.CurrentManagedThreadId;

         public when_the_store_reloads_reading_every_file()
         {
            RestoringThreads.BeginRecording(eachRestoreWaitsForOneOnAnotherThread: false);
            Reload();
         }

         [PCT] public void the_store_has_every_vocab_with_its_meaning() => MeaningsOfTheVocabs.Must().SequenceEqual(MeaningsGiven());

         [PCT] public void every_restore_ran_on_the_thread_that_reloads() => RestoringThreads.Threads.Must().SequenceEqual([_theThreadThatReloads]);
      }
   }
}
