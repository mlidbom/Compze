using System.Collections.Immutable;
using System.Reflection;
using Compze.Abstractions;
using Compze.Must;
using Compze.Tessaging.TessageBus.AtLeastOnce;
using Compze.Tessaging.TessageTypes;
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
/// tevents breaks on purpose turned on: CA1715, CA1034 and CA1812, which the SDK's default analysis level leaves off. The warnings of the<br/>
/// structure of tevents, CompzeTeventive0001 to CompzeTeventive0014, are on by default.
/// </summary>
/// <remarks>
/// The consumer's code may use Compze.Teventive's types, Tessaging's tessage types and Compze.Abstractions' without imports. A<br/>
/// consumer of two assemblies compiles the first, then the second with a reference to the first, as a build compiles two projects.<br/>
/// A consumer of Tessaging alone compiles without Compze.Teventive.
/// </remarks>
static class ConsumerBuild
{
   const string WarningsOfTheTeventStructure = "CompzeTeventive";
   static readonly ImmutableArray<string> TheSdksWarningsTheStructureBreaks = ["CA1715", "CA1034", "CA1812"];
   static readonly ImmutableArray<string> TheTeventStructureWarnings = [..Enumerable.Range(1, 14).Select(it => $"{WarningsOfTheTeventStructure}{it:D4}")];

   /// <summary>
   /// The warning of a taggregate's tevent interface that no class implements, CompzeTeventive0015, which this build leaves out: the<br/>
   /// specifications of the other warnings declare tevent interfaces with no classes, of the rule each specifies. <see cref="ConsumerProject"/><br/>
   /// gives it, for the specifications of it and of its code fix.
   /// </summary>
   const string TheWarningOfATeventInterfaceNoClassImplements = "CompzeTeventive0015";

   static readonly Lazy<ImmutableArray<DiagnosticAnalyzer>> Analyzers = new(TheSdksWarningsTheStructureBreaksAndThePackagesAnalyzers);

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

   static readonly ImmutableArray<MetadataReference> TessagingAndTheRuntime =
   [
      ..new[] { typeof(object).Assembly, Assembly.Load("System.Runtime"), typeof(ITevent).Assembly, typeof(TommandHandlerResult).Assembly, typeof(EntityId).Assembly }
       .Select(assembly => MetadataReference.CreateFromFile(assembly.Location))
   ];

   static readonly MetadataReference CompzeTeventive = MetadataReference.CreateFromFile(typeof(ITaggregateTevent).Assembly.Location);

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
   public static async Task<IReadOnlyList<string>> TeventStructureWarningsCompiling(string code, string? inAnotherAssembly, bool referenceBuiltAssembly = false)
   {
      var (source, compilation) = inAnotherAssembly is null
                                     ? Compiled("Consumer", code)
                                     : Compiled("ConsumersOtherAssembly", inAnotherAssembly, ReferenceTo(Compiled("Consumer", code).Compilation, referenceBuiltAssembly));
      return [..(await WarningsOf(compilation, reportSuppressed: false))
                .Where(it => it.Id.StartsWith(WarningsOfTheTeventStructure, StringComparison.Ordinal))
                .Select(it => $"{it.Id} at {TheCodeAt(it, source)}")];
   }

   static MetadataReference ReferenceTo(CSharpCompilation compilation, bool builtAssembly)
   {
      if(!builtAssembly) return compilation.ToMetadataReference();
      using var image = new MemoryStream();
      compilation.Emit(image, cancellationToken: TestContext.Current.CancellationToken).Success.Must().BeTrue();
      image.Position = 0;
      return MetadataReference.CreateFromStream(image);
   }

   /// <summary>
   /// As <see cref="TeventStructureWarningsCompiling(string)"/>, for a consumer that references Tessaging's tessage types and not<br/>
   /// Compze.Teventive, as a project that declares only plain tevents does: <paramref name="code"/> may use no Compze.Teventive type.
   /// </summary>
   public static async Task<IReadOnlyList<string>> TeventStructureWarningsCompilingWithoutCompzeTeventive(string code)
   {
      var (source, compilation) = Compiled("Consumer", code, referencesCompzeTeventive: false);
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
   public static Task<IReadOnlyList<string>> TheSdksWarningsCompiling(string code) => TheSdksWarningsOf(Compiled("Consumer", code));

   /// <summary>
   /// As <see cref="TheSdksWarningsCompiling"/>, for a consumer that references Tessaging's tessage types and not Compze.Teventive, as a<br/>
   /// project that declares only plain tevents does: <paramref name="code"/> may use no Compze.Teventive type.
   /// </summary>
   public static Task<IReadOnlyList<string>> TheSdksWarningsCompilingWithoutCompzeTeventive(string code) =>
      TheSdksWarningsOf(Compiled("Consumer", code, referencesCompzeTeventive: false));

   static async Task<IReadOnlyList<string>> TheSdksWarningsOf((string Source, CSharpCompilation Compilation) consumer) =>
      [..(await WarningsOf(consumer.Compilation, reportSuppressed: true))
         .Where(it => TheSdksWarningsTheStructureBreaks.Contains(it.Id))
         .Select(it => $"{it.Id} at {TheCodeAt(it, consumer.Source)} {(it.IsSuppressed ? "is suppressed" : "warns")}")];

   static (string Source, CSharpCompilation Compilation) Compiled(string assemblyName, string code, params MetadataReference[] otherAssemblies) =>
      Compiled(assemblyName, code, referencesCompzeTeventive: true, otherAssemblies);

   static (string Source, CSharpCompilation Compilation) Compiled(string assemblyName, string code, bool referencesCompzeTeventive, params MetadataReference[] otherAssemblies)
   {
      var source = TessagingImports + (referencesCompzeTeventive ? TeventiveImports : "") + code;
      var cancellation = TestContext.Current.CancellationToken;
      var compilation = CSharpCompilation.Create(
         assemblyName,
         [CSharpSyntaxTree.ParseText(source, cancellationToken: cancellation)],
         [..TessagingAndTheRuntime, ..(referencesCompzeTeventive ? [CompzeTeventive] : Array.Empty<MetadataReference>()), ..otherAssemblies],
         new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable)
           .WithSpecificDiagnosticOptions(TheSdksWarningsTheStructureBreaks.Concat(TheTeventStructureWarnings).Select(it => new KeyValuePair<string, ReportDiagnostic>(it, ReportDiagnostic.Warn))
                                                                           .Append(new KeyValuePair<string, ReportDiagnostic>(TheWarningOfATeventInterfaceNoClassImplements, ReportDiagnostic.Suppress))));
      compilation.GetDiagnostics(cancellation).ErrorsAsTheCompilerWritesThem().Must().BeEmpty();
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
   /// the specifications, and the analyzers of Compze.Teventive's and Compze.Tessaging.Abstractions' packages, from their assemblies<br/>
   /// beside the specifications: each loaded as a compiler loads it.
   /// </summary>
   static ImmutableArray<DiagnosticAnalyzer> TheSdksWarningsTheStructureBreaksAndThePackagesAnalyzers()
   {
      var sdkAnalyzers = Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "SdkCodeQualityAnalyzers"), "*.dll")
                                  .SelectMany(it => new AnalyzerAssembly(it).Analyzers())
                                  .Where(it => it.SupportedDiagnostics.Any(diagnostic => TheSdksWarningsTheStructureBreaks.Contains(diagnostic.Id)))
                                  .ToList();
      var compzeTeventivesAnalyzers = AnalyzerAssembly.BesideTheSpecifications("Compze.Teventive.Analyzers.dll").Analyzers();
      var compzeTessagingAbstractionsAnalyzers = AnalyzerAssembly.BesideTheSpecifications("Compze.Tessaging.Abstractions.Analyzers.dll").Analyzers();
      sdkAnalyzers.Must().NotBeEmpty();
      compzeTeventivesAnalyzers.Must().HaveCount(7);
      compzeTessagingAbstractionsAnalyzers.Must().HaveCount(2);
      return [..sdkAnalyzers, ..compzeTeventivesAnalyzers, ..compzeTessagingAbstractionsAnalyzers];
   }

}
