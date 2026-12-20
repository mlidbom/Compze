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

///<summary>A memory image state store persisting 100 vocabs in the tables of a domain database of the current test's persistence layer, loading on at<br/>
/// most four threads: more vocabs than a loading thread takes at a time. A unit of work of the first memory image added them, each with a meaning<br/>
/// of its own. Each vocab's restore reports to the container's <see cref="RecordedThreads"/> the thread it runs on.</summary>
public class Given_a_memory_image_state_store_stored_in_the_domain_database_holding_100_vocabs : UniversalTestBase
{
   const string DomainDatabase = "memory-image-state-store-loading-threads";
   const int Vocabs = 100;

   ///<summary>The container each memory image is a clone of: clones share its database of the test database pool. It never uses the store itself.</summary>
   readonly IDependencyInjectionContainer _composition;

   readonly IReadOnlyList<EntityId> _vocabIds = [..Enumerable.Range(0, Vocabs).Select(_ => new EntityId(Guid.NewGuid()))];
   IDependencyInjectionContainer _memoryImage;

   public Given_a_memory_image_state_store_stored_in_the_domain_database_holding_100_vocabs()
   {
      var builder = TestEnv.DIContainer.CreateTestingContainerBuilder();
      builder.Registrar.CurrentTestsDbPoolIfNotCloneContainer();
      builder.Registrar.RequireIntegrationTestTypeMappings();
      builder.Registrar.RegisterTestDomainDatabaseWithMemoryImageSqlLayer(DomainDatabase);
      builder.Registrar.Register(Singleton.For<RecordedThreads>().CreatedBy(() => new RecordedThreads()));
      builder.Registrar.MemoryImageStateStore(store => store.Taggregate(TrackedTransient.For<ThreadRecordingVocab>().CreatedBy((TaggregateDependencies dependencies, RecordedThreads threads) => new ThreadRecordingVocab(dependencies, threads)))
                                                                                                   .LoadOnThreads(4)
                                                                                                   .StoreInDomainDatabase());
      builder.Registrar.LocalTessagingEngine(_ => {});
      _composition = builder.Build();
      _memoryImage = _composition.CloneAndBuild();
      _memoryImage.ScopeFactory.ExecuteUnitOfWork(unitOfWork =>
      {
         var taggregates = unitOfWork.Resolve<ITaggregateStoreUpdater>();
         foreach(var (id, index) in _vocabIds.Select((id, index) => (id, index))) ThreadRecordingVocab.Create(taggregates, id, $"question {index}", $"meaning {index}");
      });
   }

   static RecordedThreads GetRestoringThreads(IDependencyInjectionContainer memoryImage) => memoryImage.RootResolver.Resolve<RecordedThreads>();

   ///<summary>Each vocab's id with its meaning, as the memory image started last holds them, in the order of the ids.</summary>
   IReadOnlyList<string> VocabMeaningsById =>
      [.._memoryImage.RootResolver.Resolve<ITaggregateStoreBulkReader>().GetAllReferences<ThreadRecordingVocab>().Select(it => $"{it.Id.Value}: {it.Current.Meaning}").Order(StringComparer.Ordinal)];

   ///<summary>Each vocab's id with the meaning the unit of work gave it, in the order of the ids.</summary>
   IReadOnlyList<string> ExpectedMeaningsById => [.._vocabIds.Select((id, index) => $"{id.Value}: meaning {index}").Order(StringComparer.Ordinal)];

   protected override async Task DisposeAsyncInternal()
   {
      await _memoryImage.StopTheEngineAndDisposeAsync();
      await _composition.DisposeAsync();
   }

   public class when_the_next_memory_image_starts_with_each_restore_waiting_for_one_on_another_thread_and_loads : Given_a_memory_image_state_store_stored_in_the_domain_database_holding_100_vocabs
   {
      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         await _memoryImage.StopTheEngineAndDisposeAsync();
         _memoryImage = _composition.CloneAndBuild();
         GetRestoringThreads(_memoryImage).BeginRecording(eachWaitsForOneOnAnotherThread: true);
         _memoryImage.RootResolver.Resolve<IMemoryImageStateStore>().LoadFromStorage();
      }

      [PCT] public void it_has_every_vocab_with_its_meaning() => VocabMeaningsById.Must().SequenceEqual(ExpectedMeaningsById);

      [PCT] public void the_restores_ran_on_more_than_one_thread() => GetRestoringThreads(_memoryImage).Threads.Must().Satisfy(it => it.Count > 1);
   }
}
