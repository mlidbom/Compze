using Compze.Teventive.Taggregates.BaseClasses;
using Compze.Abstractions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Tests.Infrastructure.FileSystem;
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
using Compze.UnitOfWork;
using Compze.Tests.Common.Wiring;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.CQRS.MemoryImageStateStore;

///<summary>A memory image state store keeping 2,500 vocabs in JSON files on a file system in memory, starting from a MemoryPack cache: more vocabs<br/>
/// than a loading thread takes at a time, and than one part of the cache holds. A unit of work added them, each with a meaning of its own. Each<br/>
/// vocab's restore tells the container's <see cref="RecordedThreads"/> the thread it runs on. Two indexes file them: one by the keys each<br/>
/// meaning gives, <see cref="KeysOfTheMeaning"/>, whose key function tells <see cref="_keyFunctionThreads"/> the thread it runs on, and one<br/>
/// by the length of the meaning.</summary>
public class Given_a_memory_image_state_store_kept_in_files_holding_2500_vocabs : UniversalTestBase
{
   const int Vocabs = 2_500;

   readonly DirectoryInfo _folder = TestProcessDirectory.NotYetCreatedDirectoryIn("compze-state-store-loading-threads");
   readonly IDependencyInjectionContainer _store;
   readonly IReadOnlyList<EntityId> _vocabIds = [..Enumerable.Range(0, Vocabs).Select(_ => new EntityId(Guid.NewGuid()))];
   readonly RecordedThreads _keyFunctionThreads = new();

   ///<summary>The store, loading on at most <paramref name="loadingOnThreads"/> threads.</summary>
   protected Given_a_memory_image_state_store_kept_in_files_holding_2500_vocabs(int loadingOnThreads)
   {
      var builder = TestEnv.DIContainer.CreateTestingContainerBuilder();
      builder.Registrar.Register(Singleton.For<RecordedThreads>().CreatedBy(() => new RecordedThreads()));
      builder.Registrar.CurrentTestsSerializersIfNotClonedContainer().MemoryImageStateStore(store => store.Taggregate(TrackedTransient.For<ThreadRecordingVocab>().CreatedBy((TaggregateDependencies dependencies, RecordedThreads threads) => new ThreadRecordingVocab(dependencies, threads)))
                                                 .LoadingOnThreads(loadingOnThreads)
                                                 .Index<ThreadRecordingVocab, string>(vocab =>
                                                  {
                                                     _keyFunctionThreads.Record();
                                                     return KeysOfTheMeaning(vocab.Meaning);
                                                  })
                                                 .Index<ThreadRecordingVocab, int>(vocab => [vocab.Meaning.Length])
                                                 .StoredInJsonFiles(_folder, files => files.StartingFromAMemoryPackCache()
                                                                                                .OnAFileSystemInMemory()
                                                                                                .FolderOf<ThreadRecordingVocab>("vocab")));
      builder.Registrar.LocalTessagingEngine(_ => {});
      _store = builder.Build();
      _store.ScopeFactory.ExecuteUnitOfWork(unitOfWork =>
      {
         var taggregates = unitOfWork.Resolve<ITaggregateStoreUpdater>();
         foreach(var (id, index) in _vocabIds.Select((id, index) => (id, index))) ThreadRecordingVocab.Create(taggregates, id, $"question {index}", $"meaning {index}");
      });
   }

   RecordedThreads RestoringThreads => _store.RootResolver.Resolve<RecordedThreads>();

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

   const string EveryVocab = "every vocab";
   const string MeaningTheKeyFunctionThrowsFor = "a meaning the key function throws for";

   ///<summary>The keys the index by meaning files a vocab of <paramref name="meaning"/> under: the meaning, the meanings that end in the same<br/>
   /// character, of which there are ten, and the key every vocab shares. Throws for <see cref="MeaningTheKeyFunctionThrowsFor"/>.</summary>
   static IReadOnlyList<string> KeysOfTheMeaning(string meaning) =>
      meaning == MeaningTheKeyFunctionThrowsFor
         ? throw new InvalidOperationException($"The key function throws for \"{meaning}\".")
         : [meaning, $"meanings ending in {meaning[^1]}", EveryVocab];

   ITaggregateIndex<ThreadRecordingVocab, string> ByMeaning => _store.RootResolver.Resolve<ITaggregateIndex<ThreadRecordingVocab, string>>();

   ITaggregateIndex<ThreadRecordingVocab, int> ByLengthOfTheMeaning => _store.RootResolver.Resolve<ITaggregateIndex<ThreadRecordingVocab, int>>();

   ///<summary>Each key the indexes file a vocab under for a meaning the unit of work gave a vocab, or <paramref name="changedMeaning"/>, with the<br/>
   /// ids of the vocabs the indexes file under it: as the indexes file them.</summary>
   IReadOnlyList<string> KeysWithTheVocabsFiledUnderThem(string? changedMeaning = null) =>
      KeysWithTheVocabsUnderThem(changedMeaning, key => ByMeaning.Lookup(key).Select(it => it.Id), length => ByLengthOfTheMeaning.Lookup(length).Select(it => it.Id));

   ///<summary>Each key the indexes file a vocab under for a meaning the unit of work gave a vocab, or <paramref name="changedMeaning"/>, with the<br/>
   /// ids of the vocabs whose meaning gives it: the meaning the unit of work gave each, the vocab of index <paramref name="changedIndex"/>, if any,<br/>
   /// having <paramref name="changedMeaning"/> instead.</summary>
   IReadOnlyList<string> KeysWithTheVocabsTheirMeaningsGive(int? changedIndex = null, string? changedMeaning = null)
   {
      var meanings = _vocabIds.Select((id, index) => (Id: id, Meaning: index == changedIndex ? changedMeaning! : $"meaning {index}")).ToList();
      var byKey = meanings.SelectMany(vocab => KeysOfTheMeaning(vocab.Meaning).Select(key => (Key: key, vocab.Id))).ToLookup(it => it.Key, it => it.Id);
      var byLength = meanings.ToLookup(it => it.Meaning.Length, it => it.Id);
      return KeysWithTheVocabsUnderThem(changedMeaning, key => byKey[key], length => byLength[length]);
   }

   ///<summary>Each key the indexes file a vocab under for a meaning the unit of work gave a vocab, or <paramref name="changedMeaning"/>, with the<br/>
   /// ids <paramref name="underTheKey"/> or <paramref name="underTheLength"/> gives for it, in the order of the ids.</summary>
   static IReadOnlyList<string> KeysWithTheVocabsUnderThem(string? changedMeaning, Func<string, IEnumerable<EntityId>> underTheKey, Func<int, IEnumerable<EntityId>> underTheLength)
   {
      IReadOnlyList<string> meanings = [..Enumerable.Range(0, Vocabs).Select(index => $"meaning {index}"), ..changedMeaning is null ? [] : new[] { changedMeaning }];
      return [..meanings.SelectMany(KeysOfTheMeaning).Distinct().Select(key => $"{key}: {IdsIn(underTheKey(key))}"),
              ..meanings.Select(it => it.Length).Distinct().Select(length => $"{length} characters: {IdsIn(underTheLength(length))}")];

      static string IdsIn(IEnumerable<EntityId> ids) => string.Join(", ", ids.Select(it => it.Value).Order());
   }

   void Reload() => _store.RootResolver.Resolve<IMemoryImageStateStore>().LoadFromStorage();

   protected override async Task DisposeAsyncInternal() => await _store.StopTheEngineAndDisposeAsync();

   public class loading_on_four_threads : Given_a_memory_image_state_store_kept_in_files_holding_2500_vocabs
   {
      public loading_on_four_threads() : base(loadingOnThreads: 4) {}

      public class when_each_restore_waits_for_one_on_another_thread_and_the_store_reloads_reading_every_file : loading_on_four_threads
      {
         public when_each_restore_waits_for_one_on_another_thread_and_the_store_reloads_reading_every_file()
         {
            RestoringThreads.BeginRecording(eachWaitsForOneOnAnotherThread: true);
            Reload();
         }

         [PCT] public void the_store_has_every_vocab_with_its_meaning() => MeaningsOfTheVocabs.Must().SequenceEqual(MeaningsGiven());

         [PCT] public void the_restores_ran_on_more_than_one_thread() => RestoringThreads.Threads.Must().Satisfy(it => it.Count > 1);

         [PCT] public void the_indexes_file_each_vocab_under_the_keys_its_meaning_gives() => KeysWithTheVocabsFiledUnderThem().Must().SequenceEqual(KeysWithTheVocabsTheirMeaningsGive());

         public class and_reloads_again_from_its_load_cache : when_each_restore_waits_for_one_on_another_thread_and_the_store_reloads_reading_every_file
         {
            public and_reloads_again_from_its_load_cache()
            {
               RestoringThreads.BeginRecording(eachWaitsForOneOnAnotherThread: true);
               Reload();
            }

            [PCT] public void the_store_still_has_every_vocab_with_its_meaning() => MeaningsOfTheVocabs.Must().SequenceEqual(MeaningsGiven());

            [PCT] public void the_restores_from_the_cache_ran_on_more_than_one_thread() => RestoringThreads.Threads.Must().Satisfy(it => it.Count > 1);

            [PCT] public void the_indexes_still_file_each_vocab_under_the_keys_its_meaning_gives() => KeysWithTheVocabsFiledUnderThem().Must().SequenceEqual(KeysWithTheVocabsTheirMeaningsGive());
         }
      }

      public class when_each_key_function_of_the_index_by_meaning_waits_for_one_on_another_thread_and_the_store_reloads : loading_on_four_threads
      {
         public when_each_key_function_of_the_index_by_meaning_waits_for_one_on_another_thread_and_the_store_reloads()
         {
            _keyFunctionThreads.BeginRecording(eachWaitsForOneOnAnotherThread: true);
            Reload();
         }

         [PCT] public void the_key_functions_ran_on_more_than_one_thread() => _keyFunctionThreads.Threads.Must().Satisfy(it => it.Count > 1);

         [PCT] public void the_indexes_file_each_vocab_under_the_keys_its_meaning_gives() => KeysWithTheVocabsFiledUnderThem().Must().SequenceEqual(KeysWithTheVocabsTheirMeaningsGive());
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

            [PCT] public void the_indexes_file_the_changed_vocab_under_the_keys_of_its_changed_meaning_and_every_other_under_those_of_its_meaning() =>
               KeysWithTheVocabsFiledUnderThem(changedMeaning: "changed").Must().SequenceEqual(KeysWithTheVocabsTheirMeaningsGive(changedIndex: 1_234, changedMeaning: "changed"));
         }

         public class and_one_vocabs_file_is_changed_behind_it_to_a_meaning_the_key_function_throws_for : when_the_store_reloads_reading_every_file
         {
            public and_one_vocabs_file_is_changed_behind_it_to_a_meaning_the_key_function_throws_for() =>
               Files.WriteAllText(FileOfVocab(1_234), Files.ReadAllText(FileOfVocab(1_234)).Replace("\"meaning 1234\"", $"\"{MeaningTheKeyFunctionThrowsFor}\"", StringComparison.Ordinal));

            [PCT] public void reloading_fails_with_what_the_key_function_threw() =>
               Invoking(Reload).Must().Throw<InvalidOperationException>().Which.Message.Must().Be($"The key function throws for \"{MeaningTheKeyFunctionThrowsFor}\".");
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
            RestoringThreads.BeginRecording(eachWaitsForOneOnAnotherThread: false);
            _keyFunctionThreads.BeginRecording(eachWaitsForOneOnAnotherThread: false);
            Reload();
         }

         [PCT] public void the_store_has_every_vocab_with_its_meaning() => MeaningsOfTheVocabs.Must().SequenceEqual(MeaningsGiven());

         [PCT] public void every_restore_ran_on_the_thread_that_reloads() => RestoringThreads.Threads.Must().SequenceEqual([_theThreadThatReloads]);

         [PCT] public void every_key_function_ran_on_the_thread_that_reloads() => _keyFunctionThreads.Threads.Must().SequenceEqual([_theThreadThatReloads]);

         [PCT] public void the_indexes_file_each_vocab_under_the_keys_its_meaning_gives() => KeysWithTheVocabsFiledUnderThem().Must().SequenceEqual(KeysWithTheVocabsTheirMeaningsGive());
      }
   }
}
