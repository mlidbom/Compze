using System.Collections.Immutable;
using Compze.Teventive.Analyzers._private;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Compze.Teventive.Analyzers;

/// <summary>
/// Suppresses the .NET SDK's warnings that the structure of a taggregate's tevents breaks on purpose, where it does, and nowhere else:<br/>
/// - CA1715, that an interface's name should start with I, on a level of a tevent hierarchy, which may drop it:<br/>
///   <c>IUserTevent.Profile.Renamed</c>;<br/>
/// - CA1034, that a nested type should not be visible, on a level, and on a tevent class nested in the tevent class it derives from,<br/>
///   as the tevent classes mirror the levels they implement;<br/>
/// - CA1812, that an internal class is never instantiated, on a wrapper tevent class, whose instances Compze makes by reflection.
/// </summary>
/// <remarks>
/// It recognizes each by what the type is, not by the name of its file: a consumer needs no .editorconfig section and no<br/>
/// <c>#pragma</c> for them. Each other warning of these kinds stands.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class TeventStructureWarningSuppressor : DiagnosticSuppressor
{
   const string InterfaceNameWithoutI = "CA1715";
   const string VisibleNestedType = "CA1034";
   const string InternalClassNeverInstantiated = "CA1812";

   //review-naming: CompzeTeventive1001 to CompzeTeventive1004, the ids of the suppressions, which a consumer sees beside each warning they
   //   suppress, in the build's log and in the IDE. Chosen without asking, after CompzeThreading1001's pattern.
   static readonly SuppressionDescriptor ALevelMayDropTheI = new(
      "CompzeTeventive1001",
      InterfaceNameWithoutI,
      "A level of a taggregate's tevent hierarchy may drop the I from its name: read from the root down, IUserTevent.Profile.Renamed says what it is.");

   static readonly SuppressionDescriptor ALevelIsNestedInTheLevelItExtends = new(
      "CompzeTeventive1002",
      VisibleNestedType,
      "Each level of a taggregate's tevent hierarchy is nested in the level it extends, so that the hierarchy shows in one place everything the taggregate publishes.");

   static readonly SuppressionDescriptor ATeventClassIsNestedAsTheLevelItImplements = new(
      "CompzeTeventive1004",
      VisibleNestedType,
      "A taggregate's tevent classes mirror the levels of its tevent hierarchy: each is nested in the tevent class it derives from, with what it needs, such as a tentity's id getter and setter.");

   static readonly SuppressionDescriptor CompzeInstantiatesWrapperTevents = new(
      "CompzeTeventive1003",
      InternalClassNeverInstantiated,
      "Compze makes the instances of a wrapper tevent class by reflection, wrapping each tevent a taggregate publishes.");

   /// <inheritdoc/>
   public override ImmutableArray<SuppressionDescriptor> SupportedSuppressions { get; } =
      [ALevelMayDropTheI, ALevelIsNestedInTheLevelItExtends, ATeventClassIsNestedAsTheLevelItImplements, CompzeInstantiatesWrapperTevents];

   /// <inheritdoc/>
   public override void ReportSuppressions(SuppressionAnalysisContext context)
   {
      if(TaggregateTevents.Of(context.Compilation) is not {} tevents) return;

      foreach(var warning in context.ReportedDiagnostics)
      {
         if(TheTypeDeclaredAt(warning, context) is not {} type) continue;

         if(SuppressionOf(warning, type, tevents) is {} suppression) context.ReportSuppression(Suppression.Create(suppression, warning));
      }
   }

   SuppressionDescriptor? SuppressionOf(Diagnostic warning, INamedTypeSymbol type, TaggregateTevents tevents) => warning.Id switch
   {
      InterfaceNameWithoutI when IsALevelExtendingTheLevelItIsNestedIn(type, tevents) => ALevelMayDropTheI,
      VisibleNestedType when IsALevelExtendingTheLevelItIsNestedIn(type, tevents) => ALevelIsNestedInTheLevelItExtends,
      VisibleNestedType when IsNestedAsPartOfTheTeventClassItIsNestedIn(type, tevents) => ATeventClassIsNestedAsTheLevelItImplements,
      InternalClassNeverInstantiated when tevents.IsAWrapperTeventClass(type) => CompzeInstantiatesWrapperTevents,
      _ => null
   };

   static bool IsALevelExtendingTheLevelItIsNestedIn(INamedTypeSymbol type, TaggregateTevents tevents) =>
      tevents.TheTeventInterfaceItIsNestedIn(type) is {} level
      && type.Interfaces.Any(it => SymbolEqualityComparer.Default.Equals(it.OriginalDefinition, level.OriginalDefinition));

   /// <summary>
   /// Whether <paramref name="type"/> is nested in a tevent class as part of it: a tevent class deriving from it, or the getter and<br/>
   /// setter of the id of a tentity's tevents.
   /// </summary>
   static bool IsNestedAsPartOfTheTeventClassItIsNestedIn(INamedTypeSymbol type, TaggregateTevents tevents) =>
      type.ContainingType is {} teventClass
      && tevents.IsATeventClass(teventClass)
      && (tevents.IsATeventClass(type) && DerivesFrom(type, teventClass) || tevents.IsATentityTeventIdGetterSetter(type));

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
