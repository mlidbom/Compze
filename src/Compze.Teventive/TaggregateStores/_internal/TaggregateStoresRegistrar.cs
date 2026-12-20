using Compze.Teventive.Taggregates.BaseClasses;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Teventive.TaggregateStores._private;
using Compze.Teventive.Taggregates.Tevents;
using Compze.TypeIdentifiers.DependencyInjection;

namespace Compze.Teventive.TaggregateStores._internal;

///<summary>Registers a taggregate store with a container, and, with the first store, what every store shares: the<br/>
/// <see cref="ITaggregateStoreReader"/> and <see cref="ITaggregateStoreBulkReader"/>, the <see cref="ITaggregateStoreUpdater"/> of each<br/>
/// unit of work, and the <see cref="TaggregateUnitsOfWork"/>.</summary>
static class TaggregateStoresRegistrar
{
   ///<summary>Makes <typeparamref name="TStore"/>, registered as a singleton by the store's own registrar, one of the container's<br/>
   /// taggregate stores.</summary>
   ///<remarks><paramref name="classDeclarations"/> gives the declarations of the classes the store persists, which may be declared until<br/>
   /// the container is built: it is called when the container's <see cref="ITaggregateInstantiator"/> is.</remarks>
   internal static void RegisterTaggregateStore<TStore>(this IComponentRegistrar registrar, Func<IEnumerable<TaggregateClassDeclaration>> classDeclarations) where TStore : class, ITaggregateStore
   {
      if(!registrar.IsRegistered<TaggregateUnitsOfWork>()) RegisterSharedStoreComponents(registrar);
      registrar.Register(Singleton.ForSet<ITaggregateStore>().CreatedBy((TStore store) => store),
                         Singleton.ForSet<StoreTaggregateClassDeclarations>().CreatedBy(() => new StoreTaggregateClassDeclarations(classDeclarations())));
   }

   ///<remarks>The tevents of the stores' taggregates hold Teventive's types, which need their type ids wherever the tevents are stored or<br/>
   /// published to other endpoints.</remarks>
   static void RegisterSharedStoreComponents(IComponentRegistrar registrar) =>
      registrar.RequireMappedTypesFromAssemblyContaining<ITaggregateTevent>()
               .Register(
         Singleton.For<TaggregateUnitsOfWork>().CreatedBy(() => new TaggregateUnitsOfWork()),
         Singleton.For<TaggregateDependencies>().CreatedBy((TimeProvider clock) => new TaggregateDependencies(clock)),
         Singleton.For<ITaggregateInstantiator, TaggregateInstantiator>()
                  .CreatedBy((IRootResolver resolver, TaggregateDependencies dependencies, IComponentSet<StoreTaggregateClassDeclarations> stores) =>
                                new TaggregateInstantiator(resolver, dependencies, stores)),
         Singleton.For<TaggregateStoreRouting>().CreatedBy((IComponentSet<ITaggregateStore> stores) => new TaggregateStoreRouting(stores)),
         Singleton.For<ITaggregateStoreReader, ITaggregateStoreBulkReader, TaggregateStoreReader>().CreatedBy((TaggregateStoreRouting routing) => new TaggregateStoreReader(routing)),
         Scoped.For<ITaggregateStoreUpdater>().CreatedBy((TaggregateStoreRouting routing, TaggregateUnitsOfWork unitsOfWork, TaggregateStoreReader reader) => new TaggregateStoreUpdater(routing, unitsOfWork, reader)));
}
