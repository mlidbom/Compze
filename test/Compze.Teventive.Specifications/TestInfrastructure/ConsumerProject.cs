using System.Collections.Immutable;
using System.Reflection;
using Compze.Abstractions;
using Compze.Must;
using Compze.Tessaging.TessageTypes;
using Compze.Teventive.Taggregates.Tevents;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;
using Xunit;

namespace Compze.Teventive.Specifications.TestInfrastructure;

/// <summary>
/// A project of a consumer of Compze.Teventive, in an IDE: its files of tevent interfaces and tevent classes, compiled with the analyzers<br/>
/// that Compze.Teventive's and Compze.Tessaging.Abstractions' packages give its compiler, and fixed with the code fix Compze.Teventive's<br/>
/// package gives its IDE. Each file has the usings it needs written in it.
/// </summary>
sealed class ConsumerProject
{
   const string WarningsOfTheTeventStructure = "CompzeTeventive";
   static readonly string[] TheAssembliesOfThePackagesAnalyzers = ["Compze.Teventive.Analyzers.dll", "Compze.Tessaging.Abstractions.Analyzers.dll"];
   static readonly string[] TheWarningsTheCodeFixFixes = ["CompzeTeventive0015"];

   static readonly Lazy<ImmutableArray<DiagnosticAnalyzer>> TheAnalyzers = new(TheAnalyzersOfThePackages);
   static readonly Lazy<CodeFixProvider> TheCodeFix = new(TheCodeFixOfThePackage);

   /// <summary>The workspace each project is in, as an IDE has one: each adds its project to a solution of its own.</summary>
   static readonly AdhocWorkspace AnIde = new();

   static readonly ImmutableArray<MetadataReference> CompzeAndTheRuntime =
   [
      ..new[] { typeof(object).Assembly, Assembly.Load("System.Runtime"), typeof(ITevent).Assembly, typeof(EntityId).Assembly, typeof(ITaggregateTevent).Assembly }
       .Select(assembly => MetadataReference.CreateFromFile(assembly.Location))
   ];

   readonly Project _project;

   ConsumerProject(Project project) => _project = project;

   /// <summary>The project of the files <paramref name="files"/>, each by its name, such as <c>IUserTevent.cs</c>, in the folder <c>Tevents</c>.</summary>
   internal static ConsumerProject With(params (string Name, string Code)[] files)
   {
      var projectId = ProjectId.CreateNewId();
      var project = AnIde.CurrentSolution.AddProject(ProjectInfo.Create(projectId,
                                                                         VersionStamp.Create(),
                                                                         "Consumer",
                                                                         "Consumer",
                                                                         LanguageNames.CSharp,
                                                                         compilationOptions: new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable),
                                                                         parseOptions: new CSharpParseOptions(LanguageVersion.Latest),
                                                                         metadataReferences: CompzeAndTheRuntime))
                         .GetProject(projectId)!;
      foreach(var (name, code) in files) project = project.AddDocument(name, SourceText.From(code), ["Tevents"], $"/Consumer/Tevents/{name}").Project;
      return new ConsumerProject(project);
   }

   /// <summary>The text of the file <paramref name="name"/>, null where the project has none.</summary>
   internal async Task<string?> TheFile(string name) =>
      _project.Documents.SingleOrDefault(it => it.Name == name) is {} document ? (await document.GetTextAsync(TestContext.Current.CancellationToken)).ToString() : null;

   /// <summary>The names of the project's files.</summary>
   internal IReadOnlyList<string> TheFiles => [.._project.Documents.Select(it => it.Name).Order(StringComparer.Ordinal)];

   /// <summary>Each error compiling the project gives, as the compiler writes it.</summary>
   internal async Task<IReadOnlyList<string>> Errors() =>
      [..(await TheCompilation()).GetDiagnostics(TestContext.Current.CancellationToken).Where(it => it.Severity == DiagnosticSeverity.Error).Select(it => it.ToString())];

   /// <summary>
   /// Each warning of the structure of tevents that compiling the project gives, in the order of the files and of the code: its id, and the<br/>
   /// code it is reported at, as <c>CompzeTeventive0015 at Renamed</c>.
   /// </summary>
   internal async Task<IReadOnlyList<string>> Warnings() =>
      [..(await TheWarnings()).Select(it => $"{it.Id} at {TheCodeAt(it)}")];

   /// <summary>The full message of each warning of the structure of tevents that compiling the project gives.</summary>
   internal async Task<IReadOnlyList<string>> WarningMessages() =>
      [..(await TheWarnings()).Select(it => it.GetMessage(System.Globalization.CultureInfo.InvariantCulture))];

   /// <summary>The title of each code fix the IDE offers for the warning at <paramref name="codeAtTheWarning"/>.</summary>
   internal async Task<IReadOnlyList<string>> TheFixesOfferedFor(string codeAtTheWarning) =>
      [..(await TheFixesOf(await TheWarningAt(codeAtTheWarning))).Select(it => it.Title)];

   /// <summary>The project once the code fix the IDE offers for the warning at <paramref name="codeAtTheWarning"/> is applied.</summary>
   internal async Task<ConsumerProject> AfterTheFixOf(string codeAtTheWarning) =>
      await AfterApplying((await TheFixesOf(await TheWarningAt(codeAtTheWarning))).Single());

   /// <summary>The project once the code fix is applied to every warning of the project at once, as the IDE's "fix all in project" does.</summary>
   internal async Task<ConsumerProject> AfterFixingEveryWarning()
   {
      var warning = (await TheWarnings()).First(it => TheWarningsTheCodeFixFixes.Contains(it.Id));
      var fixAll = new FixAllContext(_project.GetDocument(warning.Location.SourceTree)!,
                                     TheCodeFix.Value,
                                     FixAllScope.Project,
                                     TheWarningsTheCodeFixFixes[0],
                                     TheWarningsTheCodeFixFixes,
                                     new TheAnalyzersWarnings(),
                                     TestContext.Current.CancellationToken);
      return await AfterApplying((await TheCodeFix.Value.GetFixAllProvider()!.GetFixAsync(fixAll))!);
   }

   async Task<ConsumerProject> AfterApplying(CodeAction fix)
   {
      var changes = (await fix.GetOperationsAsync(TestContext.Current.CancellationToken)).OfType<ApplyChangesOperation>().Single();
      return new ConsumerProject(changes.ChangedSolution.GetProject(_project.Id)!);
   }

   async Task<IReadOnlyList<CodeAction>> TheFixesOf(Diagnostic warning)
   {
      var fixes = new List<CodeAction>();
      await TheCodeFix.Value.RegisterCodeFixesAsync(new CodeFixContext(_project.GetDocument(warning.Location.SourceTree)!, warning, (fix, _) => fixes.Add(fix), TestContext.Current.CancellationToken));
      return fixes;
   }

   async Task<Diagnostic> TheWarningAt(string codeAtTheWarning) => (await TheWarnings()).Single(it => TheCodeAt(it) == codeAtTheWarning);

   async Task<Compilation> TheCompilation() => (await _project.GetCompilationAsync(TestContext.Current.CancellationToken))!;

   async Task<IReadOnlyList<Diagnostic>> TheWarnings() => await WarningsOf(await TheCompilation());

   static async Task<IReadOnlyList<Diagnostic>> WarningsOf(Compilation compilation)
   {
      compilation.GetDiagnostics(TestContext.Current.CancellationToken).Where(it => it.Severity == DiagnosticSeverity.Error).Select(it => it.ToString()).Must().BeEmpty();
      var warnings = await compilation.WithAnalyzers(TheAnalyzers.Value, new AnalyzerOptions([])).GetAnalyzerDiagnosticsAsync(TestContext.Current.CancellationToken);
      return [..warnings.Where(it => it.Id.StartsWith(WarningsOfTheTeventStructure, StringComparison.Ordinal))
                        .OrderBy(it => it.Location.SourceTree?.FilePath, StringComparer.Ordinal)
                        .ThenBy(it => it.Location.SourceSpan.Start)];
   }

   static string TheCodeAt(Diagnostic warning) => warning.Location.SourceTree!.GetText().ToString(warning.Location.SourceSpan);

   /// <summary>The warnings the analyzers give a project, for the code fix applied to every warning at once.</summary>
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

   /// <summary>The analyzers of Compze.Teventive's and Compze.Tessaging.Abstractions' packages, from their assemblies beside the specifications.</summary>
   static ImmutableArray<DiagnosticAnalyzer> TheAnalyzersOfThePackages() =>
   [
      ..TheAssembliesOfThePackagesAnalyzers
       .SelectMany(it => new AnalyzerFileReference(Path.Combine(AppContext.BaseDirectory, it), new LoaderOfThisProcess()).GetAnalyzers(LanguageNames.CSharp))
   ];

   /// <summary>The code fix of Compze.Teventive's package, from its assembly beside the specifications: the one it exports, as an IDE finds it.</summary>
   static CodeFixProvider TheCodeFixOfThePackage() =>
      (CodeFixProvider)Activator.CreateInstance(Assembly.LoadFrom(Path.Combine(AppContext.BaseDirectory, "Compze.Teventive.CodeFixes.dll"))
                                                       .GetTypes()
                                                       .Single(it => it.GetCustomAttribute<ExportCodeFixProviderAttribute>() is not null))!;

   /// <summary>Loads an analyzer's assembly into this process, as a compiler host loads one into its own.</summary>
   sealed class LoaderOfThisProcess : IAnalyzerAssemblyLoader
   {
      public void AddDependencyLocation(string fullPath) {}
      public Assembly LoadFromPath(string fullPath) => Assembly.LoadFrom(fullPath);
   }
}
