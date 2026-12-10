using System.Collections.Immutable;
using Compze.Teventive.Analyzers;
using Compze.Teventive.CodeFixes._private;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;

namespace Compze.Teventive.CodeFixes;

/// <summary>
/// Fixes Compze.Teventive's warning of a taggregate's tevent interface that no class implements: adds its tevent class, which declares<br/>
/// it and derives from the tevent class of the interface it is nested in, with a constructor parameter and a get-only property for each<br/>
/// property of the interface; and, where the interfaces it is nested in have no tevent class of their own either, theirs, abstract.<br/>
/// Fixing every such warning at once adds the class of each.
/// </summary>
/// <remarks>
/// It only adds: the classes go before the brace that ends the tevent class they are nested in, or, where the taggregate has no<br/>
/// tevent classes yet, into a new file beside its tevent interfaces. No existing code changes, and it never writes a type id.
/// </remarks>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(TeventClassCodeFix))]
public sealed class TeventClassCodeFix : CodeFixProvider
{
   /// <inheritdoc/>
   public override ImmutableArray<string> FixableDiagnosticIds { get; } = [TeventClassCoverageAnalyzer.HasNoTeventClassId];

   /// <inheritdoc/>
   public override FixAllProvider GetFixAllProvider() => new TeventClassesForEveryInterfaceWithout();

   /// <inheritdoc/>
   public override async Task RegisterCodeFixesAsync(CodeFixContext context)
   {
      foreach(var diagnostic in context.Diagnostics)
      {
         if(await TheTeventClassesToAdd.ForAsync(context.Document.Project, diagnostic, context.CancellationToken).ConfigureAwait(false) is not {} classes) continue;
         context.RegisterCodeFix(CodeAction.Create($"Add the tevent class '{classes.TheClassOfTheInterface}'",
                                                   cancellation => TheTeventClassesToAdd.AddToAsync(context.Document.Project, [diagnostic], cancellation),
                                                   equivalenceKey: TeventClassCoverageAnalyzer.HasNoTeventClassId),
                                 diagnostic);
      }
   }
}
