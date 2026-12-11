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
/// The analyzers and the code fix are loaded from their assemblies beside the specifications, each <see cref="AnalyzerAssembly"/> once,<br/>
/// as a compiler and an IDE load them.
/// </remarks>
public sealed class ReferencedPackages
{
   //review-naming: ReferencedPackages, which a ConsumerProject is given; named for what referencing Compze's packages gives a project.

   /// <summary>The id of the warning a compiler gives where an analyzer throws, in place of what the analyzer would have reported.</summary>
   const string AnAnalyzerThrew = "AD0001";

   readonly Lazy<ImmutableArray<DiagnosticAnalyzer>> _analyzers;
   readonly Lazy<CodeFixProvider> _codeFix;

   /// <param name="assemblies">The packages' assemblies, which the project's code compiles against, as it does against the runtime's.</param>
   /// <param name="analyzerAssemblies">The file name of each assembly of the packages' analyzers, such as <c>Compze.Teventive.Analyzers.dll</c>.</param>
   /// <param name="codeFixAssembly">The file name of the assembly of the packages' code fix, which exports one.</param>
   public ReferencedPackages(IEnumerable<Assembly> assemblies, IEnumerable<string> analyzerAssemblies, string codeFixAssembly)
   {
      Assembly[] theRuntimesAndThePackages = [typeof(object).Assembly, Assembly.Load("System.Runtime"), ..assemblies];
      TheAssembliesItCompilesAgainst = [..theRuntimesAndThePackages.Select(it => MetadataReference.CreateFromFile(it.Location))];
      var theAnalyzersAssemblies = analyzerAssemblies.Select(AnalyzerAssembly.BesideTheSpecifications).ToList();
      _analyzers = new(() => [..theAnalyzersAssemblies.SelectMany(it => it.Analyzers())]);
      _codeFix = new(() => AnalyzerAssembly.BesideTheSpecifications(codeFixAssembly).TheCodeFix());
   }

   /// <summary>The assemblies the code of a project that references the packages compiles against: the runtime's and the packages'.</summary>
   internal ImmutableArray<MetadataReference> TheAssembliesItCompilesAgainst { get; }

   CodeFixProvider TheCodeFix => _codeFix.Value;

   /// <summary>
   /// Each warning the packages' analyzers give compiling <paramref name="project"/>, in the order of the files and of the code. The<br/>
   /// project must compile with no error, and no analyzer may throw.
   /// </summary>
   internal async Task<IReadOnlyList<Diagnostic>> TheWarningsIn(Project project)
   {
      var compilation = (await project.GetCompilationAsync(TestContext.Current.CancellationToken))!;
      compilation.GetDiagnostics(TestContext.Current.CancellationToken).Where(it => it.Severity == DiagnosticSeverity.Error).Select(it => it.ToString()).Must().BeEmpty();
      var warnings = await compilation.WithAnalyzers(_analyzers.Value, new AnalyzerOptions([])).GetAnalyzerDiagnosticsAsync(TestContext.Current.CancellationToken);
      warnings.Where(it => it.Id == AnAnalyzerThrew).Select(it => it.ToString()).Must().BeEmpty();
      return [..warnings.OrderBy(it => it.Location.SourceTree?.FilePath, StringComparer.Ordinal).ThenBy(it => it.Location.SourceSpan.Start)];
   }

   /// <summary>Each fix the packages' code fix offers for <paramref name="warning"/> of <paramref name="project"/>, as an IDE offers it.</summary>
   internal async Task<IReadOnlyList<CodeAction>> TheFixesOf(Diagnostic warning, Project project)
   {
      var fixes = new List<CodeAction>();
      await TheCodeFix.RegisterCodeFixesAsync(new CodeFixContext(TheFileOf(warning, project), warning, (fix, _) => fixes.Add(fix), TestContext.Current.CancellationToken));
      return fixes;
   }

   /// <summary>
   /// The packages' code fix applied to every warning of <paramref name="project"/> that it fixes, at once, as an IDE's "fix all in<br/>
   /// project" applies it.
   /// </summary>
   internal async Task<CodeAction> TheFixOfEveryWarningIn(Project project)
   {
      var theWarningsItFixes = TheCodeFix.FixableDiagnosticIds;
      var aWarningItFixes = (await TheWarningsIn(project)).First(it => theWarningsItFixes.Contains(it.Id));
      var fixAll = new FixAllContext(TheFileOf(aWarningItFixes, project),
                                     TheCodeFix,
                                     FixAllScope.Project,
                                     theWarningsItFixes[0],
                                     theWarningsItFixes,
                                     new TheWarningsOfTheAnalyzers(this),
                                     TestContext.Current.CancellationToken);
      return (await TheCodeFix.GetFixAllProvider()!.GetFixAsync(fixAll))!;
   }

   static Document TheFileOf(Diagnostic warning, Project project) => project.GetDocument(warning.Location.SourceTree)!;

   /// <summary>The warnings the packages' analyzers give a project, for their code fix applied to every warning at once.</summary>
   sealed class TheWarningsOfTheAnalyzers : FixAllContext.DiagnosticProvider
   {
      readonly ReferencedPackages _packages;

      internal TheWarningsOfTheAnalyzers(ReferencedPackages packages) => _packages = packages;

      public override async Task<IEnumerable<Diagnostic>> GetDocumentDiagnosticsAsync(Document document, CancellationToken cancellationToken)
      {
         var file = await document.GetSyntaxTreeAsync(cancellationToken);
         return (await GetAllDiagnosticsAsync(document.Project, cancellationToken)).Where(it => it.Location.SourceTree == file);
      }

      public override Task<IEnumerable<Diagnostic>> GetProjectDiagnosticsAsync(Project project, CancellationToken cancellationToken) =>
         Task.FromResult(Enumerable.Empty<Diagnostic>());

      public override async Task<IEnumerable<Diagnostic>> GetAllDiagnosticsAsync(Project project, CancellationToken cancellationToken) =>
         await _packages.TheWarningsIn(project);
   }
}
