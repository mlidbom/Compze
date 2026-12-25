using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Contracts;
using Compze.Teventive.MemoryImageStateStore._private.Indexes;
using Compze.Teventive.Taggregates._internal;
using Compze.Teventive.TaggregateStores._internal;
using static Compze.Internals.Contracts.Contract;

namespace Compze.Teventive.MemoryImageStateStore._private.Declarations;

///<summary>Every taggregate class and index declared for one memory image state store, wherever it persists the classes: each class is declared<br/>
/// once, as is each index.</summary>
sealed class StoreDeclarations
{
   readonly List<DeclaredTaggregateClass> _classes = [];
   readonly List<Func<TaggregateMemoryImageStateStore, ITaggregateIndexMaintenance>> _indexes = [];
   readonly HashSet<(Type TaggregateClass, Type KeyType)> _indexTypes = [];

   internal StoreDeclarations(IComponentRegistrar registrar) => Registrar = registrar;

   ///<summary>The registrar of the container that composes the store.</summary>
   internal IComponentRegistrar Registrar { get; }

   internal IReadOnlyList<DeclaredTaggregateClass> Classes => _classes;

   internal IReadOnlyList<Func<TaggregateMemoryImageStateStore, ITaggregateIndexMaintenance>> Indexes => _indexes;

   internal void AddClass(DeclaredTaggregateClass declared)
   {
      State.Assert(_classes.All(it => it.Class != declared.Class), $"{declared.Class.FullName} is declared twice for the memory image state store.");
      _classes.Add(declared);
   }

   ///<summary>Adds the index of <typeparamref name="TTaggregate"/> by <typeparamref name="TKey"/>, and registers it for the container to resolve.</summary>
   internal void AddIndex<TTaggregate, TKey>(Func<TTaggregate, IEnumerable<TKey>> getKeys) where TTaggregate : class, ITaggregate where TKey : notnull
   {
      State.Assert(_indexTypes.Add((typeof(TTaggregate), typeof(TKey))),
                   $"The memory image state store already has an index of {typeof(TTaggregate).FullName} by {typeof(TKey).FullName}, and an index is known by its taggregate class and key type alone. Give each index a key type of its own.");
      _indexes.Add(store => new TaggregateIndex<TTaggregate, TKey>(store, getKeys));
      Registrar.Register(Singleton.For<ITaggregateIndex<TTaggregate, TKey>>().CreatedBy((TaggregateMemoryImageStateStore store) => store.GetIndex<TTaggregate, TKey>()));
   }

   ///<summary>Every class as the store takes and restores its snapshots, their instances built by <paramref name="instantiator"/>.</summary>
   internal IReadOnlyList<SnapshotableTaggregateClass> CreateSnapshotableClasses(TaggregateInstantiator instantiator) => [.._classes.Select(it => it.CreateSnapshotableClass(instantiator))];
}
