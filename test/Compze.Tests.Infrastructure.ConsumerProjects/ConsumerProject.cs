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
   const string ProjectName = "Consumer";
   const string ReferencedAssemblyName = "ConsumersOtherAssembly";

   static readonly CSharpCompilationOptions NullableLibraryOptions =
      new(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable);

   /// <summary>
   /// The workspace each project is in, as an IDE has one: each starts from its empty solution, and adds its project to a solution of its<br/>
   /// own, so that none changes it or sees another's.
   /// </summary>
   static readonly AdhocWorkspace Workspace = new();

   readonly ReferencedPackages _packages;
   readonly Project _project;

   /// <summary>
   /// The project of <paramref name="files"/>, which references <paramref name="packages"/>; and, with <paramref name="referencedAssemblyCode"/>,<br/>
   /// references another assembly the consumer writes, compiled from that code.
   /// </summary>
   public ConsumerProject(ReferencedPackages packages, IEnumerable<ConsumerFile> files, string? referencedAssemblyCode = null)
   {
      var referencedAssembly = referencedAssemblyCode is null ? [] : new[] { CompileReference(referencedAssemblyCode, packages) };
      _packages = packages;
      _project = files.Aggregate(CreateEmptyProject([..packages.MetadataReferences, ..referencedAssembly]),
                                 (projectSoFar, file) => file.AddTo(projectSoFar));
   }

   ConsumerProject(ReferencedPackages packages, Project project)
   {
      _packages = packages;
      _project = project;
   }

   /// <summary>The text of the project's file <paramref name="name"/>, such as <c>IUserTevent.cs</c>.</summary>
   public async Task<string> GetFileTextAsync(string name) =>
      (await _project.Documents.Single(it => it.Name == name).GetTextAsync(TestContext.Current.CancellationToken)).ToString();

   /// <summary>Each error compiling the project gives, as the compiler writes it.</summary>
   public async Task<IReadOnlyList<string>> GetErrorsAsync() =>
      (await GetCompilationAsync()).GetDiagnostics(TestContext.Current.CancellationToken).GetFormattedErrors();

   /// <summary>
   /// Each warning the packages' analyzers give compiling the project, in the order of the files and of the code: its id, and the code it<br/>
   /// is reported at, as <c>CompzeTeventive0015 at Renamed</c>.
   /// </summary>
   public async Task<IReadOnlyList<string>> GetWarningsAsync() =>
      [..(await GetAnalyzerDiagnosticsAsync()).Select(it => $"{it.Id} at {GetFlaggedCode(it)}")];

   /// <summary>
   /// The full message of each warning the packages' analyzers give compiling the project, as the consumer's build log and IDE show it.
   /// </summary>
   public async Task<IReadOnlyList<string>> GetWarningMessagesAsync() =>
      [..(await GetAnalyzerDiagnosticsAsync()).Select(it => it.GetMessage(CultureInfo.InvariantCulture))];

   /// <summary>The title of each code fix the IDE offers for the warning at <paramref name="flaggedCode"/>.</summary>
   public async Task<IReadOnlyList<string>> GetCodeFixTitlesAsync(string flaggedCode) =>
      [..(await GetCodeFixesAsync(flaggedCode)).Select(it => it.Title)];

   /// <summary>The project once the code fix the IDE offers for the warning at <paramref name="flaggedCode"/> is applied.</summary>
   public async Task<ConsumerProject> ApplyCodeFixAsync(string flaggedCode) =>
      await ApplyCodeActionAsync((await GetCodeFixesAsync(flaggedCode)).Single());

   /// <summary>The project once the IDE fixes every warning of <paramref name="diagnosticId"/> in the project. Without an id, exactly one code fix must apply.</summary>
   public async Task<ConsumerProject> ApplyFixAllAsync(string? diagnosticId = null) => await ApplyCodeActionAsync(await _packages.GetFixAllActionAsync(_project, diagnosticId));

   /// <summary>
   /// The project's assembly, compiled and loaded into a load context of its own, which can be unloaded, as a program that uses it loads it.<br/>
   /// The packages' assemblies are loaded from this process's.
   /// </summary>
   public async Task<Assembly> CompileAndLoadAsync()
   {
      using var image = new MemoryStream();
      var emitted = (await GetCompilationAsync()).Emit(image, cancellationToken: TestContext.Current.CancellationToken);
      emitted.Diagnostics.GetFormattedErrors().Must().BeEmpty();
      image.Position = 0;
      return new AssemblyLoadContext(ProjectName, isCollectible: true).LoadFromStream(image);
   }

   async Task<ConsumerProject> ApplyCodeActionAsync(CodeAction fix)
   {
      var changes = (await fix.GetOperationsAsync(TestContext.Current.CancellationToken)).OfType<ApplyChangesOperation>().Single();
      return new ConsumerProject(_packages, changes.ChangedSolution.GetProject(_project.Id)!);
   }

   async Task<IReadOnlyList<CodeAction>> GetCodeFixesAsync(string flaggedCode) =>
      await _packages.GetCodeFixesAsync(await GetWarningAsync(flaggedCode), _project);

   async Task<Diagnostic> GetWarningAsync(string flaggedCode) => (await GetAnalyzerDiagnosticsAsync()).Single(it => GetFlaggedCode(it) == flaggedCode);

   async Task<Compilation> GetCompilationAsync() => (await _project.GetCompilationAsync(TestContext.Current.CancellationToken))!;

   Task<IReadOnlyList<Diagnostic>> GetAnalyzerDiagnosticsAsync() => _packages.GetWarningsAsync(_project);

   static string GetFlaggedCode(Diagnostic warning) => warning.Location.SourceTree!.GetText().ToString(warning.Location.SourceSpan);

   /// <summary>A project with no files, in a solution of its own in <see cref="Workspace"/>, whose code compiles against <paramref name="assemblies"/>.</summary>
   static Project CreateEmptyProject(IEnumerable<MetadataReference> assemblies) =>
      Workspace.CurrentSolution.AddProject(ProjectName, ProjectName, LanguageNames.CSharp)
           .WithCompilationOptions(NullableLibraryOptions)
           .WithParseOptions(new CSharpParseOptions(LanguageVersion.Latest))
           .WithMetadataReferences(assemblies);

   /// <summary>The assembly compiled from <paramref name="code"/>, which references <paramref name="packages"/>; it compiles with no error.</summary>
   static MetadataReference CompileReference(string code, ReferencedPackages packages)
   {
      var compilation = CSharpCompilation.Create(ReferencedAssemblyName,
                                                 [CSharpSyntaxTree.ParseText(code, cancellationToken: TestContext.Current.CancellationToken)],
                                                 packages.MetadataReferences,
                                                 NullableLibraryOptions);
      compilation.GetDiagnostics(TestContext.Current.CancellationToken).GetFormattedErrors().Must().BeEmpty();
      return compilation.ToMetadataReference();
   }
}
