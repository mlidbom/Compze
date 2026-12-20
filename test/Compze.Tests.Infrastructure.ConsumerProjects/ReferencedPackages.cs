using System.Collections.Immutable;
using System.Reflection;
using Compze.Must;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.Diagnostics;
using Xunit;

namespace Compze.Tests.Infrastructure.ConsumerProjects;

/// <summary>
/// Compze's packages, as a <see cref="ConsumerProject"/> that references them gets them: the assemblies its code compiles against, the<br/>
/// analyzers they give its compiler, which warn of its code, and the code fix they give its IDE, which fixes what they warn of.
/// </summary>
/// <remarks>
/// The analyzers and the code fix are loaded from their <see cref="AnalyzerAssembly"/>s on first use and cached, as a<br/>
/// compiler and an IDE load them once.
/// </remarks>
public sealed class ReferencedPackages
{
   //review-naming: ReferencedPackages, which a ConsumerProject is given; named for what referencing Compze's packages gives a project.

   /// <summary>The id of the warning a compiler gives where an analyzer throws, in place of what the analyzer would have reported.</summary>
   const string AnalyzerExceptionDiagnosticId = "AD0001";

   readonly Lazy<ImmutableArray<DiagnosticAnalyzer>> _analyzers;
   readonly Lazy<IReadOnlyList<CodeFixProvider>> _codeFixes;

   /// <param name="assemblies">The packages' assemblies, which the project's code compiles against, as it does against the runtime's.</param>
   /// <param name="analyzerAssemblies">The assemblies of the packages' analyzers.</param>
   /// <param name="codeFixAssembly">The assembly that exports the packages' code fixes.</param>
   public ReferencedPackages(IEnumerable<Assembly> assemblies, IEnumerable<AnalyzerAssembly> analyzerAssemblies, AnalyzerAssembly codeFixAssembly)
   {
      Assembly[] runtimeAndPackageAssemblies = [typeof(object).Assembly, Assembly.Load("System.Runtime"), ..assemblies];
      MetadataReferences = [..runtimeAndPackageAssemblies.Select(it => MetadataReference.CreateFromFile(it.Location))];
      AnalyzerAssembly[] analyzerAssemblySnapshot = [..analyzerAssemblies];
      _analyzers = new(() => [..analyzerAssemblySnapshot.SelectMany(it => it.LoadAnalyzers())]);
      _codeFixes = new(codeFixAssembly.LoadCodeFixes);
   }

   /// <summary>The assemblies the code of a project that references the packages compiles against: the runtime's and the packages'.</summary>
   internal ImmutableArray<MetadataReference> MetadataReferences { get; }

   ImmutableArray<DiagnosticAnalyzer> Analyzers => _analyzers.Value;

   /// <summary>
   /// Each warning the packages' analyzers give compiling <paramref name="project"/>, in the order of the files and of the code. The<br/>
   /// project must compile with no error, and no analyzer may throw.
   /// </summary>
   internal async Task<IReadOnlyList<Diagnostic>> GetWarningsAsync(Project project)
   {
      var compilation = (await project.GetCompilationAsync(TestContext.Current.CancellationToken))!;
      compilation.GetDiagnostics(TestContext.Current.CancellationToken).GetFormattedErrors().Must().BeEmpty();
      var warnings = await compilation.WithAnalyzers(Analyzers, new AnalyzerOptions([])).GetAnalyzerDiagnosticsAsync(TestContext.Current.CancellationToken);
      warnings.Where(it => it.Id == AnalyzerExceptionDiagnosticId).Select(it => it.ToString()).Must().BeEmpty();
      return [..warnings.OrderBy(it => it.Location.SourceTree?.FilePath, StringComparer.Ordinal).ThenBy(it => it.Location.SourceSpan.Start)];
   }

   /// <summary>Each fix the packages' code fix offers for <paramref name="warning"/> of <paramref name="project"/>, as an IDE offers it.</summary>
   internal async Task<IReadOnlyList<CodeAction>> GetCodeFixesAsync(Diagnostic warning, Project project)
   {
      var fixes = new List<CodeAction>();
      foreach(var provider in _codeFixes.Value.Where(it => it.FixableDiagnosticIds.Contains(warning.Id)))
         await provider.RegisterCodeFixesAsync(new CodeFixContext(GetDocument(warning, project), warning, (fix, _) => fixes.Add(fix), TestContext.Current.CancellationToken));
      return fixes;
   }

   /// <summary>
   /// The packages' code fix applied to every warning of <paramref name="project"/> that it fixes, at once, as an IDE's "fix all in<br/>
   /// project" applies it.
   /// </summary>
   internal async Task<CodeAction> GetFixAllActionAsync(Project project, string? diagnosticId)
   {
      var warnings = await GetWarningsAsync(project);
      var provider = _codeFixes.Value.Single(fix => diagnosticId is null
                                                       ? warnings.Any(it => fix.FixableDiagnosticIds.Contains(it.Id))
                                                       : fix.FixableDiagnosticIds.Contains(diagnosticId));
      var fixableDiagnosticIds = provider.FixableDiagnosticIds;
      var firstFixableWarning = warnings.First(it => fixableDiagnosticIds.Contains(it.Id));
      var fixAll = new FixAllContext(GetDocument(firstFixableWarning, project),
                                     provider,
                                     FixAllScope.Project,
                                     fixableDiagnosticIds[0],
                                     fixableDiagnosticIds,
                                     new AnalyzerDiagnosticProvider(this),
                                     TestContext.Current.CancellationToken);
      return (await provider.GetFixAllProvider()!.GetFixAsync(fixAll))!;
   }

   static Document GetDocument(Diagnostic warning, Project project) => project.GetDocument(warning.Location.SourceTree)!;

   /// <summary>The warnings the packages' analyzers give a project, for their code fix applied to every warning at once.</summary>
   sealed class AnalyzerDiagnosticProvider : FixAllContext.DiagnosticProvider
   {
      readonly ReferencedPackages _packages;

      internal AnalyzerDiagnosticProvider(ReferencedPackages packages) => _packages = packages;

      public override async Task<IEnumerable<Diagnostic>> GetDocumentDiagnosticsAsync(Document document, CancellationToken cancellationToken)
      {
         var file = await document.GetSyntaxTreeAsync(cancellationToken);
         return (await GetAllDiagnosticsAsync(document.Project, cancellationToken)).Where(it => it.Location.SourceTree == file);
      }

      public override Task<IEnumerable<Diagnostic>> GetProjectDiagnosticsAsync(Project project, CancellationToken cancellationToken) =>
         Task.FromResult(Enumerable.Empty<Diagnostic>());

      public override async Task<IEnumerable<Diagnostic>> GetAllDiagnosticsAsync(Project project, CancellationToken cancellationToken) =>
         await _packages.GetWarningsAsync(project);
   }
}
