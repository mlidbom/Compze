using System.Collections.Immutable;
using System.Globalization;
using System.Reflection;
using Compze.Must;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Xunit;

namespace Compze.Tests.Infrastructure.ConsumerProjects;

/// <summary>
/// The compiler of a consumer of Compze's packages, as the consumer's build runs it: with the analyzers the packages give it, and with the<br/>
/// .NET SDK's warnings that tevents break on purpose turned on: CA1040, CA1715, CA1034 and CA1812, which the SDK's default analysis level<br/>
/// leaves off.
/// </summary>
/// <remarks>
/// It compiles code that has no usings of its own, and reports the warnings the packages suppress too. A <see cref="ConsumerProject"/> has files and<br/>
/// code fixes, as in the consumer's IDE. The specifications' csproj imports SdkCodeQualityAnalyzers.targets, which copies the SDK's analyzers<br/>
/// beside them.
/// </remarks>
public sealed class ConsumerCompiler
{
   //refactor: This compiles a consumer's code much as ConsumerProject does. Let ConsumerProject do it for these specifications too: it
   //   lacks the SDK's warnings, and a way to report the suppressed ones.
   /// <summary>The id of the warning a compiler gives where an analyzer throws, in place of what the analyzer would have reported.</summary>
   const string AnalyzerExceptionDiagnosticId = "AD0001";
   static readonly ImmutableArray<string> RelevantSdkWarningIds = ["CA1040", "CA1715", "CA1034", "CA1812"];
   static readonly Lazy<ImmutableArray<DiagnosticAnalyzer>> SdkAnalyzers = new(LoadSdkAnalyzers);

   readonly string _imports;
   readonly ImmutableArray<MetadataReference> _references;
   readonly Lazy<ImmutableArray<DiagnosticAnalyzer>> _packageAnalyzers;
   readonly CSharpCompilationOptions _options;

   /// <param name="imports">The usings each code compiled may count on, each on a line of its own.</param>
   /// <param name="assemblies">The packages' assemblies, which the code compiles against, as it does against the runtime's.</param>
   /// <param name="analyzerAssemblies">The assemblies of the packages' analyzers.</param>
   /// <param name="disabledWarningIds">The packages' warnings that this build leaves out.</param>
   public ConsumerCompiler(string imports, IEnumerable<Assembly> assemblies, IEnumerable<AnalyzerAssembly> analyzerAssemblies, params string[] disabledWarningIds)
   {
      _imports = imports;
      Assembly[] runtimeAndPackageAssemblies = [typeof(object).Assembly, Assembly.Load("System.Runtime"), ..assemblies];
      _references = [..runtimeAndPackageAssemblies.Select(it => MetadataReference.CreateFromFile(it.Location))];
      AnalyzerAssembly[] analyzerAssemblySnapshot = [..analyzerAssemblies];
      _packageAnalyzers = new(() => [..analyzerAssemblySnapshot.SelectMany(LoadAnalyzers)]);
      _options = new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable)
        .WithSpecificDiagnosticOptions([..RelevantSdkWarningIds.Select(it => new KeyValuePair<string, ReportDiagnostic>(it, ReportDiagnostic.Warn)),
                                        ..disabledWarningIds.Select(it => new KeyValuePair<string, ReportDiagnostic>(it, ReportDiagnostic.Suppress))]);
   }

   /// <summary>
   /// Each warning of the packages' analyzers that compiling <paramref name="inAnotherAssembly"/> gives, in an assembly that references the<br/>
   /// assembly compiled from <paramref name="code"/>; or, without <paramref name="inAnotherAssembly"/>, that compiling <paramref name="code"/><br/>
   /// gives. In the order of the code, each as its id and the code it is reported at: <c>CompzeTeventive0001 at IUserTevent.IRegistered</c>.
   /// </summary>
   public async Task<IReadOnlyList<string>> GetPackageWarningsAsync(string code, string? inAnotherAssembly = null, bool referenceBuiltAssembly = false)
   {
      var (source, compilation) = inAnotherAssembly is null
                                     ? Compile("Consumer", code)
                                     : Compile("ConsumersOtherAssembly", inAnotherAssembly, CreateReference(Compile("Consumer", code).Compilation, referenceBuiltAssembly));
      return [..(await GetPackageWarningsAsync(compilation)).Select(it => $"{it.Id} at {GetFlaggedCode(it, source)}")];
   }

   /// <summary>The full message of each warning of the packages' analyzers that compiling <paramref name="code"/> gives, as the consumer's build log and IDE show it.</summary>
   public async Task<IReadOnlyList<string>> GetPackageWarningMessagesAsync(string code) =>
      [..(await GetPackageWarningsAsync(Compile("Consumer", code).Compilation)).Select(it => it.GetMessage(CultureInfo.InvariantCulture))];

   /// <summary>
   /// Each warning of the .NET SDK's CA1040, CA1715, CA1034 and CA1812 that compiling <paramref name="code"/> gives, in the order of the code, and<br/>
   /// of their ids where two are at the same code:<br/>
   /// its id and the code it is reported at, followed by <c>warns</c>, or by <c>is suppressed</c> when an analyzer of the packages<br/>
   /// suppresses it, so that the consumer's build doesn't show it: <c>CA1715 at Renamed is suppressed</c>.
   /// </summary>
   public async Task<IReadOnlyList<string>> GetSdkWarningsAsync(string code)
   {
      var (source, compilation) = Compile("Consumer", code);
      return [..(await GetAnalyzerWarningsAsync(compilation, reportSuppressed: true))
               .Where(it => RelevantSdkWarningIds.Contains(it.Id))
               .Select(it => $"{it.Id} at {GetFlaggedCode(it, source)} {(it.IsSuppressed ? "is suppressed" : "warns")}")];
   }

   async Task<IEnumerable<Diagnostic>> GetPackageWarningsAsync(CSharpCompilation compilation)
   {
      var packageWarningIds = _packageAnalyzers.Value.SelectMany(it => it.SupportedDiagnostics).Select(it => it.Id).ToHashSet(StringComparer.Ordinal);
      return (await GetAnalyzerWarningsAsync(compilation, reportSuppressed: false)).Where(it => packageWarningIds.Contains(it.Id));
   }

   (string Source, CSharpCompilation Compilation) Compile(string assemblyName, string code, params MetadataReference[] otherAssemblies)
   {
      var source = _imports + code;
      var cancellation = TestContext.Current.CancellationToken;
      var compilation = CSharpCompilation.Create(assemblyName,
                                                 [CSharpSyntaxTree.ParseText(source, cancellationToken: cancellation)],
                                                 [.._references, ..otherAssemblies],
                                                 _options);
      compilation.GetDiagnostics(cancellation).GetFormattedErrors().Must().BeEmpty();
      return (source, compilation);
   }

   async Task<IEnumerable<Diagnostic>> GetAnalyzerWarningsAsync(CSharpCompilation compilation, bool reportSuppressed)
   {
      var analyzedCompilation = compilation.WithAnalyzers([..SdkAnalyzers.Value, .._packageAnalyzers.Value],
                                                          new CompilationWithAnalyzersOptions(new AnalyzerOptions([]),
                                                                                              onAnalyzerException: null,
                                                                                              concurrentAnalysis: false,
                                                                                              logAnalyzerExecutionTime: false,
                                                                                              reportSuppressedDiagnostics: reportSuppressed));
      var warnings = await analyzedCompilation.GetAnalyzerDiagnosticsAsync(TestContext.Current.CancellationToken);
      warnings.Where(it => it.Id == AnalyzerExceptionDiagnosticId).Select(it => it.ToString()).Must().BeEmpty();
      return warnings.Where(it => it.Location.IsInSource).OrderBy(it => it.Location.SourceSpan.Start).ThenBy(it => it.Id, StringComparer.Ordinal);
   }

   static MetadataReference CreateReference(CSharpCompilation compilation, bool builtAssembly)
   {
      if(!builtAssembly) return compilation.ToMetadataReference();
      using var image = new MemoryStream();
      compilation.Emit(image, cancellationToken: TestContext.Current.CancellationToken).Success.Must().BeTrue();
      image.Position = 0;
      return MetadataReference.CreateFromStream(image);
   }

   static string GetFlaggedCode(Diagnostic warning, string source) => source.Substring(warning.Location.SourceSpan.Start, warning.Location.SourceSpan.Length);

   static IReadOnlyList<DiagnosticAnalyzer> LoadAnalyzers(AnalyzerAssembly assembly)
   {
      var analyzers = assembly.LoadAnalyzers();
      analyzers.Must().NotBeEmpty();
      return analyzers;
   }

   /// <summary>
   /// The analyzers of the .NET SDK that report CA1040, CA1715, CA1034 and CA1812, from the SDK's code-quality analyzers the build copies beside<br/>
   /// the specifications, loaded as a compiler loads them.
   /// </summary>
   static ImmutableArray<DiagnosticAnalyzer> LoadSdkAnalyzers()
   {
      IReadOnlyList<DiagnosticAnalyzer> analyzers =
         [..Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "SdkCodeQualityAnalyzers"), "*.dll")
                     .SelectMany(it => new AnalyzerAssembly(it).LoadAnalyzers())
                     .Where(it => it.SupportedDiagnostics.Any(diagnostic => RelevantSdkWarningIds.Contains(diagnostic.Id)))];
      analyzers.Must().NotBeEmpty();
      return [..analyzers];
   }
}
