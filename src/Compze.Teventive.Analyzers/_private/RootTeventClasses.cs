using System.Collections.Concurrent;
using Compze.Teventive.Analyzers._internal;
using Microsoft.CodeAnalysis;

namespace Compze.Teventive.Analyzers._private;

/// <summary>
/// The class that implements each root of a taggregate's tevents, such as <c>UserTevent</c> for <c>IUserTevent</c>, or <c>CatTevent</c><br/>
/// for <c>ICatTevent</c>: the class each tevent class of that taggregate derives from, which a warning names as the class to derive from.
/// </summary>
/// <remarks>
/// Found in the assembly that declares the root, where the tevent classes are declared, by going through its classes once for each<br/>
/// root, the first time a warning asks for it: a class that lists the root among what it implements, and is one of the tevent classes<br/>
/// of the taggregate whose whole hierarchy of tevents it belongs to.
/// </remarks>
sealed class RootTeventClasses
{
   readonly TaggregateTevents _tevents;
   readonly ConcurrentDictionary<INamedTypeSymbol, IReadOnlyList<INamedTypeSymbol>> _classesDeclaringRoot = new(SymbolEqualityComparer.Default);

   internal RootTeventClasses(TaggregateTevents tevents) => _tevents = tevents;

   /// <summary>
   /// The class that implements <paramref name="root"/>, one of the tevent classes of the taggregate whose whole hierarchy of tevents<br/>
   /// <paramref name="rootOfTheWholeHierarchy"/> roots, other than <paramref name="classWarnedOf"/>: null when the root's assembly<br/>
   /// declares none.
   /// </summary>
   internal INamedTypeSymbol? ClassOf(INamedTypeSymbol root, INamedTypeSymbol rootOfTheWholeHierarchy, INamedTypeSymbol classWarnedOf) =>
      _classesDeclaringRoot.GetOrAdd(root.OriginalDefinition, FindTheClassesDeclaring)
                           .FirstOrDefault(it => !SymbolEqualityComparer.Default.Equals(it, classWarnedOf.OriginalDefinition)
                                              && _tevents.IsOneOfTheTeventClassesOf(it, rootOfTheWholeHierarchy));

   IReadOnlyList<INamedTypeSymbol> FindTheClassesDeclaring(INamedTypeSymbol root) =>
      ClassesIn(root.ContainingAssembly.GlobalNamespace)
        .Where(it => it.Interfaces.Any(@interface => SymbolEqualityComparer.Default.Equals(@interface.OriginalDefinition, root)))
        .ToList();

   static IEnumerable<INamedTypeSymbol> ClassesIn(INamespaceSymbol @namespace) =>
      @namespace.GetNamespaceMembers().SelectMany(ClassesIn)
                .Concat(@namespace.GetTypeMembers().SelectMany(ItAndTheTypesNestedInIt))
                .Where(it => it.TypeKind == TypeKind.Class);

   static IEnumerable<INamedTypeSymbol> ItAndTheTypesNestedInIt(INamedTypeSymbol type) =>
      new[] { type }.Concat(type.GetTypeMembers().SelectMany(ItAndTheTypesNestedInIt));
}
