using System.Transactions;
using Compze.Abstractions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging.Engine.Wiring;
using Compze.Teventive.MemoryImageStateStore;
using Compze.Teventive.MemoryImageStateStore.Testing;
using Compze.Teventive.TaggregateStores;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Endpoints;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Compze.UnitOfWork;
using static Compze.Must.MustActions;

namespace Compze.Tests.Integration.CQRS.MemoryImageStateStore;

public class When_a_memory_image_state_store_stored_in_files_persists_a_class_whose_snapshot_is_no_json_object : UniversalTestBase
{
   readonly IDependencyInjectionContainer _container;

   public When_a_memory_image_state_store_stored_in_files_persists_a_class_whose_snapshot_is_no_json_object()
   {
      var builder = TestEnv.DIContainer.CreateTestingContainerBuilder();
      builder.Registrar.MemoryImageStateStore(store => store.StoreInJsonFiles(new DirectoryInfo(Path.Combine(Path.GetTempPath(), "compze-snapshot-no-json-object")),
                                                                              files => files.UseInMemoryFileSystem()
                                                                                            .Taggregate<VocabWithTextSnapshot, string>(dependencies => new VocabWithTextSnapshot(dependencies), folder: "vocab")));
      builder.Registrar.LocalTessagingEngine(_ => {});
      _container = builder.Build();
   }

   protected override async Task DisposeAsyncInternal() => await _container.StopEngineAndDisposeAsync();

   [PCT] public void a_unit_of_work_that_adds_one_fails_naming_the_class_since_its_file_has_no_place_for_the_version() =>
      Invoking(() => _container.ScopeFactory.ExecuteUnitOfWork(unitOfWork => unitOfWork.Resolve<ITaggregateStoreUpdater>()
                                                                                       .Create<VocabWithTextSnapshot>()
                                                                                       .PublishCreated(EntityId.New(), "taberu")))
        .Must().Throw<TransactionAbortedException>()
        .Which.ToString().Must().Contain(nameof(VocabWithTextSnapshot)).Contain("isn't serialized as a JSON object");
}
