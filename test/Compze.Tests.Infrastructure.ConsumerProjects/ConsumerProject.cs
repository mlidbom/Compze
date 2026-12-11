using System.Globalization;
using System.Reflection;
using System.Runtime.Loader;
using Compze.Must;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

namespace Compze.Tests.Infrastructure.ConsumerProjects;

/// <summary>
/// A project of a consumer of Compze's packages, in the consumer's IDE: its files, compiled as the consumer's build compiles them, with<br/>
/// the analyzers that the <see cref="ReferencedPackages"/> give its compiler, and fixed as its IDE fixes them, with the code fix they give<br/>
/// the IDE.
/// </summary>
/// <remarks>
/// Applying a code fix changes no project: it gives the project as it is once the fix is applied. Each project is in a solution of its<br/>
/// own, so that none sees another.
/// </remarks>
public sealed class ConsumerProject
{
   const string TheProjectsName = "Consumer";
   const string AnotherAssemblysName = "ConsumersOtherAssembly";

   static readonly CSharpCompilationOptions CompiledAsALibraryWithNullableReferenceTypes =
      new(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable);

   /// <summary>
   /// The workspace each project is in, as an IDE has one: each starts from its empty solution, and adds its project to a solution of its<br/>
   /// own, so that none changes it or sees another's.
   /// </summary>
   static readonly AdhocWorkspace AnIde = new();

   readonly ReferencedPackages _packages;
   readonly Project _project;

   /// <summary>
   /// The project of <paramref name="files"/>, which references <paramref name="packages"/>; and, with <paramref name="anotherAssemblysCode"/>,<br/>
   /// references another assembly the consumer writes, compiled from that code.
   /// </summary>
   public ConsumerProject(ReferencedPackages packages, IEnumerable<ConsumerFile> files, string? anotherAssemblysCode = null)
   {
      var projectId = ProjectId.CreateNewId();
      var anotherAssembly = anotherAssemblysCode is null ? [] : new[] { TheCompiled(anotherAssemblysCode, packages) };
      var project = AnIde.CurrentSolution.AddProject(ProjectInfo.Create(projectId,
                                                                        VersionStamp.Create(),
                                                                        TheProjectsName,
                                                                        TheProjectsName,
                                                                        LanguageNames.CSharp,
                                                                        compilationOptions: CompiledAsALibraryWithNullableReferenceTypes,
                                                                        parseOptions: new CSharpParseOptions(LanguageVersion.Latest),
                                                                        metadataReferences: [..packages.TheAssembliesItCompilesAgainst, ..anotherAssembly]))
                         .GetProject(projectId)!;
      _packages = packages;
      _project = files.Aggregate(project, (projectSoFar, file) => file.AddedTo(projectSoFar));
   }

   ConsumerProject(ReferencedPackages packages, Project project)
   {
      _packages = packages;
      _project = project;
   }

   /// <summary>The text of the project's file <paramref name="name"/>, such as <c>IUserTevent.cs</c>.</summary>
   public async Task<string> TheFile(string name) =>
      (await _project.Documents.Single(it => it.Name == name).GetTextAsync(TestContext.Current.CancellationToken)).ToString();

   /// <summary>Each error compiling the project gives, as the compiler writes it.</summary>
   public async Task<IReadOnlyList<string>> Errors() =>
      [..(await TheCompilation()).GetDiagnostics(TestContext.Current.CancellationToken).Where(it => it.Severity == DiagnosticSeverity.Error).Select(it => it.ToString())];

   /// <summary>
   /// Each warning the packages' analyzers give compiling the project, in the order of the files and of the code: its id, and the code it<br/>
   /// is reported at, as <c>CompzeTeventive0015 at Renamed</c>.
   /// </summary>
   public async Task<IReadOnlyList<string>> Warnings() =>
      [..(await TheWarnings()).Select(it => $"{it.Id} at {TheCodeAt(it)}")];

   /// <summary>
   /// The full message of each warning the packages' analyzers give compiling the project, as the consumer's build log and IDE show it.
   /// </summary>
   public async Task<IReadOnlyList<string>> WarningMessages() =>
      [..(await TheWarnings()).Select(it => it.GetMessage(CultureInfo.InvariantCulture))];

   /// <summary>The title of each code fix the IDE offers for the warning at <paramref name="codeAtTheWarning"/>.</summary>
   public async Task<IReadOnlyList<string>> TheFixesOfferedFor(string codeAtTheWarning) =>
      [..(await _packages.TheFixesOf(await TheWarningAt(codeAtTheWarning), _project)).Select(it => it.Title)];

   /// <summary>The project once the code fix the IDE offers for the warning at <paramref name="codeAtTheWarning"/> is applied.</summary>
   public async Task<ConsumerProject> AfterTheFixOf(string codeAtTheWarning) =>
      await AfterApplying((await _packages.TheFixesOf(await TheWarningAt(codeAtTheWarning), _project)).Single());

   /// <summary>The project once the code fix is applied to every warning of the project at once, as the IDE's "fix all in project" does.</summary>
   public async Task<ConsumerProject> AfterFixingEveryWarning() => await AfterApplying(await _packages.TheFixOfEveryWarningIn(_project));

   /// <summary>
   /// The project's assembly, compiled and loaded into a load context of its own, which can be unloaded, as a program that uses it loads it.<br/>
   /// The packages' assemblies are loaded from this process's.
   /// </summary>
   public async Task<Assembly> Loaded()
   {
      using var image = new MemoryStream();
      var emitted = (await TheCompilation()).Emit(image, cancellationToken: TestContext.Current.CancellationToken);
      emitted.Diagnostics.Where(it => it.Severity == DiagnosticSeverity.Error).Select(it => it.ToString()).Must().BeEmpty();
      image.Position = 0;
      return new AssemblyLoadContext(TheProjectsName, isCollectible: true).LoadFromStream(image);
   }

   async Task<ConsumerProject> AfterApplying(CodeAction fix)
   {
      var changes = (await fix.GetOperationsAsync(TestContext.Current.CancellationToken)).OfType<ApplyChangesOperation>().Single();
      return new ConsumerProject(_packages, changes.ChangedSolution.GetProject(_project.Id)!);
   }

   async Task<Diagnostic> TheWarningAt(string codeAtTheWarning) => (await TheWarnings()).Single(it => TheCodeAt(it) == codeAtTheWarning);

   async Task<Compilation> TheCompilation() => (await _project.GetCompilationAsync(TestContext.Current.CancellationToken))!;

   Task<IReadOnlyList<Diagnostic>> TheWarnings() => _packages.TheWarningsIn(_project);

   static string TheCodeAt(Diagnostic warning) => warning.Location.SourceTree!.GetText().ToString(warning.Location.SourceSpan);

   /// <summary>The assembly compiled from <paramref name="code"/>, which references <paramref name="packages"/>; it compiles with no error.</summary>
   static MetadataReference TheCompiled(string code, ReferencedPackages packages)
   {
      var compilation = CSharpCompilation.Create(AnotherAssemblysName,
                                                 [CSharpSyntaxTree.ParseText(code, cancellationToken: TestContext.Current.CancellationToken)],
                                                 packages.TheAssembliesItCompilesAgainst,
                                                 CompiledAsALibraryWithNullableReferenceTypes);
      compilation.GetDiagnostics(TestContext.Current.CancellationToken).Where(it => it.Severity == DiagnosticSeverity.Error).Select(it => it.ToString()).Must().BeEmpty();
      return compilation.ToMetadataReference();
   }
}
