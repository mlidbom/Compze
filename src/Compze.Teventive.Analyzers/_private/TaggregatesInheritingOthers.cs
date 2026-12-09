using Microsoft.CodeAnalysis;

namespace Compze.Teventive.Analyzers._private;

/// <summary>
/// The taggregate classes one compilation declares that inherit another taggregate class, such as a <c>Cat</c> inheriting an<br/>
/// <c>Animal</c>: the roots of the tevent hierarchies of the taggregates they inherit. Only such a taggregate publishes tevents<br/>
/// whose root extends another taggregate's root.
/// </summary>
/// <remarks>Found once for the compilation, the first time it is asked, by going through every class the compilation declares.</remarks>
sealed class TaggregatesInheritingOthers
{
   readonly INamedTypeSymbol _taggregateBaseClass;
   readonly IAssemblySymbol _assembly;
   readonly Lazy<IReadOnlyList<INamedTypeSymbol>> _rootsOfTheTaggregatesInherited;

   TaggregatesInheritingOthers(INamedTypeSymbol taggregateBaseClass, IAssemblySymbol assembly)
   {
      _taggregateBaseClass = taggregateBaseClass;
      _assembly = assembly;
      _rootsOfTheTaggregatesInherited = new Lazy<IReadOnlyList<INamedTypeSymbol>>(FindTheRootsOfTheTaggregatesInherited);
   }

   /// <summary>The taggregates <paramref name="compilation"/> declares that inherit another, or null when it references no Compze.Teventive.</summary>
   internal static TaggregatesInheritingOthers? Of(Compilation compilation) =>
      compilation.GetTypeByMetadataName("Compze.Teventive.Taggregates.BaseClasses.Taggregate`5") is {} taggregateBaseClass
         ? new TaggregatesInheritingOthers(taggregateBaseClass, compilation.Assembly)
         : null;

   /// <summary>
   /// Whether a taggregate class of the compilation inherits a taggregate whose tevents are rooted in <paramref name="root"/>, or in<br/>
   /// a root <paramref name="root"/> extends: such as <c>Cat</c>, for <c>IAnimalTevent</c>, and, for <c>ICatTevent</c>, a<br/>
   /// <c>Kitten</c> inheriting <c>Cat</c>, whose tevents are <c>IAnimalTevent</c>'s too.
   /// </summary>
   internal bool AnyInheritsTheTaggregateOf(INamedTypeSymbol root) =>
      _rootsOfTheTaggregatesInherited.Value.Any(rootOfAnInherited => TaggregateTevents.IsOrExtends(root, rootOfAnInherited));

   IReadOnlyList<INamedTypeSymbol> FindTheRootsOfTheTaggregatesInherited() =>
      ClassesIn(_assembly.GlobalNamespace)
        .Select(TheRootOfTheTaggregateItInherits)
        .OfType<INamedTypeSymbol>()
        .Distinct<INamedTypeSymbol>(SymbolEqualityComparer.Default)
        .ToList();

   /// <summary>
   /// The root of the tevent hierarchy of the taggregate <paramref name="type"/> inherits: the second type argument of the<br/>
   /// <c>Taggregate&lt;,,,,&gt;</c> it derives from, when the first, the taggregate's own class, is a class <paramref name="type"/> derives from.
   /// </summary>
   INamedTypeSymbol? TheRootOfTheTaggregateItInherits(INamedTypeSymbol type)
   {
      for(var baseType = type.BaseType; baseType is not null; baseType = baseType.BaseType)
      {
         if(SymbolEqualityComparer.Default.Equals(baseType.OriginalDefinition, _taggregateBaseClass))
         {
            var taggregateClass = baseType.TypeArguments[0];
            return SymbolEqualityComparer.Default.Equals(taggregateClass, type) ? null : baseType.TypeArguments[1] as INamedTypeSymbol;
         }
      }
      return null;
   }

   static IEnumerable<INamedTypeSymbol> ClassesIn(INamespaceSymbol @namespace) =>
      @namespace.GetNamespaceMembers().SelectMany(ClassesIn)
                .Concat(@namespace.GetTypeMembers().SelectMany(ItAndTheTypesNestedInIt))
                .Where(it => it.TypeKind == TypeKind.Class);

   static IEnumerable<INamedTypeSymbol> ItAndTheTypesNestedInIt(INamedTypeSymbol type) =>
      new[] { type }.Concat(type.GetTypeMembers().SelectMany(ItAndTheTypesNestedInIt));
}
