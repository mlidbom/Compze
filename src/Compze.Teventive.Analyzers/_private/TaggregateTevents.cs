using Microsoft.CodeAnalysis;

namespace Compze.Teventive.Analyzers._private;

/// <summary>
/// The tevents of taggregates as one compilation sees them: Compze's types that every taggregate's tevents build on, and what<br/>
/// each interface or class of a consumer's is in the tevent hierarchy of a taggregate.
/// </summary>
/// <remarks>
/// A taggregate's <b>tevent hierarchy</b> is a <b>root</b> interface, which extends Compze's <c>ITaggregateTevent</c>, and the<br/>
/// <b>levels</b> nested in it, each extending the interface it is nested in. A taggregate that inherits another publishes the<br/>
/// other's tevents too, and roots its own tevents in an interface that extends the other's root, such as<br/>
/// <c>ICatTevent : IAnimalTevent</c>: so a tevent class can implement several roots, each extending the next.<br/>
/// <br/>
/// Compze's own tevent interfaces, such as <c>ITaggregateTevent</c> and <c>ITaggregateCreatedTevent</c>, are declared in the<br/>
/// assembly that declares <c>ITaggregateTevent</c>, and belong to no taggregate's hierarchy.
/// </remarks>
sealed class TaggregateTevents
{
   readonly INamedTypeSymbol _taggregateTeventInterface;
   readonly INamedTypeSymbol _taggregateTeventClass;
   readonly INamedTypeSymbol _publisherTeventInterface;
   readonly INamedTypeSymbol? _entityIdGetterSetterInterface;

   TaggregateTevents(INamedTypeSymbol taggregateTeventInterface,
                     INamedTypeSymbol taggregateTeventClass,
                     INamedTypeSymbol publisherTeventInterface,
                     INamedTypeSymbol? entityIdGetterSetterInterface)
   {
      _taggregateTeventInterface = taggregateTeventInterface;
      _taggregateTeventClass = taggregateTeventClass;
      _publisherTeventInterface = publisherTeventInterface;
      _entityIdGetterSetterInterface = entityIdGetterSetterInterface;
   }

   /// <summary>The taggregate tevents as <paramref name="compilation"/> sees them, or null when it references no Compze.Teventive.</summary>
   internal static TaggregateTevents? Of(Compilation compilation) =>
      compilation.GetTypeByMetadataName("Compze.Teventive.Taggregates.Tevents.ITaggregateTevent") is {} taggregateTeventInterface
      && compilation.GetTypeByMetadataName("Compze.Teventive.Taggregates.Tevents.TaggregateTevent") is {} taggregateTeventClass
      && compilation.GetTypeByMetadataName("Compze.Tessaging.TessageTypes.IPublisherTevent`1") is {} publisherTeventInterface
         ? new TaggregateTevents(taggregateTeventInterface,
                                 taggregateTeventClass,
                                 publisherTeventInterface,
                                 compilation.GetTypeByMetadataName("Compze.Teventive.Taggregates.Tevents.IGetSetTaggregateEntityTeventEntityId`2"))
         : null;

   /// <summary>
   /// Whether <paramref name="type"/> is a tevent interface of a taggregate's hierarchy: an interface that extends<br/>
   /// <c>ITaggregateTevent</c>, declared outside Compze.
   /// </summary>
   internal bool IsATeventInterface(ITypeSymbol? type) =>
      type is INamedTypeSymbol { TypeKind: TypeKind.Interface } namedType
      && !SymbolEqualityComparer.Default.Equals(namedType.ContainingAssembly, _taggregateTeventInterface.ContainingAssembly)
      && namedType.AllInterfaces.Any(IsITaggregateTevent);

   /// <summary>
   /// The interface <paramref name="type"/> is nested in, when that is a tevent interface of a taggregate's hierarchy: the level<br/>
   /// <paramref name="type"/> is a level within. Null when it is nested in none.
   /// </summary>
   internal INamedTypeSymbol? TheTeventInterfaceItIsNestedIn(INamedTypeSymbol type) =>
      IsATeventInterface(type.ContainingType) ? type.ContainingType : null;

   /// <summary>Whether <paramref name="teventInterface"/> is a level: a tevent interface nested in another.</summary>
   internal bool IsALevel(INamedTypeSymbol teventInterface) => TheTeventInterfaceItIsNestedIn(teventInterface) is not null;

   /// <summary>
   /// Whether <paramref name="teventInterface"/> is a root: a tevent interface nested in none, however deep. One nested in a class<br/>
   /// nested in a hierarchy is no root, but a level out of place, and that class is warned of.
   /// </summary>
   internal bool IsARoot(INamedTypeSymbol teventInterface) => IsATeventInterface(teventInterface) && !IsWithinAHierarchy(teventInterface);

   /// <summary>
   /// Whether <paramref name="type"/> is a level below <paramref name="level"/>: an interface that is a <paramref name="level"/>, as it extends<br/>
   /// it, or a level below it.
   /// </summary>
   internal static bool IsALevelBelow(INamedTypeSymbol type, INamedTypeSymbol level) =>
      type.TypeKind == TypeKind.Interface
      && type.AllInterfaces.Any(it => SymbolEqualityComparer.Default.Equals(it.OriginalDefinition, level.OriginalDefinition));

   /// <summary>
   /// Whether <paramref name="type"/> is nested, however deep, in a tevent interface of a taggregate's hierarchy: such as an interface in a<br/>
   /// class nested in a root.
   /// </summary>
   internal bool IsWithinAHierarchy(INamedTypeSymbol type)
   {
      for(var container = type.ContainingType; container is not null; container = container.ContainingType)
      {
         if(IsATeventInterface(container)) return true;
      }
      return false;
   }

   /// <summary>
   /// The roots <paramref name="type"/> is, or implements: the root of each hierarchy it belongs to. More than one only where the<br/>
   /// root of an inheriting taggregate's tevents extends the root of the taggregate it inherits, unless the code mixes hierarchies.
   /// </summary>
   internal IReadOnlyList<INamedTypeSymbol> RootsOf(ITypeSymbol type) =>
      ItAndItsInterfaces(type)
          .Select(it => it.OriginalDefinition)
          .Where(IsARoot)
          .Distinct<INamedTypeSymbol>(SymbolEqualityComparer.Default)
          .ToList();

   /// <summary>
   /// The roots of the whole hierarchies <paramref name="type"/> belongs to: the roots it is, or implements, that extend no other tevent<br/>
   /// interface. A tevent of a taggregate's belongs to one: that of the taggregate, or of the taggregate it inherits, however deep.
   /// </summary>
   internal IReadOnlyList<INamedTypeSymbol> TheRootsOfTheWholeHierarchiesOf(ITypeSymbol type) =>
      RootsOf(type).Where(root => !root.AllInterfaces.Any(IsATeventInterface)).ToList();

   /// <summary>
   /// The root among <paramref name="roots"/> that extends all the others: the root of the own tevents of the most derived<br/>
   /// taggregate. Null when two of them belong to unrelated hierarchies, which no taggregate's tevent does.
   /// </summary>
   internal INamedTypeSymbol? TheMostDerivedOf(IReadOnlyList<INamedTypeSymbol> roots) =>
      roots.FirstOrDefault(candidate => roots.All(other => IsOrExtends(candidate, other)));

   /// <summary>Whether <paramref name="teventInterface"/> is <paramref name="other"/>, or extends it.</summary>
   internal static bool IsOrExtends(INamedTypeSymbol teventInterface, INamedTypeSymbol other) =>
      SymbolEqualityComparer.Default.Equals(teventInterface.OriginalDefinition, other.OriginalDefinition)
      || teventInterface.AllInterfaces.Any(it => SymbolEqualityComparer.Default.Equals(it.OriginalDefinition, other.OriginalDefinition));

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
   /// Whether <paramref name="type"/> is a tevent class: a class that derives from <c>TaggregateTevent</c> and implements a tevent<br/>
   /// interface of a taggregate's hierarchy.
   /// </summary>
   internal bool IsATeventClass(INamedTypeSymbol type) =>
      type.TypeKind == TypeKind.Class && DerivesFromTaggregateTevent(type) && type.AllInterfaces.Any(IsATeventInterface);

   /// <summary>
   /// Whether <paramref name="type"/> is a wrapper tevent class, of which Compze makes the instances, by reflection: a class<br/>
   /// that wraps a tevent, deriving from Compze's <c>TaggregateTevent&lt;T&gt;</c>, or a tevent class that adopts a shared<br/>
   /// tomponent's tevent, implementing <c>IPublisherTevent&lt;T&gt;</c>.
   /// </summary>
   internal bool IsAWrapperTeventClass(INamedTypeSymbol type) =>
      type.TypeKind == TypeKind.Class
      && (DerivesFromCompzesWrapperTeventClass(type) || IsATeventClass(type) && type.AllInterfaces.Any(IsIPublisherTevent));

   /// <summary>Whether <paramref name="type"/> gets and sets the id of a tentity's tevents: it implements Compze's <c>IGetSetTaggregateEntityTeventEntityId</c>.</summary>
   internal bool IsATentityTeventIdGetterSetter(INamedTypeSymbol type) =>
      _entityIdGetterSetterInterface is not null
      && type.AllInterfaces.Any(it => SymbolEqualityComparer.Default.Equals(it.OriginalDefinition, _entityIdGetterSetterInterface));

   /// <summary>
   /// Whether a value of <paramref name="type"/> is a taggregate's tevent: it is, or implements, <c>ITaggregateTevent</c>, or it is<br/>
   /// a publisher tevent, <c>IPublisherTevent&lt;T&gt;</c>, that wraps one.
   /// </summary>
   internal bool IsATaggregatesTevent(ITypeSymbol? type) =>
      type is not null
      && TheTypesAValueOfItIs(type).Any(it => IsITaggregateTevent(it) || IsAPublisherTeventWrappingATaggregatesTevent(it));

   bool IsAPublisherTeventWrappingATaggregatesTevent(INamedTypeSymbol type) =>
      IsIPublisherTevent(type) && IsATaggregatesTevent(type.TypeArguments[0]);

   /// <summary>The types a value of <paramref name="type"/> is an instance of, the interfaces among them: <paramref name="type"/> itself, the<br/>
   /// interfaces it implements, and, for a type parameter, its constraints and theirs.</summary>
   static IEnumerable<INamedTypeSymbol> TheTypesAValueOfItIs(ITypeSymbol type) =>
      type is ITypeParameterSymbol typeParameter
         ? typeParameter.ConstraintTypes.SelectMany(TheTypesAValueOfItIs)
         : ItAndItsInterfaces(type);

   static IEnumerable<INamedTypeSymbol> ItAndItsInterfaces(ITypeSymbol type) =>
      type is INamedTypeSymbol namedType ? new[] { namedType }.Concat(namedType.AllInterfaces) : type.AllInterfaces;

   bool DerivesFromCompzesWrapperTeventClass(INamedTypeSymbol type)
   {
      for(var baseType = type.BaseType; baseType is not null; baseType = baseType.BaseType)
      {
         if(IsCompzesWrapperTeventClass(baseType)) return true;
      }
      return false;
   }

   bool IsCompzesWrapperTeventClass(INamedTypeSymbol type) =>
      type.OriginalDefinition is { Name: "TaggregateTevent", Arity: 1 } wrapper
      && SymbolEqualityComparer.Default.Equals(wrapper.ContainingAssembly, _taggregateTeventInterface.ContainingAssembly);

   bool IsITaggregateTevent(ITypeSymbol type) => SymbolEqualityComparer.Default.Equals(type.OriginalDefinition, _taggregateTeventInterface);

   bool IsIPublisherTevent(INamedTypeSymbol type) => SymbolEqualityComparer.Default.Equals(type.OriginalDefinition, _publisherTeventInterface);
}
