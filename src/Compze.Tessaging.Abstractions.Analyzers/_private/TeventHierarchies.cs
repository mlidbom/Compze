using System.Linq;
using Microsoft.CodeAnalysis;

namespace Compze.Tessaging.Abstractions.Analyzers._private;

/// <summary>
/// The tevent hierarchies of every kind as one compilation sees them, a taggregate's, a shared tomponent's or any other: what is a<br/>
/// tevent interface, what is a level of one, and what is a tevent class. Each is named by nesting its interfaces, a level in the<br/>
/// level it is, and its classes mirror the levels, as compze.net's page on tevent naming shows.
/// </summary>
sealed class TeventHierarchies
{
   readonly INamedTypeSymbol _teventInterface;

   TeventHierarchies(INamedTypeSymbol teventInterface) => _teventInterface = teventInterface;

   /// <summary>The tevent hierarchies as <paramref name="compilation"/> sees them, or null when it references no Tessaging's tessage types.</summary>
   internal static TeventHierarchies? Of(Compilation compilation) =>
      compilation.GetTypeByMetadataName("Compze.Tessaging.TessageTypes.ITevent") is {} teventInterface ? new TeventHierarchies(teventInterface) : null;

   /// <summary>Whether <paramref name="type"/> is a level of a tevent hierarchy: an interface nested in a tevent interface that it is, or a level below.</summary>
   internal bool IsALevel(INamedTypeSymbol type) =>
      type.ContainingType is { TypeKind: TypeKind.Interface } container
      && IsATevent(container)
      && IsALevelBelow(type, container);

   /// <summary>Whether <paramref name="type"/> is a tevent interface: <c>ITevent</c>, or an interface that extends it.</summary>
   internal bool IsATeventInterface(INamedTypeSymbol type) => type.TypeKind == TypeKind.Interface && IsATevent(type);

   /// <summary>Whether <paramref name="type"/> is a tevent class: a class that implements a tevent interface.</summary>
   internal bool IsATeventClass(INamedTypeSymbol type) => type.TypeKind == TypeKind.Class && IsATevent(type);

   bool IsATevent(INamedTypeSymbol type) =>
      SymbolEqualityComparer.Default.Equals(type.OriginalDefinition, _teventInterface)
      || type.AllInterfaces.Any(it => SymbolEqualityComparer.Default.Equals(it.OriginalDefinition, _teventInterface));

   /// <summary>Whether <paramref name="type"/> is an interface that is <paramref name="level"/>, as a level below it is.</summary>
   static bool IsALevelBelow(INamedTypeSymbol type, INamedTypeSymbol level) =>
      type.TypeKind == TypeKind.Interface
      && type.AllInterfaces.Any(it => SymbolEqualityComparer.Default.Equals(it.OriginalDefinition, level.OriginalDefinition));
}
