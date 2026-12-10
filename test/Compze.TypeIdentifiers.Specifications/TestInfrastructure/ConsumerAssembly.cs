using System.Collections.Immutable;
using System.Globalization;
using System.Reflection;
using System.Runtime.Loader;
using System.Text.Json.Serialization;
using Compze.Must;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;
using Xunit;

namespace Compze.TypeIdentifiers.Specifications.TestInfrastructure;

/// <summary>
/// An assembly a consumer of Compze.TypeIdentifiers writes, compiled as the consumer's build compiles it and fixed as the consumer's<br/>
/// IDE fixes it: with the analyzer and the code fix that Compze.TypeIdentifiers' package gives them, CompzeTypeIdentifiers0001 and<br/>
/// CompzeTypeIdentifiers0002 among its warnings.
/// </summary>
/// <remarks>
/// Its type mapper is in a file of its own, <see cref="TheMappersFile"/>, its other types in another; code in a file named as<br/>
/// generated, <c>Generated.g.cs</c>, is code a source generator made. It may reference another assembly a consumer writes.
/// </remarks>
sealed class ConsumerAssembly
{
   const string TheMappersFile = "TypeIds.cs";
   const string WarningsOfTypeIds = "CompzeTypeIdentifiers";
   static readonly string[] TheWarningsTheCodeFixFixes = ["CompzeTypeIdentifiers0001"];

   static readonly Lazy<DiagnosticAnalyzer> TheAnalyzer = new(TheAnalyzerOfThePackage);
   static readonly Lazy<CodeFixProvider> TheCodeFix = new(TheCodeFixOfThePackage);

   static readonly ImmutableArray<MetadataReference> TypeIdentifiersAndTheRuntime =
   [
      ..new[] { typeof(object).Assembly, Assembly.Load("System.Runtime"), typeof(JsonConverter).Assembly, typeof(ITypeMap).Assembly }
       .Select(assembly => MetadataReference.CreateFromFile(assembly.Location))
   ];

   /// <summary>
   /// The workspace each assembly's project is in, as an IDE has one: each starts from its empty solution, and adds its project to a<br/>
   /// solution of its own, so that none changes it or sees another's.
   /// </summary>
   static readonly AdhocWorkspace AnIde = new();

   readonly Project _project;

   ConsumerAssembly(Project project) => _project = project;

   /// <summary>
   /// The assembly of <paramref name="mapper"/>, the file of its type mapper, and <paramref name="types"/>, the file of its other types;<br/>
   /// with <paramref name="generated"/>, a file a source generator made; referencing <paramref name="otherAssembly"/>, compiled from its code.
   /// </summary>
   internal static ConsumerAssembly With(string mapper, string types, string? generated = null, string? otherAssembly = null)
   {
      var otherAssemblys = otherAssembly is null ? [] : new[] { TheCompiled("ConsumersOtherAssembly", otherAssembly) };
      var projectId = ProjectId.CreateNewId();
      var project = AnIde.CurrentSolution.AddProject(ProjectInfo.Create(projectId,
                                                            VersionStamp.Create(),
                                                            "Consumer",
                                                            "Consumer",
                                                            LanguageNames.CSharp,
                                                            compilationOptions: new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable),
                                                            parseOptions: new CSharpParseOptions(LanguageVersion.Latest),
                                                            metadataReferences: [..TypeIdentifiersAndTheRuntime, ..otherAssemblys]))
                         .GetProject(projectId)!;
      project = project.AddDocument(TheMappersFile, SourceText.From(mapper), filePath: TheMappersFile).Project;
      project = project.AddDocument("Types.cs", SourceText.From(types), filePath: "Types.cs").Project;
      if(generated is not null) project = project.AddDocument("Generated.g.cs", SourceText.From(generated), filePath: "Generated.g.cs").Project;
      return new ConsumerAssembly(project);
   }

   /// <summary>The text of the file of the type mapper.</summary>
   internal async Task<string> TheMapper() =>
      (await _project.Documents.Single(it => it.Name == TheMappersFile).GetTextAsync(TestContext.Current.CancellationToken)).ToString();

   /// <summary>Each error compiling the assembly gives, as the compiler writes it.</summary>
   internal async Task<IReadOnlyList<string>> Errors() =>
      [..(await TheCompilation()).GetDiagnostics(TestContext.Current.CancellationToken).Where(it => it.Severity == DiagnosticSeverity.Error).Select(it => it.ToString())];

   /// <summary>
   /// Each warning of type ids that compiling the assembly gives, in the order of the files and of the code: its id, and the code it is<br/>
   /// reported at, as <c>CompzeTypeIdentifiers0001 at Renamed</c>.
   /// </summary>
   internal async Task<IReadOnlyList<string>> Warnings() =>
      [..(await TheWarnings()).Select(it => $"{it.Id} at {TheCodeAt(it)}")];

   /// <summary>The full message of each warning of type ids that compiling the assembly gives, as the consumer's build log and IDE show it.</summary>
   internal async Task<IReadOnlyList<string>> WarningMessages() =>
      [..(await TheWarnings()).Select(it => it.GetMessage(CultureInfo.InvariantCulture))];

   /// <summary>The title of each code fix the IDE offers for the warning at <paramref name="codeAtTheWarning"/>.</summary>
   internal async Task<IReadOnlyList<string>> TheFixesOfferedFor(string codeAtTheWarning) =>
      [..(await TheFixesOf(await TheWarningAt(codeAtTheWarning))).Select(it => it.Title)];

   /// <summary>The assembly once the code fix the IDE offers for the warning at <paramref name="codeAtTheWarning"/> is applied.</summary>
   internal async Task<ConsumerAssembly> AfterTheFixOf(string codeAtTheWarning) =>
      await AfterApplying((await TheFixesOf(await TheWarningAt(codeAtTheWarning))).Single());

   /// <summary>The assembly once the code fix is applied to every warning of the assembly at once, as the IDE's "fix all in project" does.</summary>
   internal async Task<ConsumerAssembly> AfterFixingEveryWarning()
   {
      var warning = (await TheWarnings()).First(it => TheWarningsTheCodeFixFixes.Contains(it.Id));
      var fixAll = new FixAllContext(DocumentOf(warning),
                                     TheCodeFix.Value,
                                     FixAllScope.Project,
                                     TheWarningsTheCodeFixFixes[0],
                                     TheWarningsTheCodeFixFixes,
                                     new TheAnalyzersWarnings(),
                                     TestContext.Current.CancellationToken);
      return await AfterApplying((await TheCodeFix.Value.GetFixAllProvider()!.GetFixAsync(fixAll))!);
   }

   /// <summary>
   /// The assembly, compiled and loaded into a load context of its own, which can be unloaded, as a program that uses it loads it.<br/>
   /// Compze.TypeIdentifiers is loaded from this process's.
   /// </summary>
   internal async Task<Assembly> Loaded()
   {
      using var image = new MemoryStream();
      var emitted = (await TheCompilation()).Emit(image, cancellationToken: TestContext.Current.CancellationToken);
      emitted.Diagnostics.Where(it => it.Severity == DiagnosticSeverity.Error).Select(it => it.ToString()).Must().BeEmpty();
      image.Position = 0;
      return new AssemblyLoadContext("Consumer", isCollectible: true).LoadFromStream(image);
   }

   async Task<ConsumerAssembly> AfterApplying(CodeAction fix)
   {
      var changes = (await fix.GetOperationsAsync(TestContext.Current.CancellationToken)).OfType<ApplyChangesOperation>().Single();
      return new ConsumerAssembly(changes.ChangedSolution.GetProject(_project.Id)!);
   }

   async Task<IReadOnlyList<CodeAction>> TheFixesOf(Diagnostic warning)
   {
      var fixes = new List<CodeAction>();
      await TheCodeFix.Value.RegisterCodeFixesAsync(new CodeFixContext(DocumentOf(warning), warning, (fix, _) => fixes.Add(fix), TestContext.Current.CancellationToken));
      return fixes;
   }

   async Task<Diagnostic> TheWarningAt(string codeAtTheWarning) => (await TheWarnings()).Single(it => TheCodeAt(it) == codeAtTheWarning);

   Document DocumentOf(Diagnostic warning) => _project.GetDocument(warning.Location.SourceTree)!;

   async Task<Compilation> TheCompilation() => (await _project.GetCompilationAsync(TestContext.Current.CancellationToken))!;

   async Task<IReadOnlyList<Diagnostic>> TheWarnings() => await WarningsOf(await TheCompilation());

   static async Task<IReadOnlyList<Diagnostic>> WarningsOf(Compilation compilation)
   {
      var errors = compilation.GetDiagnostics(TestContext.Current.CancellationToken).Where(it => it.Severity == DiagnosticSeverity.Error).Select(it => it.ToString());
      errors.Must().BeEmpty();
      var warnings = await compilation.WithAnalyzers([TheAnalyzer.Value], new AnalyzerOptions([]))
                                      .GetAnalyzerDiagnosticsAsync(TestContext.Current.CancellationToken);
      return [..warnings.Where(it => it.Id.StartsWith(WarningsOfTypeIds, StringComparison.Ordinal))
                        .OrderBy(it => it.Location.SourceTree?.FilePath, StringComparer.Ordinal)
                        .ThenBy(it => it.Location.SourceSpan.Start)];
   }

   static string TheCodeAt(Diagnostic warning) => warning.Location.SourceTree!.GetText().ToString(warning.Location.SourceSpan);

   static MetadataReference TheCompiled(string assemblyName, string code)
   {
      var compilation = CSharpCompilation.Create(assemblyName,
                                                 [CSharpSyntaxTree.ParseText(code, cancellationToken: TestContext.Current.CancellationToken)],
                                                 TypeIdentifiersAndTheRuntime,
                                                 new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
      compilation.GetDiagnostics(TestContext.Current.CancellationToken).Where(it => it.Severity == DiagnosticSeverity.Error).Select(it => it.ToString()).Must().BeEmpty();
      return compilation.ToMetadataReference();
   }

   /// <summary>The warnings the analyzer gives a project, for the code fix applied to every warning at once.</summary>
   sealed class TheAnalyzersWarnings : FixAllContext.DiagnosticProvider
   {
      public override async Task<IEnumerable<Diagnostic>> GetDocumentDiagnosticsAsync(Document document, CancellationToken cancellationToken)
      {
         var file = await document.GetSyntaxTreeAsync(cancellationToken);
         return (await GetAllDiagnosticsAsync(document.Project, cancellationToken)).Where(it => it.Location.SourceTree == file);
      }

      public override Task<IEnumerable<Diagnostic>> GetProjectDiagnosticsAsync(Project project, CancellationToken cancellationToken) =>
         Task.FromResult(Enumerable.Empty<Diagnostic>());

      public override async Task<IEnumerable<Diagnostic>> GetAllDiagnosticsAsync(Project project, CancellationToken cancellationToken) =>
         await WarningsOf((await project.GetCompilationAsync(cancellationToken))!);
   }

   /// <summary>The analyzer of Compze.TypeIdentifiers' package, from its assembly beside the specifications, loaded as a compiler loads it.</summary>
   static DiagnosticAnalyzer TheAnalyzerOfThePackage() =>
      new AnalyzerFileReference(Path.Combine(AppContext.BaseDirectory, "Compze.TypeIdentifiers.Analyzers.dll"), new LoaderOfThisProcess())
        .GetAnalyzers(LanguageNames.CSharp)
        .Single();

   /// <summary>The code fix of Compze.TypeIdentifiers' package, from its assembly beside the specifications: the one it exports, as an IDE finds it.</summary>
   static CodeFixProvider TheCodeFixOfThePackage() =>
      (CodeFixProvider)Activator.CreateInstance(Assembly.LoadFrom(Path.Combine(AppContext.BaseDirectory, "Compze.TypeIdentifiers.CodeFixes.dll"))
                                                       .GetTypes()
                                                       .Single(it => it.GetCustomAttribute<ExportCodeFixProviderAttribute>() is not null))!;

   /// <summary>Loads an analyzer's assembly into this process, as a compiler host loads one into its own.</summary>
   sealed class LoaderOfThisProcess : IAnalyzerAssemblyLoader
   {
      public void AddDependencyLocation(string fullPath) {}
      public Assembly LoadFromPath(string fullPath) => Assembly.LoadFrom(fullPath);
   }
}
