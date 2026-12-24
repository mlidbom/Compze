using System.Collections.Immutable;
using System.Reflection;
using Compze.Abstractions;
using Compze.Must;
using Compze.Serialization.Testing;
using Compze.Tessaging.TessageBus.AtLeastOnce;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging.Testing;
using Compze.Teventive.Taggregates.Tevents;
using Compze.Tests.Infrastructure.ConsumerProjects;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Xunit;

namespace Compze.Teventive.Specifications.TestInfrastructure;

/// <summary>
/// Code a consumer of Compze.Teventive writes, compiled as the consumer's build compiles it: with the analyzers Compze.Teventive's and<br/>
/// Compze.Tessaging.Abstractions' packages give their consumers' compilers, and with the .NET SDK's warnings that the structure of<br/>
/// tevents breaks on purpose turned on: CA1040, CA1715, CA1034 and CA1812, which the SDK's default analysis level leaves off. The warnings of the<br/>
/// structure of tevents, CompzeTeventive0001 to CompzeTeventive0014, are on by default.
/// </summary>
/// <remarks>
/// The consumer's code may use Compze.Teventive's types, Tessaging's tessage types and Compze.Abstractions' without imports. A<br/>
/// consumer of two assemblies compiles the first, then the second with a reference to the first, as a build compiles two projects.<br/>
/// A consumer of Tessaging alone compiles without Compze.Teventive.
/// </remarks>
static class ConsumerBuild
{
   //refactor: This compiles a consumer's code much as ConsumerProjects.ConsumerProject does. Let ConsumerProject do it for these
   //   specifications too: it lacks the SDK's warnings, and a way to report the suppressed ones.
   const string TeventStructureDiagnosticPrefix = "CompzeTeventive";
   static readonly ImmutableArray<string> RelevantSdkWarningIds = ["CA1040", "CA1715", "CA1034", "CA1812"];
   static readonly ImmutableArray<string> TeventStructureWarningIds = [..Enumerable.Range(1, 14).Select(it => $"{TeventStructureDiagnosticPrefix}{it:D4}")];

   /// <summary>
   /// The warning of a taggregate's tevent interface that no class implements, CompzeTeventive0015, which this build leaves out: the<br/>
   /// specifications of the other warnings declare tevent interfaces with no classes, of the rule each specifies. <see cref="ConsumerProject"/><br/>
   /// gives it, for the specifications of it and of its code fix.
   /// </summary>
   const string MissingTeventClassId = "CompzeTeventive0015";

   static readonly Lazy<ImmutableArray<DiagnosticAnalyzer>> Analyzers = new(LoadSdkAndPackageAnalyzers);

   const string TessagingImports = """
                                   using System;
                                   using Compze.Abstractions;
                                   using Compze.Tessaging.TessageBus;
                                   using Compze.Tessaging.TessageTypes;

                                   """;

   const string TeventiveImports = """
                                   using Compze.Teventive;
                                   using Compze.Teventive.Taggregates.BaseClasses;
                                   using Compze.Teventive.Taggregates.Tevents;

                                   """;

   static readonly ImmutableArray<MetadataReference> TessagingAndRuntimeReferences =
   [
      ..new[] { typeof(object).Assembly, Assembly.Load("System.Runtime"), typeof(ITevent).Assembly, typeof(TommandHandlerResult).Assembly, typeof(EntityId).Assembly, typeof(ISerializationSamples).Assembly, typeof(SerializationSamplesTessagingExtensions).Assembly }
       .Select(assembly => MetadataReference.CreateFromFile(assembly.Location))
   ];

   static readonly MetadataReference CompzeTeventive = MetadataReference.CreateFromFile(typeof(ITaggregateTevent).Assembly.Location);

   /// <summary>
   /// Each warning of the structure of a taggregate's tevents that compiling <paramref name="code"/> gives, in the order of the code:<br/>
   /// its id, and the code it is reported at, as <c>CompzeTeventive0001 at IUserTevent.IRegistered</c>.
   /// </summary>
   public static Task<IReadOnlyList<string>> GetTeventStructureWarningsAsync(string code) => GetTeventStructureWarningsAsync(code, inAnotherAssembly: null);

   /// <summary>
   /// Each warning of the structure of a taggregate's tevents that compiling <paramref name="inAnotherAssembly"/> gives, in an assembly<br/>
   /// that references the assembly compiled from <paramref name="code"/>; or, without <paramref name="inAnotherAssembly"/>, that<br/>
   /// compiling <paramref name="code"/> gives. Each as its id, and the code it is reported at: <c>CompzeTeventive0001 at IUserTevent.IRegistered</c>.
   /// </summary>
   public static async Task<IReadOnlyList<string>> GetTeventStructureWarningsAsync(string code, string? inAnotherAssembly, bool referenceBuiltAssembly = false)
   {
      var (source, compilation) = inAnotherAssembly is null
                                     ? Compile("Consumer", code)
                                     : Compile("ConsumersOtherAssembly", inAnotherAssembly, CreateReference(Compile("Consumer", code).Compilation, referenceBuiltAssembly));
      return [..(await GetAnalyzerWarningsAsync(compilation, reportSuppressed: false))
                .Where(it => it.Id.StartsWith(TeventStructureDiagnosticPrefix, StringComparison.Ordinal))
                .Select(it => $"{it.Id} at {GetDiagnosticSource(it, source)}")];
   }

   static MetadataReference CreateReference(CSharpCompilation compilation, bool builtAssembly)
   {
      if(!builtAssembly) return compilation.ToMetadataReference();
      using var image = new MemoryStream();
      compilation.Emit(image, cancellationToken: TestContext.Current.CancellationToken).Success.Must().BeTrue();
      image.Position = 0;
      return MetadataReference.CreateFromStream(image);
   }

   /// <summary>
   /// As <see cref="GetTeventStructureWarningsAsync(string)"/>, for a consumer that references Tessaging's tessage types and not<br/>
   /// Compze.Teventive, as a project that declares only plain tevents does: <paramref name="code"/> may use no Compze.Teventive type.
   /// </summary>
   public static async Task<IReadOnlyList<string>> GetTeventStructureWarningsWithoutTeventiveAsync(string code)
   {
      var (source, compilation) = Compile("Consumer", code, referencesCompzeTeventive: false);
      return [..(await GetAnalyzerWarningsAsync(compilation, reportSuppressed: false))
                .Where(it => it.Id.StartsWith(TeventStructureDiagnosticPrefix, StringComparison.Ordinal))
                .Select(it => $"{it.Id} at {GetDiagnosticSource(it, source)}")];
   }

   /// <summary>
   /// The full message of each warning of the structure of a taggregate's tevents that compiling <paramref name="code"/> gives, as the<br/>
   /// consumer's build log and IDE show it.
   /// </summary>
   public static async Task<IReadOnlyList<string>> GetTeventStructureWarningMessagesAsync(string code) =>
      [..(await GetAnalyzerWarningsAsync(Compile("Consumer", code).Compilation, reportSuppressed: false))
         .Where(it => it.Id.StartsWith(TeventStructureDiagnosticPrefix, StringComparison.Ordinal))
         .Select(it => it.GetMessage(System.Globalization.CultureInfo.InvariantCulture))];

   /// <summary>
   /// Each warning of the .NET SDK's CA1040, CA1715, CA1034 and CA1812 that compiling <paramref name="code"/> gives, in the order of the code, and<br/>
   /// of their ids where two are at the same code:<br/>
   /// its id and the code it is reported at, followed by <c>warns</c>, or by <c>is suppressed</c> when an analyzer of the package<br/>
   /// suppresses it, so that the consumer's build doesn't show it: <c>CA1715 at Renamed is suppressed</c>.
   /// </summary>
   public static Task<IReadOnlyList<string>> GetSdkWarningsAsync(string code) => GetCompilationSdkWarningsAsync(Compile("Consumer", code));

   /// <summary>
   /// As <see cref="GetSdkWarningsAsync"/>, for a consumer that references Tessaging's tessage types and not Compze.Teventive, as a<br/>
   /// project that declares only plain tevents does: <paramref name="code"/> may use no Compze.Teventive type.
   /// </summary>
   public static Task<IReadOnlyList<string>> GetSdkWarningsWithoutTeventiveAsync(string code) =>
      GetCompilationSdkWarningsAsync(Compile("Consumer", code, referencesCompzeTeventive: false));

   static async Task<IReadOnlyList<string>> GetCompilationSdkWarningsAsync((string Source, CSharpCompilation Compilation) consumer) =>
      [..(await GetAnalyzerWarningsAsync(consumer.Compilation, reportSuppressed: true))
         .Where(it => RelevantSdkWarningIds.Contains(it.Id))
         .Select(it => $"{it.Id} at {GetDiagnosticSource(it, consumer.Source)} {(it.IsSuppressed ? "is suppressed" : "warns")}")];

   static (string Source, CSharpCompilation Compilation) Compile(string assemblyName, string code, params MetadataReference[] otherAssemblies) =>
      Compile(assemblyName, code, referencesCompzeTeventive: true, otherAssemblies);

   static (string Source, CSharpCompilation Compilation) Compile(string assemblyName, string code, bool referencesCompzeTeventive, params MetadataReference[] otherAssemblies)
   {
      var source = TessagingImports + (referencesCompzeTeventive ? TeventiveImports : "") + code;
      var cancellation = TestContext.Current.CancellationToken;
      var compilation = CSharpCompilation.Create(
         assemblyName,
         [CSharpSyntaxTree.ParseText(source, cancellationToken: cancellation)],
         [..TessagingAndRuntimeReferences, ..(referencesCompzeTeventive ? [CompzeTeventive] : Array.Empty<MetadataReference>()), ..otherAssemblies],
         new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable)
           .WithSpecificDiagnosticOptions(RelevantSdkWarningIds.Concat(TeventStructureWarningIds).Select(it => new KeyValuePair<string, ReportDiagnostic>(it, ReportDiagnostic.Warn))
                                                                           .Append(new KeyValuePair<string, ReportDiagnostic>(MissingTeventClassId, ReportDiagnostic.Suppress))));
      compilation.GetDiagnostics(cancellation).GetFormattedErrors().Must().BeEmpty();
      return (source, compilation);
   }

   static async Task<IEnumerable<Diagnostic>> GetAnalyzerWarningsAsync(CSharpCompilation compilation, bool reportSuppressed)
   {
      var analyzedCompilation = compilation.WithAnalyzers(Analyzers.Value, new CompilationWithAnalyzersOptions(
                                                               new AnalyzerOptions([]),
                                                               onAnalyzerException: null,
                                                               concurrentAnalysis: false,
                                                               logAnalyzerExecutionTime: false,
                                                               reportSuppressedDiagnostics: reportSuppressed));
      var warnings = await analyzedCompilation.GetAnalyzerDiagnosticsAsync(TestContext.Current.CancellationToken);
      return warnings.Where(it => it.Location.IsInSource).OrderBy(it => it.Location.SourceSpan.Start).ThenBy(it => it.Id, StringComparer.Ordinal);
   }

   static string GetDiagnosticSource(Diagnostic warning, string source) => source.Substring(warning.Location.SourceSpan.Start, warning.Location.SourceSpan.Length);

   /// <summary>
   /// The analyzers of the .NET SDK that report CA1040, CA1715, CA1034 and CA1812, from the SDK's code-quality analyzers the build copies beside<br/>
   /// the specifications, and the analyzers of Compze.Teventive's and Compze.Tessaging.Abstractions' packages, from their assemblies<br/>
   /// beside the specifications: each loaded as a compiler loads it.
   /// </summary>
   static ImmutableArray<DiagnosticAnalyzer> LoadSdkAndPackageAnalyzers()
   {
      var sdkAnalyzers = Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "SdkCodeQualityAnalyzers"), "*.dll")
                                  .SelectMany(it => new AnalyzerAssembly(it).LoadAnalyzers())
                                  .Where(it => it.SupportedDiagnostics.Any(diagnostic => RelevantSdkWarningIds.Contains(diagnostic.Id)))
                                  .ToList();
      var teventiveAnalyzers = AnalyzerAssembly.FromTestOutput("Compze.Teventive.Analyzers.dll").LoadAnalyzers();
      var compzeTessagingAbstractionsAnalyzers = AnalyzerAssembly.FromTestOutput("Compze.Tessaging.Abstractions.Analyzers.dll").LoadAnalyzers();
      sdkAnalyzers.Must().NotBeEmpty();
      teventiveAnalyzers.Must().HaveCount(8);
      compzeTessagingAbstractionsAnalyzers.Must().HaveCount(2);
      return [..sdkAnalyzers, ..teventiveAnalyzers, ..compzeTessagingAbstractionsAnalyzers];
   }

}
