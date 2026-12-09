using System.Collections.Immutable;
using System.Reflection;
using Compze.Abstractions;
using Compze.Must;
using Compze.Tessaging.TessageTypes;
using Compze.Teventive.Taggregates.Tevents;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Xunit;

namespace Compze.Teventive.Specifications.TestInfrastructure;

/// <summary>
/// Code a consumer of Compze.Teventive writes, compiled as the consumer's build compiles it: with the analyzers Compze.Teventive's<br/>
/// package gives its consumers' compilers, and with the .NET SDK's warnings that the structure of a taggregate's tevents breaks on<br/>
/// purpose turned on: CA1715, CA1034 and CA1812.
/// </summary>
/// <remarks>
/// The consumer's code may use Compze.Teventive's types, Tessaging's tessage types and Compze.Abstractions' without imports. A<br/>
/// consumer of two assemblies compiles the first, then the second with a reference to the first, as a build compiles two projects.
/// </remarks>
static class ConsumerBuild
{
   const string WarningsOfTheTeventStructure = "CompzeTeventive";
   static readonly ImmutableArray<string> TheSdksWarningsTheStructureBreaks = ["CA1715", "CA1034", "CA1812"];

   static readonly Lazy<ImmutableArray<DiagnosticAnalyzer>> Analyzers = new(TheSdksWarningsTheStructureBreaksAndThePackagesAnalyzers);

   const string Imports = """
                          using System;
                          using Compze.Abstractions;
                          using Compze.Tessaging.TessageBus;
                          using Compze.Tessaging.TessageTypes;
                          using Compze.Teventive;
                          using Compze.Teventive.Taggregates.BaseClasses;
                          using Compze.Teventive.Taggregates.Tevents;

                          """;

   static readonly ImmutableArray<MetadataReference> CompzeAndTheRuntime =
   [
      ..new[] { typeof(object).Assembly, Assembly.Load("System.Runtime"), typeof(ITaggregateTevent).Assembly, typeof(ITevent).Assembly, typeof(EntityId).Assembly }
       .Select(assembly => MetadataReference.CreateFromFile(assembly.Location))
   ];

   /// <summary>
   /// Each warning of the structure of a taggregate's tevents that compiling <paramref name="code"/> gives, in the order of the code:<br/>
   /// its id, and the code it is reported at, as <c>CompzeTeventive0001 at IUserTevent.IRegistered</c>.
   /// </summary>
   public static Task<IReadOnlyList<string>> TeventStructureWarningsCompiling(string code) => TeventStructureWarningsCompiling(code, inAnotherAssembly: null);

   /// <summary>
   /// Each warning of the structure of a taggregate's tevents that compiling <paramref name="inAnotherAssembly"/> gives, in an assembly<br/>
   /// that references the assembly compiled from <paramref name="code"/>; or, without <paramref name="inAnotherAssembly"/>, that<br/>
   /// compiling <paramref name="code"/> gives. Each as its id, and the code it is reported at: <c>CompzeTeventive0001 at IUserTevent.IRegistered</c>.
   /// </summary>
   public static async Task<IReadOnlyList<string>> TeventStructureWarningsCompiling(string code, string? inAnotherAssembly)
   {
      var (source, compilation) = inAnotherAssembly is null
                                     ? Compiled("Consumer", code)
                                     : Compiled("ConsumersOtherAssembly", inAnotherAssembly, Compiled("Consumer", code).Compilation.ToMetadataReference());
      return [..(await WarningsOf(compilation, reportSuppressed: false))
                .Where(it => it.Id.StartsWith(WarningsOfTheTeventStructure, StringComparison.Ordinal))
                .Select(it => $"{it.Id} at {TheCodeAt(it, source)}")];
   }

   /// <summary>
   /// The full message of each warning of the structure of a taggregate's tevents that compiling <paramref name="code"/> gives, as the<br/>
   /// consumer's build log and IDE show it.
   /// </summary>
   public static async Task<IReadOnlyList<string>> TeventStructureWarningMessagesCompiling(string code) =>
      [..(await WarningsOf(Compiled("Consumer", code).Compilation, reportSuppressed: false))
         .Where(it => it.Id.StartsWith(WarningsOfTheTeventStructure, StringComparison.Ordinal))
         .Select(it => it.GetMessage(System.Globalization.CultureInfo.InvariantCulture))];

   /// <summary>
   /// Each warning of the .NET SDK's CA1715, CA1034 and CA1812 that compiling <paramref name="code"/> gives, in the order of the code, and<br/>
   /// of their ids where two are at the same code:<br/>
   /// its id and the code it is reported at, followed by <c>warns</c>, or by <c>is suppressed</c> when an analyzer of the package<br/>
   /// suppresses it, so that the consumer's build doesn't show it: <c>CA1715 at Renamed is suppressed</c>.
   /// </summary>
   public static async Task<IReadOnlyList<string>> TheSdksWarningsCompiling(string code)
   {
      var (source, compilation) = Compiled("Consumer", code);
      return [..(await WarningsOf(compilation, reportSuppressed: true))
                .Where(it => TheSdksWarningsTheStructureBreaks.Contains(it.Id))
                .Select(it => $"{it.Id} at {TheCodeAt(it, source)} {(it.IsSuppressed ? "is suppressed" : "warns")}")];
   }

   static (string Source, CSharpCompilation Compilation) Compiled(string assemblyName, string code, params MetadataReference[] otherAssemblies)
   {
      var source = Imports + code;
      var cancellation = TestContext.Current.CancellationToken;
      var compilation = CSharpCompilation.Create(
         assemblyName,
         [CSharpSyntaxTree.ParseText(source, cancellationToken: cancellation)],
         [..CompzeAndTheRuntime, ..otherAssemblies],
         new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable)
           .WithSpecificDiagnosticOptions(TheSdksWarningsTheStructureBreaks.Select(it => new KeyValuePair<string, ReportDiagnostic>(it, ReportDiagnostic.Warn))));
      compilation.GetDiagnostics(cancellation).Where(it => it.Severity == DiagnosticSeverity.Error).Select(it => it.ToString()).Must().BeEmpty();
      return (source, compilation);
   }

   static async Task<IEnumerable<Diagnostic>> WarningsOf(CSharpCompilation compilation, bool reportSuppressed)
   {
      var checkedByTheAnalyzers = compilation.WithAnalyzers(Analyzers.Value, new CompilationWithAnalyzersOptions(
                                                               new AnalyzerOptions([]),
                                                               onAnalyzerException: null,
                                                               concurrentAnalysis: false,
                                                               logAnalyzerExecutionTime: false,
                                                               reportSuppressedDiagnostics: reportSuppressed));
      var warnings = await checkedByTheAnalyzers.GetAnalyzerDiagnosticsAsync(TestContext.Current.CancellationToken);
      return warnings.Where(it => it.Location.IsInSource).OrderBy(it => it.Location.SourceSpan.Start).ThenBy(it => it.Id, StringComparer.Ordinal);
   }

   static string TheCodeAt(Diagnostic warning, string source) => source.Substring(warning.Location.SourceSpan.Start, warning.Location.SourceSpan.Length);

   /// <summary>
   /// The analyzers of the .NET SDK that report CA1715, CA1034 and CA1812, from the SDK's code-quality analyzers the build copies beside<br/>
   /// the specifications, and the analyzers of Compze.Teventive's package, from their assembly beside the specifications: each loaded<br/>
   /// as a compiler loads it.
   /// </summary>
   static ImmutableArray<DiagnosticAnalyzer> TheSdksWarningsTheStructureBreaksAndThePackagesAnalyzers()
   {
      var sdkAnalyzers = Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "SdkCodeQualityAnalyzers"), "*.dll")
                                  .SelectMany(AnalyzersIn)
                                  .Where(it => it.SupportedDiagnostics.Any(diagnostic => TheSdksWarningsTheStructureBreaks.Contains(diagnostic.Id)))
                                  .ToList();
      var packagesAnalyzers = AnalyzersIn(Path.Combine(AppContext.BaseDirectory, "Compze.Teventive.Analyzers.dll"));
      sdkAnalyzers.Must().NotBeEmpty();
      packagesAnalyzers.Must().HaveCount(4);
      return [..sdkAnalyzers, ..packagesAnalyzers];
   }

   static IReadOnlyList<DiagnosticAnalyzer> AnalyzersIn(string assembly) =>
      new AnalyzerFileReference(assembly, new LoaderOfThisProcess()).GetAnalyzers(LanguageNames.CSharp);

   /// <summary>Loads an analyzer's assembly into this process, as a compiler host loads one into its own.</summary>
   sealed class LoaderOfThisProcess : IAnalyzerAssemblyLoader
   {
      public void AddDependencyLocation(string fullPath) {}
      public Assembly LoadFromPath(string fullPath) => Assembly.LoadFrom(fullPath);
   }
}
