using System.Collections.Immutable;
using System.Reflection;
using Compze.Must;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.Diagnostics;
using Xunit;

namespace Compze.Tests.Infrastructure.ConsumerProjects;

/// <summary>
/// Compze's packages, as a <see cref="ConsumerProject"/> that references them gets them: the assemblies its code compiles against, the<br/>
/// analyzers they give its compiler and the code fix they give its IDE.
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

   /// <summary>The code fix the packages give a consumer's IDE.</summary>
   internal CodeFixProvider TheCodeFix => _codeFix.Value;

   /// <summary>
   /// Each warning the packages' analyzers give compiling <paramref name="compilation"/>, in the order of the files and of the code. The<br/>
   /// compilation must give no error, and no analyzer may throw.
   /// </summary>
   internal async Task<IReadOnlyList<Diagnostic>> TheWarningsCompiling(Compilation compilation)
   {
      compilation.GetDiagnostics(TestContext.Current.CancellationToken).Where(it => it.Severity == DiagnosticSeverity.Error).Select(it => it.ToString()).Must().BeEmpty();
      var warnings = await compilation.WithAnalyzers(_analyzers.Value, new AnalyzerOptions([])).GetAnalyzerDiagnosticsAsync(TestContext.Current.CancellationToken);
      warnings.Where(it => it.Id == AnAnalyzerThrew).Select(it => it.ToString()).Must().BeEmpty();
      return [..warnings.OrderBy(it => it.Location.SourceTree?.FilePath, StringComparer.Ordinal).ThenBy(it => it.Location.SourceSpan.Start)];
   }
}
