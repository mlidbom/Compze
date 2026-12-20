using System.Collections.Immutable;
using Compze.Teventive.Analyzers._internal;
using Compze.Teventive.Analyzers._private;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Compze.Teventive.Analyzers;

/// <summary>Warns at a reference to a nested tevent interface that leaves out part of its nesting.</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class TeventReferenceAnalyzer : DiagnosticAnalyzer
{
   //review-naming: TeventReferenceAnalyzer and CompzeTeventive0017, the warning about how a consumer refers to a nested tevent interface.
   internal const string ShortenedReferenceId = "CompzeTeventive0017";

   static readonly DiagnosticDescriptor ShortenedReference = TeventStructureRule.Warning(
      ShortenedReferenceId,
      "A nested tevent interface is referred to without its whole nesting",
      "Refer to '{0}' by its whole nesting. Each enclosing level says what the tevent belongs to.");

   /// <inheritdoc/>
   public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = [ShortenedReference];

   /// <inheritdoc/>
   public override void Initialize(AnalysisContext context)
   {
      context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
      context.EnableConcurrentExecution();
      context.RegisterCompilationStartAction(compilation =>
      {
         if(compilation.Compilation.GetTypeByMetadataName("Compze.Tessaging.TessageTypes.ITevent") is not {} tevent) return;
         var names = PossibleTeventReferenceNames.GetNames(compilation.Compilation, compilation.CancellationToken);
         compilation.RegisterSyntaxNodeAction(reference =>
         {
            var name = (SimpleNameSyntax)reference.Node;
            if(names.Contains(name.Identifier.ValueText)) Check(reference, name, tevent);
         }, SyntaxKind.IdentifierName, SyntaxKind.GenericName);
      });
   }

   static void Check(SyntaxNodeAnalysisContext context, SimpleNameSyntax name, INamedTypeSymbol tevent)
   {
      if(name.IsVar && context.SemanticModel.GetAliasInfo(name, context.CancellationToken) is null) return;
      if(context.SemanticModel.GetSymbolInfo(name, context.CancellationToken).Symbol is not INamedTypeSymbol { TypeKind: TypeKind.Interface, ContainingType: not null } type
         || !type.AllInterfaces.Contains(tevent, SymbolEqualityComparer.Default)) return;

      var outermost = GetOutermostContainingInterface(type);
      if(outermost is null || outermost.DeclaringSyntaxReferences.Any(it => it.SyntaxTree == name.SyntaxTree && it.Span.Contains(name.Span))
         || name.Ancestors().OfType<UsingDirectiveSyntax>().Any()) return;

      var reference = NestedTypeReference.GetReferenceSyntax(name);
      if(NestedTypeReference.QualifiesAnotherNestedTevent(reference, context.SemanticModel, tevent, context.CancellationToken)) return;
      if(NestedTypeReference.FindMissingNesting(name, type, outermost, context.SemanticModel, context.CancellationToken) is null) return;
      context.ReportDiagnostic(Diagnostic.Create(ShortenedReference, reference.GetLocation(), Display.Format(type)));
   }

   internal static INamedTypeSymbol? GetOutermostContainingInterface(INamedTypeSymbol type)
   {
      INamedTypeSymbol? outermost = null;
      for(var parent = type.ContainingType; parent is not null; parent = parent.ContainingType)
         if(parent.TypeKind == TypeKind.Interface) outermost = parent;
      return outermost;
   }
}
