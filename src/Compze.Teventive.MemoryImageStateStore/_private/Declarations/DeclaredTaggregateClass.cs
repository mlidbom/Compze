using Compze.DependencyInjection.Abstractions;
using Compze.Teventive.Taggregates;
using Compze.Teventive.Taggregates._internal;
using Compze.Teventive.TaggregateStores._internal;
using Compze.TypeIdentifiers.DependencyInjection;

namespace Compze.Teventive.MemoryImageStateStore._private.Declarations;

///<summary>A taggregate class as it is declared where a memory image state store is composed: how its instances are built, and the type of its<br/>
/// snapshots.</summary>
sealed class DeclaredTaggregateClass
{
   readonly Func<TaggregateInstantiator, SnapshotableTaggregateClass> _createSnapshotableClass;
   readonly Action<IComponentRegistrar> _requireTypeMapping;

   DeclaredTaggregateClass(TaggregateClassDeclaration declaration, Type snapshotType, Func<TaggregateInstantiator, SnapshotableTaggregateClass> createSnapshotableClass, Action<IComponentRegistrar> requireTypeMapping)
   {
      Declaration = declaration;
      SnapshotType = snapshotType;
      _createSnapshotableClass = createSnapshotableClass;
      _requireTypeMapping = requireTypeMapping;
   }

   ///<summary>The class <typeparamref name="TTaggregate"/>, whose new, empty instances are built as <paramref name="declaration"/> declares.</summary>
   internal static DeclaredTaggregateClass FromDeclaration<TTaggregate, TSnapshot>(TaggregateClassDeclaration declaration)
      where TTaggregate : class, ITaggregate, ISnapshotable<TTaggregate, TSnapshot> =>
      new(declaration,
          typeof(TSnapshot),
          instantiator => SnapshotableTaggregateClass.FromFactory(() => instantiator.Create<TTaggregate>()),
          registrar => registrar.RequireMappedTypesFromAssemblyContaining<TTaggregate>());

   internal Type Class => Declaration.Class;

   internal Type SnapshotType { get; }

   internal TaggregateClassDeclaration Declaration { get; }

   ///<summary>The class as the store takes and restores its snapshots, its instances built by <paramref name="instantiator"/>.</summary>
   internal SnapshotableTaggregateClass CreateSnapshotableClass(TaggregateInstantiator instantiator) => _createSnapshotableClass(instantiator);

   ///<summary>Declares to <paramref name="registrar"/> that the container's type map covers the class's assembly, as that assembly maps its types.</summary>
   internal void RequireTypeMapping(IComponentRegistrar registrar) => _requireTypeMapping(registrar);
}
