using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace Compze.Tessaging.Abstractions.Analyzers._private;

/// <summary>
/// The tevent hierarchies of every kind as one compilation sees them, a taggregate's, a shared tomponent's or any other: what is a<br/>
/// tevent interface, a root, a level, a wrapper and a tevent class. Each hierarchy is named by nesting its interfaces in its root, a<br/>
/// level in the level it is, and its classes mirror the levels, as compze.net's page on tevent naming shows.
/// </summary>
/// <remarks>
/// A hierarchy's <b>root</b> is a tevent interface nested in no other: it directly extends one of Compze's base tevent interfaces,<br/>
/// such as <c>ITevent</c>, <c>IExactlyOnceTevent</c> or <c>ITaggregateTevent</c>, or the root of exactly one other hierarchy, which it<br/>
/// inherits. Every other tevent interface of it is a <b>level</b>, nested in the root, implementing the interface it is nested in.<br/>
/// A <b>wrapper</b>, such as <c>IUserTevent&lt;out T&gt; : ITaggregateTevent&lt;T&gt;</c>, extends Compze's <c>IPublisherTevent&lt;out T&gt;</c>,<br/>
/// and is no root. Compze's own interfaces are those declared in its assemblies of <c>ITevent</c> and of <c>ITaggregateTevent</c>.
/// </remarks>
sealed class TeventHierarchies
{
   /// <summary>
   /// Compze's base tevent interfaces, which a root directly extends: those of Compze.Teventive, a taggregate's and a shared tentity's,<br/>
   /// where the compilation references it.
   /// </summary>
   static readonly ImmutableArray<string> TheMetadataNamesOfCompzesBaseTeventInterfaces =
   [
      "Compze.Tessaging.TessageTypes.ITevent", "Compze.Tessaging.TessageTypes.IRemotableTevent", "Compze.Tessaging.TessageTypes.IExactlyOnceTevent",
      "Compze.Teventive.Taggregates.Tevents.ITaggregateTevent", "Compze.Teventive.Taggregates.Tevents.ITaggregateTeventWithIdentity",
      "Compze.Teventive.Taggregates.BaseClasses.Shared.ISharedTentityTevent"
   ];

   readonly INamedTypeSymbol _teventInterface;
   readonly INamedTypeSymbol _publisherTeventInterface;
   readonly IReadOnlyList<INamedTypeSymbol> _compzesBaseTeventInterfaces;
   readonly IReadOnlyList<IAssemblySymbol> _compzesAssemblies;

   TeventHierarchies(Compilation compilation, INamedTypeSymbol teventInterface, INamedTypeSymbol publisherTeventInterface)
   {
      _teventInterface = teventInterface;
      _publisherTeventInterface = publisherTeventInterface;
      _compzesBaseTeventInterfaces = TheMetadataNamesOfCompzesBaseTeventInterfaces.Select(compilation.GetTypeByMetadataName).OfType<INamedTypeSymbol>().ToList();
      _compzesAssemblies = _compzesBaseTeventInterfaces.Select(it => it.ContainingAssembly).Distinct<IAssemblySymbol>(SymbolEqualityComparer.Default).ToList();
   }

   /// <summary>The tevent hierarchies as <paramref name="compilation"/> sees them, or null when it references no Tessaging's tessage types.</summary>
   internal static TeventHierarchies? Of(Compilation compilation) =>
      compilation.GetTypeByMetadataName("Compze.Tessaging.TessageTypes.ITevent") is {} teventInterface
      && compilation.GetTypeByMetadataName("Compze.Tessaging.TessageTypes.IPublisherTevent`1") is {} publisherTeventInterface
         ? new TeventHierarchies(compilation, teventInterface, publisherTeventInterface)
         : null;

   /// <summary>Whether <paramref name="type"/> is a level of a tevent hierarchy: an interface nested in a tevent interface that it is, or a level below.</summary>
   internal bool IsALevel(INamedTypeSymbol type) =>
      type.ContainingType is { TypeKind: TypeKind.Interface } container
      && IsATevent(container)
      && IsALevelBelow(type, container);

   /// <summary>Whether <paramref name="type"/> is a tevent interface of any kind: <c>ITevent</c>, or an interface that extends it, Compze's own included.</summary>
   internal bool IsATeventInterface(ITypeSymbol? type) => type is INamedTypeSymbol { TypeKind: TypeKind.Interface } namedType && IsATevent(namedType);

   /// <summary>
   /// Whether <paramref name="type"/> is a consumer's tevent interface of a hierarchy: a tevent interface declared outside Compze that is no<br/>
   /// wrapper. The structure rules concern these.
   /// </summary>
   internal bool IsAHierarchysTeventInterface(ITypeSymbol? type) =>
      IsATeventInterface(type) && !IsCompzes(type!) && !IsAWrapper((INamedTypeSymbol)type!);

   /// <summary>
   /// Whether <paramref name="type"/> is a wrapper tevent interface: one that extends Compze's <c>IPublisherTevent&lt;out T&gt;</c>, nested in<br/>
   /// no hierarchy, such as <c>IUserTevent&lt;out T&gt; : ITaggregateTevent&lt;T&gt;</c>. A wrapper nested in a level, which adopts another<br/>
   /// hierarchy's tevent, is a level of its own hierarchy.
   /// </summary>
   internal bool IsAWrapper(INamedTypeSymbol type) =>
      type.AllInterfaces.Any(it => SymbolEqualityComparer.Default.Equals(it.OriginalDefinition, _publisherTeventInterface))
      && TheTeventInterfaceItIsWithin(type) is null;

   /// <summary>Whether <paramref name="type"/> is one of Compze's base tevent interfaces, which a root directly extends: <c>ITevent</c>, <c>ITaggregateTevent</c> and their like.</summary>
   internal bool IsCompzesBaseTeventInterface(ITypeSymbol type) =>
      _compzesBaseTeventInterfaces.Any(it => SymbolEqualityComparer.Default.Equals(it, type.OriginalDefinition));

   /// <summary>Whether <paramref name="symbol"/> is Compze's own: declared in its assembly of <c>ITevent</c> or of <c>ITaggregateTevent</c>.</summary>
   internal bool IsCompzes(ISymbol symbol) =>
      _compzesAssemblies.Contains(symbol.ContainingAssembly, SymbolEqualityComparer.Default)
      || SymbolEqualityComparer.Default.Equals(symbol.ContainingAssembly, _teventInterface.ContainingAssembly);

   /// <summary>
   /// The consumer's tevent interface of a hierarchy that <paramref name="type"/> is nested in, directly or in a type nested in it, the<br/>
   /// innermost: null when it is nested in none.
   /// </summary>
   internal INamedTypeSymbol? TheTeventInterfaceItIsWithin(INamedTypeSymbol type)
   {
      for(var container = type.ContainingType; container is not null; container = container.ContainingType)
      {
         if(IsATeventInterface(container) && !IsCompzes(container)) return container;
      }
      return null;
   }

   /// <summary>Whether <paramref name="type"/> is nested, however deep, in a consumer's tevent interface.</summary>
   internal bool IsWithinAHierarchy(INamedTypeSymbol type) => TheTeventInterfaceItIsWithin(type) is not null;

   /// <summary>Whether <paramref name="teventInterface"/> is a root: a consumer's tevent interface of a hierarchy, nested in no other, however deep.</summary>
   internal bool IsARoot(INamedTypeSymbol teventInterface) => IsAHierarchysTeventInterface(teventInterface) && !IsWithinAHierarchy(teventInterface);

   /// <summary>The roots <paramref name="type"/> is, or implements: those of its hierarchy, and of each hierarchy its root inherits.</summary>
   internal IReadOnlyList<INamedTypeSymbol> RootsOf(ITypeSymbol type) =>
      ItAndItsInterfaces(type)
         .Select(it => it.OriginalDefinition)
         .Where(IsARoot)
         .Distinct<INamedTypeSymbol>(SymbolEqualityComparer.Default)
         .ToList();

   /// <summary>The root among <paramref name="roots"/> that extends all the others: null when two of them belong to unrelated hierarchies.</summary>
   internal static INamedTypeSymbol? TheMostDerivedOf(IReadOnlyList<INamedTypeSymbol> roots) =>
      roots.FirstOrDefault(candidate => roots.All(other => IsOrExtends(candidate, other)));

   /// <summary>Whether <paramref name="teventInterface"/> is <paramref name="other"/>, or extends it.</summary>
   internal static bool IsOrExtends(INamedTypeSymbol teventInterface, INamedTypeSymbol other) =>
      SymbolEqualityComparer.Default.Equals(teventInterface.OriginalDefinition, other.OriginalDefinition) || Extends(teventInterface, other);

   /// <summary>Whether <paramref name="type"/> extends, or implements, <paramref name="other"/>, directly or through other interfaces.</summary>
   internal static bool Extends(ITypeSymbol type, INamedTypeSymbol other) =>
      type.AllInterfaces.Any(it => SymbolEqualityComparer.Default.Equals(it.OriginalDefinition, other.OriginalDefinition));

   /// <summary>Whether <paramref name="type"/> is a tevent class: a class that implements a tevent interface.</summary>
   internal bool IsATeventClass(INamedTypeSymbol type) => type.TypeKind == TypeKind.Class && IsATevent(type);

   /// <summary>The tevent interfaces of any kind that <paramref name="type"/> declares: those it lists among what it implements.</summary>
   internal IReadOnlyList<INamedTypeSymbol> TheTeventInterfacesDeclaredBy(INamedTypeSymbol type) =>
      type.Interfaces.Where(IsATeventInterface).ToList();

   bool IsATevent(INamedTypeSymbol type) =>
      SymbolEqualityComparer.Default.Equals(type.OriginalDefinition, _teventInterface)
      || type.AllInterfaces.Any(it => SymbolEqualityComparer.Default.Equals(it.OriginalDefinition, _teventInterface));

   /// <summary>Whether <paramref name="type"/> is an interface that is <paramref name="level"/>, as a level below it is.</summary>
   static bool IsALevelBelow(INamedTypeSymbol type, INamedTypeSymbol level) =>
      type.TypeKind == TypeKind.Interface
      && type.AllInterfaces.Any(it => SymbolEqualityComparer.Default.Equals(it.OriginalDefinition, level.OriginalDefinition));

   static IEnumerable<INamedTypeSymbol> ItAndItsInterfaces(ITypeSymbol type) =>
      type is INamedTypeSymbol namedType ? new[] { namedType }.Concat(namedType.AllInterfaces) : type.AllInterfaces;
}
