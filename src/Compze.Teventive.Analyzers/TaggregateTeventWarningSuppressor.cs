using System.Collections.Immutable;
using Compze.Teventive.Analyzers._internal;
using Compze.Teventive.Analyzers._private;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Compze.Teventive.Analyzers;

/// <summary>
/// Suppresses the .NET SDK's warnings that only the structure of a taggregate's tevents breaks on purpose, where it does, and nowhere<br/>
/// else:<br/>
/// - CA1812, that an internal class is never instantiated, on a wrapper tevent class of a taggregate, whose instances Compze makes<br/>
///   by reflection;<br/>
/// - CA1034, that a nested type should not be visible, on the getter and setter of the id of a tentity's tevents, nested in the<br/>
///   tevent class whose id it gets and sets.
/// </summary>
/// <remarks>
/// It recognizes each by what the type is, not by the name of its file: a consumer needs no .editorconfig section and no<br/>
/// <c>#pragma</c> for them. Each other warning of these kinds stands. The warnings that the structure of every tevent hierarchy breaks,<br/>
/// such as CA1715 on its levels, Compze.Tessaging.Abstractions' package suppresses.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class TaggregateTeventWarningSuppressor : DiagnosticSuppressor
{
   const string VisibleNestedType = "CA1034";
   const string InternalClassNeverInstantiated = "CA1812";

   //review-naming: CompzeTeventive1003, released in Compze.Teventive 0.21.0-alpha, and CompzeTeventive1005, new: the ids of the
   //   suppressions, which a consumer sees beside each warning they suppress. 1005 took the tentity's id getter and setter over from
   //   1004, which moved to Compze.Tessaging.Abstractions' suppressor with the tevent classes of every hierarchy.
   static readonly SuppressionDescriptor CompzeInstantiatesWrapperTevents = new(
      "CompzeTeventive1003",
      InternalClassNeverInstantiated,
      "Compze makes the instances of a wrapper tevent class by reflection, wrapping each tevent a taggregate publishes.");

   static readonly SuppressionDescriptor ATentityTeventClassNestsItsIdGetterSetter = new(
      "CompzeTeventive1005",
      VisibleNestedType,
      "A tentity's tevent class nests the getter and setter of the tentity's id that Compze uses on its tevents.");

   /// <inheritdoc/>
   public override ImmutableArray<SuppressionDescriptor> SupportedSuppressions { get; } =
      [CompzeInstantiatesWrapperTevents, ATentityTeventClassNestsItsIdGetterSetter];

   /// <inheritdoc/>
   public override void ReportSuppressions(SuppressionAnalysisContext context)
   {
      if(TaggregateTevents.Of(context.Compilation) is not {} taggregateTevents) return;

      foreach(var warning in context.ReportedDiagnostics)
      {
         if(TheTypeDeclaredAt(warning, context) is not {} type) continue;

         if(SuppressionOf(warning, type, taggregateTevents) is {} suppression) context.ReportSuppression(Suppression.Create(suppression, warning));
      }
   }

   static SuppressionDescriptor? SuppressionOf(Diagnostic warning, INamedTypeSymbol type, TaggregateTevents taggregateTevents) => warning.Id switch
   {
      InternalClassNeverInstantiated when taggregateTevents.IsAWrapperTeventClass(type) => CompzeInstantiatesWrapperTevents,
      VisibleNestedType when IsATentityTeventIdGetterSetterNestedInATeventClass(type, taggregateTevents) => ATentityTeventClassNestsItsIdGetterSetter,
      _ => null
   };

   static bool IsATentityTeventIdGetterSetterNestedInATeventClass(INamedTypeSymbol type, TaggregateTevents taggregateTevents) =>
      type.ContainingType is { TypeKind: TypeKind.Class } teventClass
      && taggregateTevents.IsATaggregatesTevent(teventClass)
      && taggregateTevents.IsATentityTeventIdGetterSetter(type);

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
