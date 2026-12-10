using System.Collections.Immutable;
using Compze.Teventive.Analyzers._internal;
using Compze.Teventive.Analyzers._private;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Compze.Teventive.Analyzers;

/// <summary>
/// Warns of a taggregate's tevent interface that no class implements: one with no tevent interface nested in it, which only a tevent<br/>
/// class of its own could implement. Compze.Teventive.CodeFixes' code fix adds that class.
/// </summary>
/// <remarks>
/// A taggregate publishes only instances of its tevent classes, so a tevent interface that no class implements is a tevent the<br/>
/// taggregate can never publish: a subscriber to it waits for what never comes.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class TeventClassCoverageAnalyzer : DiagnosticAnalyzer
{
   //review-naming: CompzeTeventive0015, new: the id of the warning, after the other warnings of the structure of a taggregate's tevents.
   /// <summary>The id of the warning of a tevent interface that no class implements, which Compze.Teventive.CodeFixes' code fix fixes.</summary>
   internal const string HasNoTeventClassId = "CompzeTeventive0015";

   /// <summary>The property of a warning of <see cref="HasNoTeventClassId"/> that names the tevent interface, by its documentation comment id.</summary>
   internal const string TheTeventInterfaceProperty = "TheTeventInterface";

   static readonly DiagnosticDescriptor HasNoTeventClass = TeventStructureRule.Warning(
      HasNoTeventClassId,
      "A taggregate's tevent interface has no tevent class",
      "'{0}' is a tevent of the taggregate whose tevents '{1}' roots, and no class implements it: the taggregate publishes only instances of its tevent classes, so it can never publish '{0}', and a subscriber to it never gets one. Add the tevent class of '{0}', which declares it and derives from the tevent class of the interface it is nested in. The code fix adds it, with a property for each of '{0}''s.");

   /// <inheritdoc/>
   public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = [HasNoTeventClass];

   /// <inheritdoc/>
   public override void Initialize(AnalysisContext context)
   {
      context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
      context.EnableConcurrentExecution();
      context.RegisterCompilationStartAction(compilation =>
      {
         if(TaggregateTevents.Of(compilation.Compilation) is not {} tevents) return;
         var classes = new TeventClassesOfTheAssembly(compilation.Compilation.Assembly);
         compilation.RegisterSymbolAction(type => Check(type, tevents, classes), SymbolKind.NamedType);
      });
   }

   static void Check(SymbolAnalysisContext context, TaggregateTevents tevents, TeventClassesOfTheAssembly classes)
   {
      var type = (INamedTypeSymbol)context.Symbol;
      if(!tevents.IsAnInnermostLevel(type) || classes.AnyImplements(type)) return;

      var properties = ImmutableDictionary<string, string?>.Empty.Add(TheTeventInterfaceProperty, DocumentationCommentId.CreateDeclarationId(type));
      context.ReportDiagnostic(Diagnostic.Create(HasNoTeventClass, type.Locations[0], properties, Display.Of(type), Display.Of(tevents.TheRootItIsNestedIn(type))));
   }
}
