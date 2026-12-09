using System.Collections.Immutable;
using Compze.Teventive.Analyzers._private;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Compze.Teventive.Analyzers;

/// <summary>
/// Warns of a class or struct that implements a taggregate's tevent interfaces without being one of that taggregate's tevent<br/>
/// classes: each derives from Compze's <c>TaggregateTevent</c> through the class that implements the root of the taggregate's<br/>
/// tevent hierarchy, in the assembly that declares the hierarchy, and implements the tevents of that one taggregate.
/// </summary>
/// <remarks>
/// A taggregate publishes only instances of its own tevent classes. An instance of any other class that implements its tevent<br/>
/// interfaces tells the subscribers of those tevents of something that never happened to the taggregate.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class TeventClassAnalyzer : DiagnosticAnalyzer
{
   static readonly DiagnosticDescriptor IsNotOneOfTheTaggregatesTeventClasses = TeventStructureRule.Warning(
      "CompzeTeventive0004",
      "A class implements a taggregate's tevent without being one of that taggregate's tevent classes",
      "'{0}' implements '{1}', a tevent of the taggregate whose tevents '{2}' roots, without being one of that taggregate's tevent classes, which derive from TaggregateTevent through the class that implements '{2}'. Only the taggregate publishes its tevents, as instances of its own tevent classes: an instance of any other class tells every subscriber of '{1}' of something that never happened to that taggregate. If the taggregate is to publish '{0}', derive it from the class that implements '{2}'. If it stands in for the taggregate's tevent in a test, have the taggregate publish the real one. If something else publishes it, root it in a tevent hierarchy of its own.");

   static readonly DiagnosticDescriptor IsInAnotherAssemblyThanItsHierarchy = TeventStructureRule.Warning(
      "CompzeTeventive0005",
      "A tevent class is declared in another assembly than its taggregate's tevent hierarchy",
      "'{0}' implements '{1}', of the tevent hierarchy rooted in '{2}', which is declared in the assembly {3}. A taggregate's tevents, their interfaces and their classes, are declared in the assembly of its tevent hierarchy, beside the taggregate that publishes them, so that one place shows everything it publishes. Move '{0}' to {3}. If something in this assembly publishes it, it is no tevent of that taggregate: root it in a tevent hierarchy of its own.");

   static readonly DiagnosticDescriptor ImplementsTheTeventsOfTwoTaggregates = TeventStructureRule.Warning(
      "CompzeTeventive0006",
      "A class implements the tevents of two taggregates",
      "'{0}' implements tevents of two taggregates, whose tevent hierarchies '{1}' and '{2}' root. A taggregate publishes only its own tevents, so an instance of '{0}' is a tevent of one of them that the other never published, and tells the subscribers of the other's tevents of something that never happened to it. Implement the tevents of one taggregate only, and where the other has something to say of the same thing, give it a tevent of its own.");

   /// <inheritdoc/>
   public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
      [IsNotOneOfTheTaggregatesTeventClasses, IsInAnotherAssemblyThanItsHierarchy, ImplementsTheTeventsOfTwoTaggregates];

   /// <inheritdoc/>
   public override void Initialize(AnalysisContext context)
   {
      context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
      context.EnableConcurrentExecution();
      context.RegisterCompilationStartAction(compilation =>
      {
         if(TaggregateTevents.Of(compilation.Compilation) is not {} tevents) return;
         compilation.RegisterSymbolAction(type => Check(type, tevents), SymbolKind.NamedType);
      });
   }

   static void Check(SymbolAnalysisContext context, TaggregateTevents tevents)
   {
      var type = (INamedTypeSymbol)context.Symbol;
      if(type.TypeKind is not (TypeKind.Class or TypeKind.Struct)) return;

      var roots = tevents.RootsOf(type);
      if(roots.Count == 0) return;

      var location = type.Locations[0];
      var rootsOfTheWholeHierarchies = tevents.TheRootsOfTheWholeHierarchiesOf(type);
      if(rootsOfTheWholeHierarchies.Count > 1)
      {
         Report(ImplementsTheTeventsOfTwoTaggregates, type, rootsOfTheWholeHierarchies[0], rootsOfTheWholeHierarchies[1]);
         return;
      }

      var rootOfTheWholeHierarchy = rootsOfTheWholeHierarchies[0];
      var ownRoot = tevents.TheMostDerivedOf(roots) ?? rootOfTheWholeHierarchy;
      var teventInterface = type.Interfaces.FirstOrDefault(tevents.IsATeventInterface) ?? ownRoot;
      if(!tevents.DerivesFromTaggregateTevent(type) || !ItOrAClassItDerivesFromDeclares(type, rootOfTheWholeHierarchy))
         Report(IsNotOneOfTheTaggregatesTeventClasses, type, teventInterface, rootOfTheWholeHierarchy);
      else if(!SymbolEqualityComparer.Default.Equals(type.ContainingAssembly, ownRoot.ContainingAssembly))
         Report(IsInAnotherAssemblyThanItsHierarchy, type, teventInterface, ownRoot, ownRoot.ContainingAssembly);

      void Report(DiagnosticDescriptor rule, params ISymbol[] symbols) =>
         context.ReportDiagnostic(Diagnostic.Create(rule, location, symbols.Select(it => it is IAssemblySymbol assembly ? assembly.Name : Display.Of(it)).ToArray<object>()));
   }

   /// <summary>
   /// Whether <paramref name="type"/>, or a class it derives from, lists <paramref name="root"/> among the interfaces it implements: the class<br/>
   /// that implements the root of the whole hierarchy, which each of the taggregate's tevent classes derives from, or is, as the taggregate<br/>
   /// publishes only its instances.
   /// </summary>
   static bool ItOrAClassItDerivesFromDeclares(INamedTypeSymbol type, INamedTypeSymbol root)
   {
      for(var classOfIt = type; classOfIt is not null; classOfIt = classOfIt.BaseType)
      {
         if(classOfIt.Interfaces.Any(it => SymbolEqualityComparer.Default.Equals(it.OriginalDefinition, root))) return true;
      }
      return false;
   }
}
