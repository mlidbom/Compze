using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Contracts;
using Compze.Teventive.MemoryImageStateStore._internal;
using Compze.Teventive.MemoryImageStateStore._internal.SqlLayer;
using Compze.Teventive.MemoryImageStateStore._private;
using Compze.Teventive.MemoryImageStateStore._private.Declarations;
using Compze.Teventive.MemoryImageStateStore._private.Storage;
using Compze.Teventive.MemoryImageStateStore._private.Tables;
using Compze.Teventive.Taggregates;
using Compze.Teventive.Taggregates.BaseClasses;
using Compze.Teventive.TaggregateStores._internal;
using Compze.Threading;
using Compze.TypeIdentifiers;
using static Compze.Internals.Contracts.Contract;

namespace Compze.Teventive.MemoryImageStateStore;

///<summary>Declares the taggregate classes that a memory image state store persists in the domain database's tables<br/>
/// (<see cref="MemoryImageStateStoreBuilder.StoreInDomainDatabase"/>), their indexes, and the cache their rows are loaded from, if any.</summary>
///<remarks>A cache is plugged in by a package of its own, such as Compze.Teventive.MemoryImageStateStore.MemoryPack's<br/>
/// <c>UseMemoryPackCache(folder)</c>.</remarks>
public sealed class TaggregateRowsBuilder : ITaggregateClassesBuilder, IStorageDeclaration
{
   readonly TaggregateClassesBuilder _classes;

   internal TaggregateRowsBuilder(StoreDeclarations store) => _classes = new TaggregateClassesBuilder(store, "the domain database");

   ///<inheritdoc cref="ITaggregateClassesBuilder.Taggregate{TTaggregate,TSnapshot}(Func{TaggregateDependencies,ISnapshotable{TTaggregate,TSnapshot}})"/>
   public TaggregateRowsBuilder Taggregate<TTaggregate, TSnapshot>(Func<TaggregateDependencies, ISnapshotable<TTaggregate, TSnapshot>> createEmpty)
      where TTaggregate : class, ITaggregate, ISnapshotable<TTaggregate, TSnapshot>
   {
      _classes.Taggregate(createEmpty);
      return this;
   }

   ///<inheritdoc cref="ITaggregateClassesBuilder.Taggregate{TTaggregate}(ComponentRegistration{TTaggregate})"/>
   public TaggregateRowsBuilder Taggregate<TTaggregate>(ComponentRegistration<TTaggregate> registration) where TTaggregate : class, ITaggregate
   {
      _classes.Taggregate(registration);
      return this;
   }

   ///<inheritdoc cref="ITaggregateClassesBuilder.Index{TTaggregate,TKey}(Func{TTaggregate,IEnumerable{TKey}})"/>
   public TaggregateRowsBuilder Index<TTaggregate, TKey>(Func<TTaggregate, IEnumerable<TKey>> getKeys) where TTaggregate : class, ITaggregate where TKey : notnull
   {
      _classes.Index(getKeys);
      return this;
   }

   ITaggregateClassesBuilder ITaggregateClassesBuilder.Taggregate<TTaggregate, TSnapshot>(Func<TaggregateDependencies, ISnapshotable<TTaggregate, TSnapshot>> createEmpty) => Taggregate(createEmpty);
   ITaggregateClassesBuilder ITaggregateClassesBuilder.Taggregate<TTaggregate>(ComponentRegistration<TTaggregate> registration) => Taggregate(registration);
   ITaggregateClassesBuilder ITaggregateClassesBuilder.Index<TTaggregate, TKey>(Func<TTaggregate, IEnumerable<TKey>> getKeys) => Index(getKeys);

   RowLoadCache? _loadCache;

   ///<summary>Has the store load the rows from a cache in <paramref name="format"/>, stored in <paramref name="folder"/>, reading the snapshots of only<br/>
   /// the rows that changed since it was written.</summary>
   internal TaggregateRowsBuilder UseLoadCache(ILoadCacheFormat format, DirectoryInfo folder)
   {
      State.Assert(_loadCache == null, () => "A cache for loading the memory image state store's rows is declared twice.");
      _loadCache = new RowLoadCache(format, folder);
      return this;
   }

   void IStorageDeclaration.AssertValid() => _classes.AssertValid(_loadCache?.Format);

   ///<summary>Every class declared here: each row holds its class's <see cref="TypeId"/>.</summary>
   void IStorageDeclaration.RequireTypeMappings(IComponentRegistrar registrar)
   {
      foreach(var declared in _classes.Classes) declared.RequireTypeMapping(registrar);
   }

   ITaggregateStorage IStorageDeclaration.CreateStorage(IRootResolver resolver, TaggregateInstantiator instantiator, WaitTimeout lockTimeout, LoadingThreads loadingThreads)
   {
      var classes = _classes.CreateSnapshotableClasses(instantiator);
      return new TaggregateTableStorage(resolver.Resolve<IMemoryImageStateStoreSqlLayer>(),
                                        new SnapshotJson(resolver.Resolve<TaggregateSnapshotSerializer>(), classes),
                                        new TaggregateClassTypeIds(resolver.Resolve<ITypeMap>(), classes),
                                        lockTimeout,
                                        loadingThreads,
                                        _loadCache);
   }
}
