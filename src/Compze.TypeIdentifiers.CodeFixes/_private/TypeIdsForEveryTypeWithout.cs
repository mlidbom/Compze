using Compze.TypeIdentifiers.Analyzers;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;

namespace Compze.TypeIdentifiers.CodeFixes._private;

/// <summary>
/// The code fix applied to every warning of a type that has no type id, in a document, a project or the solution: each project's<br/>
/// types mapped in one change to its assembly's type mapper.
/// </summary>
/// <remarks>
/// Not Roslyn's batch fixer, which applies each warning's fix to the document it is reported in, and merges their changes: these<br/>
/// warnings are in the files of the types, and each fix changes the one file of the mapper, at the same place.
/// </remarks>
sealed class TypeIdsForEveryTypeWithout : FixAllProvider
{
   /// <inheritdoc/>
   public override IEnumerable<FixAllScope> GetSupportedFixAllScopes() => [FixAllScope.Document, FixAllScope.Project, FixAllScope.Solution];

   /// <inheritdoc/>
   public override Task<CodeAction?> GetFixAsync(FixAllContext fixAllContext) =>
      Task.FromResult<CodeAction?>(CodeAction.Create("Map every type that has no type id to a new type id",
                                                     cancellation => MapEveryTypeWithoutAsync(fixAllContext, cancellation),
                                                     equivalenceKey: TypeIdAnalyzer.HasNoTypeIdId));

   static async Task<Solution> MapEveryTypeWithoutAsync(FixAllContext context, CancellationToken cancellation)
   {
      var solution = context.Solution;
      foreach(var project in context.Scope == FixAllScope.Solution ? context.Solution.Projects : [context.Project])
      {
         var diagnostics = context is { Scope: FixAllScope.Document, Document: {} document }
                              ? await context.GetDocumentDiagnosticsAsync(document).ConfigureAwait(false)
                              : await context.GetAllDiagnosticsAsync(project).ConfigureAwait(false);
         if(diagnostics.IsEmpty) continue;
         solution = await TheMapperToAddTo.AddMappingsToAsync(solution.GetProject(project.Id)!, diagnostics, cancellation).ConfigureAwait(false);
      }
      return solution;
   }
}
