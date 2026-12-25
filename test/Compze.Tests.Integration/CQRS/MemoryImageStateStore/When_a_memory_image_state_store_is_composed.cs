using Compze.Internals.Testing;
using Compze.Must;
using Compze.Teventive.MemoryImageStateStore;
using Compze.Tests.Infrastructure.FileSystem;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using static Compze.Must.MustActions;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.CQRS.MemoryImageStateStore;

///<summary>What declarations of where a memory image state store persists which classes are rejected, where the store is composed.</summary>
public class When_a_memory_image_state_store_is_composed
{
   static readonly DirectoryInfo Folder = TestProcessDirectory.GetUnusedSubdirectoryPath("compze-state-store-composition");

   static string GetRejection(Action<MemoryImageStateStoreBuilder> declare) =>
      Invoking(() => TestEnv.DIContainer.CreateTestingContainerBuilder().Registrar.MemoryImageStateStore(declare)).Must().Throw<InvalidOperationException>().Which.Message;

   [PCT] public void not_declaring_where_it_persists_its_taggregates_is_rejected_naming_the_three_choices() =>
      GetRejection(_ => {}).Must().Satisfy(it => it.Contains(nameof(MemoryImageStateStoreBuilder.StoreInDomainDatabase), StringComparison.Ordinal)
                                             && it.Contains(nameof(MemoryImageStateStoreBuilder.StoreInJsonFiles), StringComparison.Ordinal)
                                             && it.Contains(nameof(MemoryImageStateStoreBuilder.HoldInMemoryOnly), StringComparison.Ordinal));

   [PCT] public void holding_some_classes_in_memory_only_and_persisting_others_is_rejected() =>
      GetRejection(store => store.HoldInMemoryOnly(memory => memory.Taggregate(dependencies => new StoredVocab(dependencies)))
                                 .StoreInDomainDatabase(database => database.Taggregate(StoredDeck.Empty)))
        .Must().Contain(nameof(MemoryImageStateStoreBuilder.HoldInMemoryOnly));

   [PCT] public void a_class_declared_both_in_the_domain_database_and_in_files_is_rejected_naming_the_class() =>
      GetRejection(store => store.StoreInDomainDatabase(database => database.Taggregate(dependencies => new StoredVocab(dependencies)))
                                 .StoreInJsonFiles(Folder, files => files.Taggregate(dependencies => new StoredVocab(dependencies), folder: "vocab")))
        .Must().Contain($"{typeof(StoredVocab).FullName} is declared twice");

   [PCT] public void a_storage_for_which_no_class_is_declared_is_rejected_naming_the_storage() =>
      GetRejection(store => store.StoreInDomainDatabase(_ => {})).Must().Contain("the domain database");

   [PCT] public void the_same_storage_declared_twice_is_rejected() =>
      GetRejection(store => store.StoreInDomainDatabase(database => database.Taggregate(dependencies => new StoredVocab(dependencies)))
                                 .StoreInDomainDatabase(database => database.Taggregate(StoredDeck.Empty)))
        .Must().Contain("declared twice");

   [PCT] public void an_index_declared_apart_from_its_class_is_rejected_naming_the_class() =>
      GetRejection(store => store.StoreInJsonFiles(Folder, files => files.Taggregate(dependencies => new StoredVocab(dependencies), folder: "vocab"))
                                 .StoreInDomainDatabase(database => database.Taggregate(StoredDeck.Empty)
                                                                            .Index<StoredVocab, string>(it => [it.Question])))
        .Must().Contain(typeof(StoredVocab).FullName!);
}
