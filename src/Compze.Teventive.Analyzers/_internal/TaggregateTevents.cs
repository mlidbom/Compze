using Microsoft.CodeAnalysis;

namespace Compze.Teventive.Analyzers._internal;

/// <summary>
/// The tevents of taggregates as one compilation sees them: Compze's types that every taggregate's tevents build on, and what<br/>
/// each interface or class of a consumer's is in the tevents of a taggregate.
/// </summary>
/// <remarks>
/// A taggregate's tevents have one <b>root</b> interface, nested in no other tevent interface of a taggregate, which directly<br/>
/// extends Compze's <c>ITaggregateTevent</c> or <c>ITaggregateTeventWithIdentity</c>; or, for a taggregate that inherits another,<br/>
/// the other's root, such as <c>ICatTevent : IAnimalTevent</c>. Every other tevent interface of the taggregate is a <b>level</b>,<br/>
/// nested in the root, and implementing the tevent interface it is nested in. So a tevent class can implement several roots,<br/>
/// each extending the next.<br/>
/// <br/>
/// Compze's own tevent interfaces, such as <c>ITaggregateTevent</c> and <c>ITaggregateCreatedTevent</c>, are declared in the<br/>
/// assembly that declares <c>ITaggregateTevent</c>, and belong to no taggregate's tevents. A wrapper tevent interface, such as<br/>
/// <c>IUserTevent&lt;out T&gt; : ITaggregateTevent&lt;T&gt;</c>, is no <c>ITaggregateTevent</c>, so none of a taggregate's either.
/// </remarks>
sealed class TaggregateTevents
{
   readonly INamedTypeSymbol _teventInterface;
   readonly INamedTypeSymbol _taggregateTeventInterface;
   readonly INamedTypeSymbol? _taggregateTeventWithIdentityInterface;
   readonly INamedTypeSymbol _taggregateTeventClass;
   readonly INamedTypeSymbol _publisherTeventInterface;
   readonly INamedTypeSymbol? _entityIdGetterSetterInterface;

   TaggregateTevents(INamedTypeSymbol teventInterface,
                     INamedTypeSymbol taggregateTeventInterface,
                     INamedTypeSymbol? taggregateTeventWithIdentityInterface,
                     INamedTypeSymbol taggregateTeventClass,
                     INamedTypeSymbol publisherTeventInterface,
                     INamedTypeSymbol? entityIdGetterSetterInterface)
   {
      _teventInterface = teventInterface;
      _taggregateTeventInterface = taggregateTeventInterface;
      _taggregateTeventWithIdentityInterface = taggregateTeventWithIdentityInterface;
      _taggregateTeventClass = taggregateTeventClass;
      _publisherTeventInterface = publisherTeventInterface;
      _entityIdGetterSetterInterface = entityIdGetterSetterInterface;
   }

   /// <summary>The taggregate tevents as <paramref name="compilation"/> sees them, or null when it references no Compze.Teventive.</summary>
   internal static TaggregateTevents? FromCompilation(Compilation compilation) =>
      compilation.GetTypeByMetadataName("Compze.Tessaging.TessageTypes.ITevent") is {} teventInterface
      && compilation.GetTypeByMetadataName("Compze.Teventive.Taggregates.Tevents.ITaggregateTevent") is {} taggregateTeventInterface
      && compilation.GetTypeByMetadataName("Compze.Teventive.Taggregates.Tevents.TaggregateTevent") is {} taggregateTeventClass
      && compilation.GetTypeByMetadataName("Compze.Tessaging.TessageTypes.IPublisherTevent`1") is {} publisherTeventInterface
         ? new TaggregateTevents(teventInterface,
                                 taggregateTeventInterface,
                                 compilation.GetTypeByMetadataName("Compze.Teventive.Taggregates.Tevents.ITaggregateTeventWithIdentity"),
                                 taggregateTeventClass,
                                 publisherTeventInterface,
                                 compilation.GetTypeByMetadataName("Compze.Teventive.Taggregates.Tevents.IGetSetTaggregateEntityTeventEntityId`2"))
         : null;

   /// <summary>
   /// Whether <paramref name="type"/> is a tevent interface of a taggregate's: an interface that extends <c>ITaggregateTevent</c>,<br/>
   /// declared outside Compze.
   /// </summary>
   internal bool IsTaggregateTeventInterface(ITypeSymbol? type) =>
      type is INamedTypeSymbol { TypeKind: TypeKind.Interface } namedType
      && !IsCompzeSymbol(namedType)
      && namedType.AllInterfaces.Any(IsITaggregateTevent);

   /// <summary>
   /// Whether <paramref name="type"/> is a tevent interface of any kind: <c>ITevent</c>, or an interface that extends it, a<br/>
   /// taggregate's, a plain one, or one of Compze's, such as <c>ITaggregateCreatedTevent</c> or <c>IExactlyOnceTevent</c>.
   /// </summary>
   internal bool IsAnyTeventInterface(ITypeSymbol? type) =>
      type is INamedTypeSymbol { TypeKind: TypeKind.Interface } namedType
      && (IsITevent(namedType) || namedType.AllInterfaces.Any(IsITevent));

   /// <summary>
   /// Whether <paramref name="type"/> is what only the root of a taggregate's tevents directly extends of Compze's interfaces:<br/>
   /// <c>ITaggregateTevent</c> or <c>ITaggregateTeventWithIdentity</c>.
   /// </summary>
   internal bool IsRootOnlyBaseInterface(ITypeSymbol type) =>
      IsITaggregateTevent(type) || SymbolEqualityComparer.Default.Equals(type.OriginalDefinition, _taggregateTeventWithIdentityInterface);

   /// <summary>
   /// The tevent interface of a taggregate's that <paramref name="type"/> is nested in, directly or in a type nested in it, the<br/>
   /// innermost: null when it is nested in none, so that a tevent interface of a taggregate's is its root.
   /// </summary>
   internal INamedTypeSymbol? FindContainingTeventInterface(INamedTypeSymbol type)
   {
      for(var container = type.ContainingType; container is not null; container = container.ContainingType)
      {
         if(IsTaggregateTeventInterface(container)) return container;
      }
      return null;
   }

   /// <summary>Whether <paramref name="type"/> is nested, however deep, in a tevent interface of a taggregate's.</summary>
   internal bool IsNestedInTaggregateTeventInterface(INamedTypeSymbol type) => FindContainingTeventInterface(type) is not null;

   /// <summary>
   /// Whether <paramref name="teventInterface"/> is a root: a tevent interface of a taggregate's, nested in no other, however<br/>
   /// deep. One nested in a class nested in a taggregate's tevent interface is no root.
   /// </summary>
   internal bool IsRoot(INamedTypeSymbol teventInterface) => IsTaggregateTeventInterface(teventInterface) && !IsNestedInTaggregateTeventInterface(teventInterface);

   /// <summary>
   /// Whether <paramref name="type"/> is an innermost level: a level of a taggregate's tevents, not generic, with no tevent interface of a<br/>
   /// taggregate's nested in it, so that only a tevent class of its own implements it, not the classes of levels nested in it.
   /// </summary>
   internal bool IsInnermostLevel(INamedTypeSymbol type) =>
      IsTaggregateTeventInterface(type) && !type.IsGenericType && IsNestedInTaggregateTeventInterface(type) && !type.GetTypeMembers().Any(IsTaggregateTeventInterface);

   /// <summary>
   /// The root <paramref name="teventInterface"/> is nested in, however deep: the outermost tevent interface of a taggregate's that holds it;<br/>
   /// <paramref name="teventInterface"/> itself where it is a root.
   /// </summary>
   internal INamedTypeSymbol GetContainingRoot(INamedTypeSymbol teventInterface)
   {
      var root = teventInterface;
      while(root.ContainingType is {} container && IsTaggregateTeventInterface(container)) root = container;
      return root;
   }

   /// <summary>
   /// The roots <paramref name="type"/> is, or implements: those of the taggregate whose tevent it is, and of each taggregate that<br/>
   /// one inherits, unless the code mixes the tevents of taggregates.
   /// </summary>
   internal IReadOnlyList<INamedTypeSymbol> GetRoots(ITypeSymbol type) =>
      GetTypeAndInterfaces(type)
          .Select(it => it.OriginalDefinition)
          .Where(IsRoot)
          .Distinct<INamedTypeSymbol>(SymbolEqualityComparer.Default)
          .ToList();

   /// <summary>
   /// The roots of the whole hierarchies <paramref name="type"/> belongs to: the roots it is, or implements, that extend no other root.<br/>
   /// A tevent of a taggregate's belongs to one: that of the taggregate, or of the taggregate it inherits, however deep.
   /// </summary>
   internal IReadOnlyList<INamedTypeSymbol> GetHierarchyRoots(ITypeSymbol type) =>
      GetRoots(type).Where(root => !root.AllInterfaces.Any(IsTaggregateTeventInterface)).ToList();

   /// <summary>
   /// The root among <paramref name="roots"/> that extends all the others: the root of the own tevents of the most derived<br/>
   /// taggregate. Null when two of them belong to unrelated hierarchies, which no taggregate's tevent does.
   /// </summary>
   internal static INamedTypeSymbol? FindMostDerivedRoot(IReadOnlyList<INamedTypeSymbol> roots) =>
      roots.FirstOrDefault(candidate => roots.All(other => IsOrExtends(candidate, other)));

   /// <summary>Whether <paramref name="teventInterface"/> is <paramref name="other"/>, or extends it.</summary>
   internal static bool IsOrExtends(INamedTypeSymbol teventInterface, INamedTypeSymbol other) =>
      SymbolEqualityComparer.Default.Equals(teventInterface.OriginalDefinition, other.OriginalDefinition)
      || Extends(teventInterface, other);

   /// <summary>Whether <paramref name="teventInterface"/> extends <paramref name="other"/>, directly or through other interfaces.</summary>
   internal static bool Extends(INamedTypeSymbol teventInterface, INamedTypeSymbol other) =>
      teventInterface.AllInterfaces.Any(it => SymbolEqualityComparer.Default.Equals(it.OriginalDefinition, other.OriginalDefinition));

   /// <summary>Whether <paramref name="type"/> derives from Compze's <c>TaggregateTevent</c>, the class every taggregate's tevent classes derive from.</summary>
   internal bool DerivesFromTaggregateTevent(INamedTypeSymbol type)
   {
      for(var baseType = type.BaseType; baseType is not null; baseType = baseType.BaseType)
      {
         if(SymbolEqualityComparer.Default.Equals(baseType.OriginalDefinition, _taggregateTeventClass)) return true;
      }
      return false;
   }

   /// <summary>
   /// Whether <paramref name="type"/> is one of the tevent classes of the taggregate whose whole hierarchy of tevents<br/>
   /// <paramref name="hierarchyRoot"/> roots: it derives from <c>TaggregateTevent</c>, and it, or a class it derives from, lists<br/>
   /// <paramref name="hierarchyRoot"/> among the interfaces it implements. That class, which implements the root, each of the<br/>
   /// taggregate's tevent classes derives from, or is, as the taggregate publishes only their instances.
   /// </summary>
   internal bool IsTeventClassInHierarchy(INamedTypeSymbol type, INamedTypeSymbol hierarchyRoot)
   {
      if(!DerivesFromTaggregateTevent(type)) return false;
      for(var currentClass = type; currentClass is not null; currentClass = currentClass.BaseType)
      {
         if(currentClass.Interfaces.Any(it => SymbolEqualityComparer.Default.Equals(it.OriginalDefinition, hierarchyRoot))) return true;
      }
      return false;
   }

   /// <summary>
   /// Whether <paramref name="type"/> is a tevent class: a class that derives from <c>TaggregateTevent</c> and implements a tevent<br/>
   /// interface of a taggregate's.
   /// </summary>
   internal bool IsTeventClass(INamedTypeSymbol type) =>
      type.TypeKind == TypeKind.Class && DerivesFromTaggregateTevent(type) && type.AllInterfaces.Any(IsTaggregateTeventInterface);

   /// <summary>
   /// The tevent interfaces of any kind that <paramref name="type"/> declares: those it lists among what it implements, not those<br/>
   /// it implements through them or through its base class.
   /// </summary>
   internal IReadOnlyList<INamedTypeSymbol> GetDeclaredTeventInterfaces(INamedTypeSymbol type) =>
      type.Interfaces.Where(IsAnyTeventInterface).ToList();

   /// <summary>Whether <paramref name="symbol"/> is Compze's own: declared in Compze.Teventive or in Tessaging's tessage types' assembly.</summary>
   internal bool IsCompzeSymbol(ISymbol symbol) =>
      SymbolEqualityComparer.Default.Equals(symbol.ContainingAssembly, _taggregateTeventInterface.ContainingAssembly)
      || SymbolEqualityComparer.Default.Equals(symbol.ContainingAssembly, _teventInterface.ContainingAssembly);

   /// <summary>
   /// Whether <paramref name="type"/> is a wrapper tevent class, of which Compze makes the instances, by reflection: a class<br/>
   /// that wraps a tevent, deriving from Compze's <c>TaggregateTevent&lt;T&gt;</c>, or a tevent class that adopts a shared<br/>
   /// tomponent's tevent, implementing <c>IPublisherTevent&lt;T&gt;</c>.
   /// </summary>
   internal bool IsWrapperTeventClass(INamedTypeSymbol type) =>
      type.TypeKind == TypeKind.Class
      && (IsDerivedFromCompzeWrapperTevent(type) || IsTeventClass(type) && type.AllInterfaces.Any(IsIPublisherTevent));

   /// <summary>Whether <paramref name="type"/> gets and sets the id of a tentity's tevents: it implements Compze's <c>IGetSetTaggregateEntityTeventEntityId</c>.</summary>
   internal bool IsTentityTeventIdAccessor(INamedTypeSymbol type) =>
      _entityIdGetterSetterInterface is not null
      && type.AllInterfaces.Any(it => SymbolEqualityComparer.Default.Equals(it.OriginalDefinition, _entityIdGetterSetterInterface));

   /// <summary>
   /// Whether a value of <paramref name="type"/> is a taggregate's tevent: it is, or implements, <c>ITaggregateTevent</c>, or it is<br/>
   /// a publisher tevent, <c>IPublisherTevent&lt;T&gt;</c>, that wraps one.
   /// </summary>
   internal bool IsTaggregateTevent(ITypeSymbol? type) =>
      type is not null
      && GetTypesAndConstraints(type).Any(it => IsITaggregateTevent(it) || IsWrappedTaggregateTevent(it));

   bool IsWrappedTaggregateTevent(INamedTypeSymbol type) =>
      IsIPublisherTevent(type) && IsTaggregateTevent(type.TypeArguments[0]);

   /// <summary>The types a value of <paramref name="type"/> is an instance of, the interfaces among them: <paramref name="type"/> itself, the<br/>
   /// interfaces it implements, and, for a type parameter, its constraints and theirs.</summary>
   static IEnumerable<INamedTypeSymbol> GetTypesAndConstraints(ITypeSymbol type) =>
      type is ITypeParameterSymbol typeParameter
         ? typeParameter.ConstraintTypes.SelectMany(GetTypesAndConstraints)
         : GetTypeAndInterfaces(type);

   static IEnumerable<INamedTypeSymbol> GetTypeAndInterfaces(ITypeSymbol type) =>
      type is INamedTypeSymbol namedType ? new[] { namedType }.Concat(namedType.AllInterfaces) : type.AllInterfaces;

   bool IsDerivedFromCompzeWrapperTevent(INamedTypeSymbol type)
   {
      for(var baseType = type.BaseType; baseType is not null; baseType = baseType.BaseType)
      {
         if(IsCompzeWrapperTeventClass(baseType)) return true;
      }
      return false;
   }

   bool IsCompzeWrapperTeventClass(INamedTypeSymbol type) =>
      type.OriginalDefinition is { Name: "TaggregateTevent", Arity: 1 } wrapper
      && SymbolEqualityComparer.Default.Equals(wrapper.ContainingAssembly, _taggregateTeventInterface.ContainingAssembly);

   bool IsITaggregateTevent(ITypeSymbol type) => SymbolEqualityComparer.Default.Equals(type.OriginalDefinition, _taggregateTeventInterface);

   bool IsITevent(ITypeSymbol type) => SymbolEqualityComparer.Default.Equals(type.OriginalDefinition, _teventInterface);

   bool IsIPublisherTevent(INamedTypeSymbol type) => SymbolEqualityComparer.Default.Equals(type.OriginalDefinition, _publisherTeventInterface);
}
