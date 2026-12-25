using System.Reflection;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Contracts;
using Compze.Internals.SystemBX.LinqBX;
using Compze.Teventive.MemoryImageStateStore._internal;
using Compze.Teventive.Taggregates;
using Compze.Teventive.Taggregates._internal;
using Compze.Teventive.Taggregates.BaseClasses;
using Compze.Teventive.TaggregateStores._internal;
using static Compze.Internals.Contracts.Contract;

namespace Compze.Teventive.MemoryImageStateStore._private.Declarations;

///<summary>The taggregate classes that a memory image state store persists in one place, or holds in memory only, and the indexes declared beside<br/>
/// them. Each is one of the store's <see cref="StoreDeclarations"/> too.</summary>
sealed class TaggregateClassesBuilder : ITaggregateClassesBuilder
{
   readonly StoreDeclarations _store;
   readonly string _location;
   readonly List<DeclaredTaggregateClass> _classes = [];
   readonly HashSet<Type> _indexedClasses = [];

   ///<summary>The classes that <paramref name="store"/> holds in <paramref name="location"/>, which reads after "in" in a message, such as<br/>
   /// <c>the domain database</c>.</summary>
   internal TaggregateClassesBuilder(StoreDeclarations store, string location)
   {
      _store = store;
      _location = location;
   }

   internal IReadOnlyList<DeclaredTaggregateClass> Classes => _classes;

   public ITaggregateClassesBuilder Taggregate<TTaggregate, TSnapshot>(Func<TaggregateDependencies, ISnapshotable<TTaggregate, TSnapshot>> createEmpty)
      where TTaggregate : class, ITaggregate, ISnapshotable<TTaggregate, TSnapshot>
   {
      Add<TTaggregate, TSnapshot>(TaggregateClassDeclaration.FromFactory(dependencies => (TTaggregate)createEmpty(dependencies)));
      return this;
   }

   public ITaggregateClassesBuilder Taggregate<TTaggregate>(ComponentRegistration<TTaggregate> registration) where TTaggregate : class, ITaggregate
   {
      AssertValidTaggregateRegistration(registration);
      AddRegisteredMethod.MakeGenericMethod(typeof(TTaggregate), GetSnapshotType<TTaggregate>())
                         .Invoke(this, BindingFlags.DoNotWrapExceptions, binder: null, [registration], culture: null);
      return this;
   }

   static readonly MethodInfo AddRegisteredMethod = typeof(TaggregateClassesBuilder).GetMethod(nameof(AddRegistered), BindingFlags.NonPublic | BindingFlags.Instance)!;

   void AddRegistered<TTaggregate, TSnapshot>(ComponentRegistration<TTaggregate> registration)
      where TTaggregate : class, ITaggregate, ISnapshotable<TTaggregate, TSnapshot>
   {
      Add<TTaggregate, TSnapshot>(TaggregateClassDeclaration.FromRootRegistration<TTaggregate>());
      _store.Registrar.Register(registration);
   }

   void Add<TTaggregate, TSnapshot>(TaggregateClassDeclaration declaration) where TTaggregate : class, ITaggregate, ISnapshotable<TTaggregate, TSnapshot>
   {
      var declared = DeclaredTaggregateClass.FromDeclaration<TTaggregate, TSnapshot>(declaration);
      _store.AddClass(declared);
      _classes.Add(declared);
   }

   static void AssertValidTaggregateRegistration<TTaggregate>(ComponentRegistration<TTaggregate> registration) where TTaggregate : class
   {
      Argument.Assert(registration.Lifestyle == Lifestyle.TrackedTransient,
                      $"{typeof(TTaggregate).FullName} is declared to the memory image state store with a {registration.Lifestyle} registration. The store builds a new instance each time it restores one, so the registration must be a {nameof(Lifestyle.TrackedTransient)}: TrackedTransient.For<{typeof(TTaggregate).Name}>().CreatedBy(...).");
      Argument.Assert(!typeof(IDisposable).IsAssignableFrom(typeof(TTaggregate)),
                      $"{typeof(TTaggregate).FullName} is IDisposable. The memory image state store builds it through the container's root, which disposes a tracked transient only with the container, so the container would hold every instance the store built. A taggregate built through the container can't be IDisposable.");
   }

   static Type GetSnapshotType<TTaggregate>()
   {
      var snapshotables = typeof(TTaggregate).GetInterfaces()
                                             .Where(it => it.IsGenericType && it.GetGenericTypeDefinition() == typeof(ISnapshotable<,>) && it.GenericTypeArguments[0] == typeof(TTaggregate))
                                             .ToList();
      Argument.Assert(snapshotables.Count == 1,
                      $"{typeof(TTaggregate).FullName} implements ISnapshotable<{typeof(TTaggregate).Name}, TSnapshot> {snapshotables.Count} times. The memory image state store persists a class that implements it once, for a snapshot type of its own.");
      return snapshotables[0].GenericTypeArguments[1];
   }

   public ITaggregateClassesBuilder Index<TTaggregate, TKey>(Func<TTaggregate, IEnumerable<TKey>> getKeys) where TTaggregate : class, ITaggregate where TKey : notnull
   {
      _store.AddIndex(getKeys);
      _indexedClasses.Add(typeof(TTaggregate));
      return this;
   }

   ///<summary>Asserts, once everything is declared, that any class is declared here, that each index declared here files one of them, and that<br/>
   /// <paramref name="cache"/>, the cache the storage starts from, if any, can hold each one's snapshots.</summary>
   internal void AssertValid(ILoadCacheFormat? cache = null)
   {
      State.Assert(_classes.Count > 0, $"The memory image state store is declared to hold taggregates in {_location}, and no taggregate class is declared there. Declare the classes there: Taggregate(dependencies => new Vocab(dependencies)).");
      var misplacedIndexes = _indexedClasses.Where(indexed => _classes.None(it => it.Class.IsAssignableTo(indexed))).Select(it => it.FullName).ToList();
      State.Assert(misplacedIndexes.None(), $"An index of {string.Join(", ", misplacedIndexes)} is declared among the classes the memory image state store holds in {_location}, and none of them is one. Declare each index beside its class.");
      if(cache == null) return;
      foreach(var declared in _classes) cache.AssertSupportsSnapshotType(declared.SnapshotType);
   }

   ///<summary>The classes declared here, as the store takes and restores their snapshots, their instances built by <paramref name="instantiator"/>.</summary>
   internal IReadOnlyList<SnapshotableTaggregateClass> CreateSnapshotableClasses(TaggregateInstantiator instantiator) => [.._classes.Select(it => it.CreateSnapshotableClass(instantiator))];
}
