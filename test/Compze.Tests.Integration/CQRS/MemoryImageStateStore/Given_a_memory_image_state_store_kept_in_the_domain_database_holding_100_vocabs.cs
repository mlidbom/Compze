using Compze.Teventive.Taggregates.BaseClasses;
using Compze.Abstractions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Tests.Infrastructure.Matrix;
using static Compze.Hosting.Testing.Wiring.ContainerCloner;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging.Engine.Wiring;
using Compze.Teventive.MemoryImageStateStore;
using Compze.Teventive.TaggregateStores;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.XUnit;
using Compze.UnitOfWork;
using Compze.Tests.Common.Wiring;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.CQRS.MemoryImageStateStore;

///<summary>A memory image state store keeping 100 vocabs in the tables of a domain database of the current test's persistence layer, loading on at<br/>
/// most four threads: more vocabs than a loading thread takes at a time. A unit of work of the first memory image added them, each with a meaning<br/>
/// of its own. Each vocab's restore tells the container's <see cref="RecordedThreads"/> the thread it runs on.</summary>
public class Given_a_memory_image_state_store_kept_in_the_domain_database_holding_100_vocabs : UniversalTestBase
{
   const string DomainDatabase = "memory-image-state-store-loading-threads";
   const int Vocabs = 100;

   ///<summary>The container each memory image is a clone of: clones share its database of the test database pool. It never uses the store itself.</summary>
   readonly IDependencyInjectionContainer _composition;

   readonly IReadOnlyList<EntityId> _vocabIds = [..Enumerable.Range(0, Vocabs).Select(_ => new EntityId(Guid.NewGuid()))];
   IDependencyInjectionContainer _theMemoryImage;

   public Given_a_memory_image_state_store_kept_in_the_domain_database_holding_100_vocabs()
   {
      var builder = TestEnv.DIContainer.CreateTestingContainerBuilder();
      builder.Registrar.CurrentTestsDbPoolIfNotCloneContainer();
      builder.Registrar.RequireIntegrationTestTypeMappings();
      builder.Registrar.CurrentTestsDomainDatabaseWithTheMemoryImageStateStoresSqlLayer(DomainDatabase);
      builder.Registrar.Register(Singleton.For<RecordedThreads>().CreatedBy(() => new RecordedThreads()));
      builder.Registrar.CurrentTestsSerializersIfNotClonedContainer().MemoryImageStateStore(store => store.Taggregate(TrackedTransient.For<ThreadRecordingVocab>().CreatedBy((TaggregateDependencies dependencies, RecordedThreads threads) => new ThreadRecordingVocab(dependencies, threads)))
                                                                                                   .LoadingOnThreads(4)
                                                                                                   .StoredInTheDomainDatabase(rows => rows.ClassNamed<ThreadRecordingVocab>("vocab")));
      builder.Registrar.LocalTessagingEngine(_ => {});
      _composition = builder.Build();
      _theMemoryImage = _composition.CloneAndBuild();
      _theMemoryImage.ScopeFactory.ExecuteUnitOfWork(unitOfWork =>
      {
         var taggregates = unitOfWork.Resolve<ITaggregateStoreUpdater>();
         foreach(var (id, index) in _vocabIds.Select((id, index) => (id, index))) ThreadRecordingVocab.Create(taggregates, id, $"question {index}", $"meaning {index}");
      });
   }

   static RecordedThreads RestoringThreadsOf(IDependencyInjectionContainer memoryImage) => memoryImage.RootResolver.Resolve<RecordedThreads>();

   ///<summary>Each vocab's id with its meaning, as the memory image started last holds them, in the order of the ids.</summary>
   IReadOnlyList<string> MeaningsOfTheVocabs =>
      [.._theMemoryImage.RootResolver.Resolve<ITaggregateStoreBulkReader>().ReferencesToAll<ThreadRecordingVocab>().Select(it => $"{it.Id.Value}: {it.Current.Meaning}").Order(StringComparer.Ordinal)];

   ///<summary>Each vocab's id with the meaning the unit of work gave it, in the order of the ids.</summary>
   IReadOnlyList<string> MeaningsGiven => [.._vocabIds.Select((id, index) => $"{id.Value}: meaning {index}").Order(StringComparer.Ordinal)];

   protected override async Task DisposeAsyncInternal()
   {
      await _theMemoryImage.StopTheEngineAndDisposeAsync();
      await _composition.DisposeAsync();
   }

   public class when_the_next_memory_image_starts_with_each_restore_waiting_for_one_on_another_thread_and_loads : Given_a_memory_image_state_store_kept_in_the_domain_database_holding_100_vocabs
   {
      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         await _theMemoryImage.StopTheEngineAndDisposeAsync();
         _theMemoryImage = _composition.CloneAndBuild();
         RestoringThreadsOf(_theMemoryImage).BeginRecording(eachWaitsForOneOnAnotherThread: true);
         _theMemoryImage.RootResolver.Resolve<IMemoryImageStateStore>().LoadFromStorage();
      }

      [PCT] public void it_has_every_vocab_with_its_meaning() => MeaningsOfTheVocabs.Must().SequenceEqual(MeaningsGiven);

      [PCT] public void the_restores_ran_on_more_than_one_thread() => RestoringThreadsOf(_theMemoryImage).Threads.Must().Satisfy(it => it.Count > 1);
   }
}
