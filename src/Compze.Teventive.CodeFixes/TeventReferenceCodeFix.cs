using System.Collections.Immutable;
using Compze.Teventive.Analyzers;
using Compze.Teventive.Analyzers._internal;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace Compze.Teventive.CodeFixes;

/// <summary>Writes out the containing types of a shortened tevent interface reference.</summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(TeventReferenceCodeFix))]
public sealed class TeventReferenceCodeFix : CodeFixProvider
{
   //review-naming: TeventReferenceCodeFix, the code fix for a shortened reference to a nested tevent interface.
   const string Title = "Write the tevent interface's whole nesting";

   static readonly SymbolDisplayFormat FullyQualified = SymbolDisplayFormat.FullyQualifiedFormat.AddMiscellaneousOptions(SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier);
   static readonly SymbolDisplayFormat WithoutNamespace = new(typeQualificationStyle: SymbolDisplayTypeQualificationStyle.NameAndContainingTypes,
                                                              genericsOptions: FullyQualified.GenericsOptions,
                                                              miscellaneousOptions: FullyQualified.MiscellaneousOptions);

   /// <inheritdoc/>
   public override ImmutableArray<string> FixableDiagnosticIds { get; } = [TeventReferenceAnalyzer.ShortenedReferenceId];

   /// <inheritdoc/>
   public override FixAllProvider GetFixAllProvider() => FixAllProvider.Create(async (context, document, diagnostics) =>
      await FixAsync(document, diagnostics, context.CancellationToken).ConfigureAwait(false));

   /// <inheritdoc/>
   public override Task RegisterCodeFixesAsync(CodeFixContext context)
   {
      context.RegisterCodeFix(CodeAction.Create(Title, cancellation => FixAsync(context.Document, context.Diagnostics, cancellation),
                                                equivalenceKey: TeventReferenceAnalyzer.ShortenedReferenceId),
                              context.Diagnostics);
      return Task.CompletedTask;
   }

   static async Task<Document> FixAsync(Document document, ImmutableArray<Diagnostic> diagnostics, CancellationToken cancellation)
   {
      var root = (await document.GetSyntaxRootAsync(cancellation).ConfigureAwait(false))!;
      var model = (await document.GetSemanticModelAsync(cancellation).ConfigureAwait(false))!;
      var text = await document.GetTextAsync(cancellation).ConfigureAwait(false);
      var changes = new List<TextChange>();
      foreach(var diagnostic in diagnostics.OrderBy(it => it.Location.SourceSpan.Start).ThenByDescending(it => it.Location.SourceSpan.Length))
      {
         // Replacing an inherited qualifier also replaces any type arguments written inside that qualifier.
         if(changes.Count > 0 && changes[changes.Count - 1].Span.Contains(diagnostic.Location.SourceSpan)) continue;
         var reference = root.FindNode(diagnostic.Location.SourceSpan, findInsideTrivia: true, getInnermostNodeForTie: true);
         if(NestedTypeReference.FindLastName(reference) is not {} name
            || model.GetSymbolInfo(name, cancellation).Symbol is not INamedTypeSymbol type
            || TeventReferenceAnalyzer.GetOutermostContainingInterface(type) is not {} outermost
            || NestedTypeReference.FindMissingNesting(name, type, outermost, model, cancellation) is not {} missing) continue;
         var inExpression = reference is MemberAccessExpressionSyntax || reference.Parent is MemberAccessExpressionSyntax or ArgumentSyntax;
         var spelling = GetTypeSpelling(missing.Type, model, missing.Span.Start, inExpression);
         if(name.IsPartOfStructuredTrivia()) spelling = spelling.Replace('<', '{').Replace('>', '}');
         changes.Add(new TextChange(missing.Span, missing.IsPrefix ? spelling + "." : spelling));
      }
      return document.WithText(text.WithChanges(changes));
   }

   static string GetTypeSpelling(INamedTypeSymbol type, SemanticModel model, int position, bool inExpression)
   {
      var shortSpelling = type.ToDisplayString(WithoutNamespace);
      if(BindsToType(shortSpelling)) return shortSpelling;

      var qualified = type.ToDisplayString(FullyQualified);
      if(BindsToType(qualified)) return qualified;

      var aliases = model.Compilation.GetMetadataReference(type.ContainingAssembly)?.Properties.Aliases ?? [];
      return aliases.Select(alias => alias + qualified.Substring("global".Length)).FirstOrDefault(BindsToType) ?? qualified;

      bool BindsToType(string spelling)
      {
         var bound = inExpression
                        ? model.GetSpeculativeSymbolInfo(position, SyntaxFactory.ParseExpression(spelling), SpeculativeBindingOption.BindAsExpression)
                        : model.GetSpeculativeSymbolInfo(position, SyntaxFactory.ParseTypeName(spelling), SpeculativeBindingOption.BindAsTypeOrNamespace);
         return SymbolEqualityComparer.Default.Equals(type, bound.Symbol);
      }
   }
}
