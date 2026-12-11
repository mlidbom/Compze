using ScriptScenarios;

namespace DevScripts.Specifications.Scenarios;

/// <summary>
/// What a run of a DevScripts command left in a scenario's repository: the run itself and the repository as it left it. And, for a<br/>
/// scenario marked with <see cref="ChecksTheRepositoryAfterTheCommandAttribute"/>, what the tools that keep sprojs in order,<br/>
/// <c>C-FlexRef-Sync</c> and the csproj check, <c>C-Ensure-CsprojfilesExcludeCsFilesFromProjectsInSubfoldersAndDocsFolders</c>,<br/>
/// still found to change when run after it, and the build of the solution after them.
/// </summary>
public sealed class CommandOutcome
{
   readonly ToolRunAfterTheCommand? _flexRefSyncAfterIt;
   readonly ToolRunAfterTheCommand? _csprojCheckAfterTheSync;
   readonly ProgramRun? _build;

   internal CommandOutcome(ScenarioRepository repository, string commandLine, bool checksTheRepositoryAfterTheCommand)
   {
      Run = repository.RunDevScriptsCommand(commandLine);
      ChangedFiles = repository.ChangedFiles();
      Repository = repository.Snapshot();
      if(!checksTheRepositoryAfterTheCommand) return;

      var sync = repository.RunDevScriptsCommand("C-FlexRef-Sync | Out-Null");
      var afterTheSync = repository.Snapshot();
      _flexRefSyncAfterIt = new ToolRunAfterTheCommand(sync, afterTheSync.FilesThatDifferFrom(Repository));

      var csprojCheck = repository.RunDevScriptsCommand("C-Ensure-CsprojfilesExcludeCsFilesFromProjectsInSubfoldersAndDocsFolders");
      _csprojCheckAfterTheSync = new ToolRunAfterTheCommand(csprojCheck, repository.Snapshot().FilesThatDifferFrom(afterTheSync));

      _build = repository.BuildTheSolution();
   }

   /// <summary>The run of the command: its exit code, 1 when it refused or failed, and what it printed.</summary>
   public ScriptRun Run { get; }

   /// <summary>The files the run changed, uncommitted, as <c>git status --porcelain</c> lists them.</summary>
   public IReadOnlyList<string> ChangedFiles { get; }

   /// <summary>The repository as the command left it.</summary>
   public RepositorySnapshot Repository { get; }

   /// <summary><c>C-FlexRef-Sync</c>, run after the command: it succeeds changing nothing when the command left FlexRef's records in sync.</summary>
   public ToolRunAfterTheCommand FlexRefSyncAfterIt => _flexRefSyncAfterIt ?? throw TheScenarioDidNotCheckTheRepository();

   /// <summary>
   /// The csproj check, <c>C-Ensure-CsprojfilesExcludeCsFilesFromProjectsInSubfoldersAndDocsFolders</c>, run after that sync: it succeeds<br/>
   /// changing nothing when the command left the sections it maintains right, and where the sync leaves them.
   /// </summary>
   public ToolRunAfterTheCommand CsprojCheckAfterTheSync => _csprojCheckAfterTheSync ?? throw TheScenarioDidNotCheckTheRepository();

   /// <summary>The build of <see cref="ScenarioRepository.AllProjectsSolution"/> after the command and those tools: exit code 0 when it built.</summary>
   public ProgramRun Build => _build ?? throw TheScenarioDidNotCheckTheRepository();

   static InvalidOperationException TheScenarioDidNotCheckTheRepository() =>
      new($"The scenario didn't check the repository after the command: mark its class with [{nameof(ChecksTheRepositoryAfterTheCommandAttribute).Replace("Attribute", "", StringComparison.Ordinal)}].");
}
