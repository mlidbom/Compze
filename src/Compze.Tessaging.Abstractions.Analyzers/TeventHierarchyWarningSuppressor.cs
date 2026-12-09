using System.Collections.Immutable;
using Compze.Tessaging.Abstractions.Analyzers._private;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Compze.Tessaging.Abstractions.Analyzers;

/// <summary>
/// Suppresses the .NET SDK's warnings that the structure of every tevent hierarchy breaks on purpose, where it does, and nowhere else:<br/>
/// - CA1715, that an interface's name should start with I, on a level of a tevent hierarchy, which may drop it:<br/>
///   <c>IUserTevent.Profile.Renamed</c>;<br/>
/// - CA1034, that a nested type should not be visible, on a level, and on a tevent class nested in the tevent class it derives from,<br/>
///   as the tevent classes mirror the levels they implement.
/// </summary>
/// <remarks>
/// It recognizes each by what the type is, not by the name of its file: a consumer needs no .editorconfig section and no<br/>
/// <c>#pragma</c> for them. Each other warning of these kinds stands. The levels and tevent classes are those of every tevent<br/>
/// hierarchy, a taggregate's, a shared tomponent's or a plain one's, as each is named by nesting its interfaces. Compze.Teventive's<br/>
/// package suppresses those that only a taggregate's tevents break.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class TeventHierarchyWarningSuppressor : DiagnosticSuppressor
{
   const string InterfaceNameWithoutI = "CA1715";
   const string VisibleNestedType = "CA1034";

   //review-naming: CompzeTeventive1001, 1002 and 1004, the ids of the suppressions, which a consumer sees beside each warning they
   //   suppress, in the build's log and in the IDE. Released in Compze.Teventive 0.21.0-alpha, and kept as they moved here.
   static readonly SuppressionDescriptor ALevelMayDropTheI = new(
      "CompzeTeventive1001",
      InterfaceNameWithoutI,
      "A level of a tevent hierarchy may drop the I from its name: read from the root down, IUserTevent.Profile.Renamed says what it is.");

   static readonly SuppressionDescriptor ALevelIsNestedInALevelItIs = new(
      "CompzeTeventive1002",
      VisibleNestedType,
      "Each level of a tevent hierarchy is nested in a level it is, so that the hierarchy shows in one place every tevent of it.");

   static readonly SuppressionDescriptor ATeventClassIsNestedAsTheLevelItImplements = new(
      "CompzeTeventive1004",
      VisibleNestedType,
      "Tevent classes mirror the levels of their tevent hierarchy: each is nested in the tevent class it derives from.");

   /// <inheritdoc/>
   public override ImmutableArray<SuppressionDescriptor> SupportedSuppressions { get; } =
      [ALevelMayDropTheI, ALevelIsNestedInALevelItIs, ATeventClassIsNestedAsTheLevelItImplements];

   /// <inheritdoc/>
   public override void ReportSuppressions(SuppressionAnalysisContext context)
   {
      if(TeventHierarchies.Of(context.Compilation) is not {} hierarchies) return;

      foreach(var warning in context.ReportedDiagnostics)
      {
         if(TheTypeDeclaredAt(warning, context) is not {} type) continue;

         if(SuppressionOf(warning, type, hierarchies) is {} suppression) context.ReportSuppression(Suppression.Create(suppression, warning));
      }
   }

   static SuppressionDescriptor? SuppressionOf(Diagnostic warning, INamedTypeSymbol type, TeventHierarchies hierarchies) => warning.Id switch
   {
      InterfaceNameWithoutI when hierarchies.IsALevel(type) => ALevelMayDropTheI,
      VisibleNestedType when hierarchies.IsALevel(type) => ALevelIsNestedInALevelItIs,
      VisibleNestedType when IsATeventClassNestedInTheTeventClassItDerivesFrom(type, hierarchies) => ATeventClassIsNestedAsTheLevelItImplements,
      _ => null
   };

   static bool IsATeventClassNestedInTheTeventClassItDerivesFrom(INamedTypeSymbol type, TeventHierarchies hierarchies) =>
      type.ContainingType is {} teventClass
      && hierarchies.IsATeventClass(teventClass)
      && DerivesFrom(type, teventClass);

   static bool DerivesFrom(INamedTypeSymbol type, INamedTypeSymbol baseClass)
   {
      for(var baseType = type.BaseType; baseType is not null; baseType = baseType.BaseType)
      {
         if(SymbolEqualityComparer.Default.Equals(baseType.OriginalDefinition, baseClass.OriginalDefinition)) return true;
      }
      return false;
   }

   /// <summary>The type whose declaration <paramref name="warning"/> is reported at, its name: null for a warning about anything else, such as a type parameter.</summary>
   static INamedTypeSymbol? TheTypeDeclaredAt(Diagnostic warning, SuppressionAnalysisContext context)
   {
      if(warning.Location.SourceTree is not {} tree) return null;
      var node = tree.GetRoot(context.CancellationToken).FindNode(warning.Location.SourceSpan, getInnermostNodeForTie: true);
      return node is BaseTypeDeclarationSyntax declaration
                ? context.GetSemanticModel(tree).GetDeclaredSymbol(declaration, context.CancellationToken) as INamedTypeSymbol
                : null;
   }
}
