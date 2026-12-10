using Microsoft.CodeAnalysis;

namespace Compze.Teventive.Analyzers._internal;

/// <summary>
/// The classes of one assembly, as the tevent interfaces they implement: which of a taggregate's tevent interfaces a class of the<br/>
/// assembly implements, and which class declares one, listing it among what it implements.
/// </summary>
/// <remarks>
/// A taggregate's tevent classes are declared in the assembly of its tevent interfaces, so the classes of that assembly are all the<br/>
/// classes that can implement them. Found once, the first time they are asked for, by going through the assembly's types.
/// </remarks>
sealed class TeventClassesOfTheAssembly
{
   readonly Lazy<IReadOnlyList<INamedTypeSymbol>> _classes;
   readonly Lazy<HashSet<INamedTypeSymbol>> _implementedInterfaces;

   internal TeventClassesOfTheAssembly(IAssemblySymbol assembly)
   {
      _classes = new Lazy<IReadOnlyList<INamedTypeSymbol>>(() => ClassesIn(assembly.GlobalNamespace).ToList());
      _implementedInterfaces = new Lazy<HashSet<INamedTypeSymbol>>(() => new HashSet<INamedTypeSymbol>(_classes.Value.SelectMany(it => it.AllInterfaces).Select(it => it.OriginalDefinition),
                                                                                                         SymbolEqualityComparer.Default));
   }

   /// <summary>Whether a class of the assembly implements <paramref name="teventInterface"/>, listing it or an interface that extends it.</summary>
   internal bool AnyImplements(INamedTypeSymbol teventInterface) => _implementedInterfaces.Value.Contains(teventInterface.OriginalDefinition);

   /// <summary>
   /// The class of the assembly that declares <paramref name="teventInterface"/>, listing it among what it implements, and isn't generic,<br/>
   /// as a wrapper tevent class is: the first in the order of their names, or null when none does.
   /// </summary>
   internal INamedTypeSymbol? TheClassDeclaring(INamedTypeSymbol teventInterface) =>
      _classes.Value.Where(it => !it.IsGenericType && it.Interfaces.Any(@interface => SymbolEqualityComparer.Default.Equals(@interface.OriginalDefinition, teventInterface.OriginalDefinition)))
              .OrderBy(it => it.ToDisplayString(), StringComparer.Ordinal)
              .FirstOrDefault();

   static IEnumerable<INamedTypeSymbol> ClassesIn(INamespaceSymbol @namespace) =>
      @namespace.GetNamespaceMembers().SelectMany(ClassesIn)
                .Concat(@namespace.GetTypeMembers().SelectMany(ItAndTheTypesNestedInIt))
                .Where(it => it.TypeKind == TypeKind.Class);

   static IEnumerable<INamedTypeSymbol> ItAndTheTypesNestedInIt(INamedTypeSymbol type) =>
      new[] { type }.Concat(type.GetTypeMembers().SelectMany(ItAndTheTypesNestedInIt));
}
