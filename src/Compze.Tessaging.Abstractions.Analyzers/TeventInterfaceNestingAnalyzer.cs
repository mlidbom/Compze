using System.Collections.Immutable;
using System.Linq;
using Compze.Tessaging.Abstractions.Analyzers._private;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Compze.Tessaging.Abstractions.Analyzers;

/// <summary>
/// Warns of what breaks the nesting of every tevent hierarchy, a taggregate's or any other: a tevent interface nested in a type<br/>
/// that is no tevent interface, and an interface that is no tevent nested in a tevent interface.
/// </summary>
/// <remarks>
/// A tevent hierarchy is named by nesting its interfaces, each in the tevent interface it is a kind of, as compze.net's page on<br/>
/// tevent naming shows: read from its root down, a tevent's name says what it is, and everything nested in a tevent interface is a<br/>
/// kind of it, which a subscriber to it gets.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class TeventInterfaceNestingAnalyzer : DiagnosticAnalyzer
{
   //review-naming: CompzeTeventive0013 and CompzeTeventive0014, new: the ids of the warnings, which a consumer sees in the build's
   //   log, in the IDE, and in a #pragma or an .editorconfig line that turns one off. In the family of Compze.Teventive's warnings
   //   of the structure of a taggregate's tevents, as the suppressions here are, since a consumer meets them together.
   const string Category = "Design";
   const string ThePageOnTessageTypes = "https://compze.net/Compze/Tessaging/_docs/tessage-types.html";

   static readonly DiagnosticDescriptor IsNestedInATypeThatIsNoTeventInterface = Warning(
      "CompzeTeventive0013",
      "A tevent interface is nested in a type that is no tevent interface",
      "'{0}' is a tevent interface nested in '{1}', which is no tevent interface. A tevent interface nests only in the tevent interface it is a kind of, so that its name, read from its root down, says what it is, and a subscriber to that tevent interface gets it. If '{0}' is a kind of another tevent, nest it in that tevent's interface, and have it extend that interface. If it roots tevents of its own, declare it in a namespace, not in '{1}'.");

   static readonly DiagnosticDescriptor IsNoTeventNestedInATeventInterface = Warning(
      "CompzeTeventive0014",
      "An interface that is no tevent is nested in a tevent interface",
      "'{0}' is nested in '{1}', a tevent interface, without being a tevent. Everything nested in a tevent interface reads as a kind of that tevent. If '{0}' says what several tevents of '{1}' have in common, make it a tevent interface that extends '{1}', nest those tevents in it, extending it, and a subscriber to it gets them all. If it is no tevent, move it out of '{1}'.");

   /// <inheritdoc/>
   public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = [IsNestedInATypeThatIsNoTeventInterface, IsNoTeventNestedInATeventInterface];

   /// <inheritdoc/>
   public override void Initialize(AnalysisContext context)
   {
      context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
      context.EnableConcurrentExecution();
      context.RegisterCompilationStartAction(compilation =>
      {
         if(TeventHierarchies.Of(compilation.Compilation) is not {} hierarchies) return;
         compilation.RegisterSymbolAction(type => Check(type, hierarchies), SymbolKind.NamedType);
      });
   }

   static void Check(SymbolAnalysisContext context, TeventHierarchies hierarchies)
   {
      var type = (INamedTypeSymbol)context.Symbol;
      if(type.TypeKind != TypeKind.Interface || type.ContainingType is not {} container) return;

      var isATevent = hierarchies.IsATeventInterface(type);
      var isNestedInATeventInterface = hierarchies.IsATeventInterface(container);
      if(isATevent && !isNestedInATeventInterface)
         context.ReportDiagnostic(Diagnostic.Create(IsNestedInATypeThatIsNoTeventInterface, type.Locations[0], Display(type), Display(container)));
      else if(!isATevent && isNestedInATeventInterface)
         context.ReportDiagnostic(Diagnostic.Create(IsNoTeventNestedInATeventInterface, type.Locations[0], Display(type), Display(container)));
   }

   static string Display(ISymbol symbol) => symbol.ToDisplayString(SymbolDisplayFormat.CSharpShortErrorMessageFormat);

   static DiagnosticDescriptor Warning(string id, string title, string message) =>
      new(id,
          title,
          message,
          Category,
          DiagnosticSeverity.Warning,
          //wip: off by default until Magnus has signed off on releasing the rules of the structure of tevents, and decided whether
          //   they come on by default (2026-12-10, topic d593be2e349e429d812d579a654bbc6e). Compze's own build turns them on in the
          //   repository's .editorconfig.
          isEnabledByDefault: false,
          helpLinkUri: $"{ThePageOnTessageTypes}#{id}");
}
