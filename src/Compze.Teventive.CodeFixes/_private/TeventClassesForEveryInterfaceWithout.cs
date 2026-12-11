using Compze.Teventive.Analyzers;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;

namespace Compze.Teventive.CodeFixes._private;

/// <summary>
/// The code fix applied to every warning of a tevent interface that no class implements, in a document, a project or the solution:<br/>
/// the class of each added in turn, each to the solution the one before left, as one may be nested in a class another added.
/// </summary>
sealed class TeventClassesForEveryInterfaceWithout : FixAllProvider
{
   /// <inheritdoc/>
   public override IEnumerable<FixAllScope> GetSupportedFixAllScopes() => [FixAllScope.Document, FixAllScope.Project, FixAllScope.Solution];

   /// <inheritdoc/>
   public override Task<CodeAction?> GetFixAsync(FixAllContext fixAllContext) =>
      Task.FromResult<CodeAction?>(CodeAction.Create("Add the tevent class of every tevent interface that has none",
                                                     cancellation => AddTheClassOfEveryInterfaceWithoutAsync(fixAllContext, cancellation),
                                                     equivalenceKey: TeventClassCoverageAnalyzer.HasNoTeventClassId));

   static async Task<Solution> AddTheClassOfEveryInterfaceWithoutAsync(FixAllContext context, CancellationToken cancellation)
   {
      var solution = context.Solution;
      foreach(var project in context.Scope == FixAllScope.Solution ? context.Solution.Projects : [context.Project])
      {
         var diagnostics = context is { Scope: FixAllScope.Document, Document: {} document }
                              ? await context.GetDocumentDiagnosticsAsync(document).ConfigureAwait(false)
                              : await context.GetAllDiagnosticsAsync(project).ConfigureAwait(false);
         if(diagnostics.IsEmpty) continue;
         solution = await TheTeventClassesToAdd.AddToAsync(solution.GetProject(project.Id)!, diagnostics, cancellation).ConfigureAwait(false);
      }
      return solution;
   }
}
