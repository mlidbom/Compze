using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging.Engine.Wiring;
using Compze.Teventive.MemoryImageStateStore;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.XUnit;
using static Compze.Must.MustActions;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.CQRS.MemoryImageStateStore;

///<summary>A memory image state store with its storage in the domain database's tables, persisting vocabs and tagged notes, whose rows hold each taggregate's<br/>
/// class by its TypeId: the type map has one for the vocabs, and none for the tagged notes.</summary>
public class When_a_memory_image_state_store_stored_in_the_domain_database_persists_a_class_the_type_map_has_no_TypeId_for : UniversalTestBase
{
   const string DomainDatabase = "memory-image-state-store-keeping-an-unmapped-class";

   readonly IDependencyInjectionContainer _container;
   readonly Exception _theFirstLoadsFailure;

   public When_a_memory_image_state_store_stored_in_the_domain_database_persists_a_class_the_type_map_has_no_TypeId_for()
   {
      var builder = TestEnv.DIContainer.CreateTestingContainerBuilder();
      builder.Registrar.CurrentTestsDomainDatabaseWithTheMemoryImageStateStoresSqlLayer(DomainDatabase);
      builder.Registrar.MemoryImageStateStore(store => store.Taggregate(dependencies => new StoredVocab(dependencies))
                                                           .Taggregate(dependencies => new StoredTaggedNote(dependencies))
                                                           .StoreInDomainDatabase());
      builder.Registrar.LocalTessagingEngine(_ => {});
      _container = builder.Build();
      _theFirstLoadsFailure = Invoking(() => _container.RootResolver.Resolve<IMemoryImageStateStore>().LoadFromStorage()).Must().Throw<Exception>().Which;
   }

   [PCT] public void the_first_load_fails_naming_the_tagged_note_class() => TheFailuresMessage.Must().Contain(typeof(StoredTaggedNote).FullName!);
   [PCT] public void the_failure_says_to_map_the_class() => TheFailuresMessage.Must().Contain($"map.Map<{nameof(StoredTaggedNote)}>");
   [PCT] public void the_failure_doesnt_name_the_vocab_class() => TheFailuresMessage.Must().NotContain(typeof(StoredVocab).FullName!);

   string TheFailuresMessage => _theFirstLoadsFailure.GetBaseException().Message;

   protected override async Task DisposeAsyncInternal() => await _container.DisposeAsync();
}
