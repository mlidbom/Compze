using ScriptScenarios;

namespace DevScripts.Specifications.Scenarios;

/// <summary>
/// What a run of a DevScripts command left in a scenario's repository: the run itself, the repository as it left it, what the tools<br/>
/// that keep sprojs in order, <c>C-FlexRef-Sync</c> and <c>C-Ensure-CsprojfilesExcludeCsFilesFromProjectsInSubfoldersAndDocsFolders</c>,<br/>
/// still found to change when run after it, and the build of the solution after them.
/// </summary>
public sealed class CommandOutcome
{
   internal CommandOutcome(ScenarioRepository repository, string commandLine)
   {
      Run = repository.RunDevScriptsCommand(commandLine);
      ChangedFiles = repository.ChangedFiles();
      Repository = repository.Snapshot();

      var sync = repository.RunDevScriptsCommand("C-FlexRef-Sync | Out-Null");
      var afterTheSync = repository.Snapshot();
      FlexRefSyncAfterIt = new ToolRunAfterTheCommand(sync, afterTheSync.FilesThatDifferFrom(Repository));

      var csprojCheck = repository.RunDevScriptsCommand("C-Ensure-CsprojfilesExcludeCsFilesFromProjectsInSubfoldersAndDocsFolders");
      CsprojCheckAfterTheSync = new ToolRunAfterTheCommand(csprojCheck, repository.Snapshot().FilesThatDifferFrom(afterTheSync));

      Build = repository.BuildTheSolution();
   }

   /// <summary>The run of the command: its exit code, 1 when it refused or failed, and what it printed.</summary>
   public ScriptRun Run { get; }

   /// <summary>The files the run changed, uncommitted, as <c>git status --porcelain</c> lists them.</summary>
   public IReadOnlyList<string> ChangedFiles { get; }

   /// <summary>The repository as the command left it.</summary>
   public RepositorySnapshot Repository { get; }

   /// <summary><c>C-FlexRef-Sync</c>, run after the command: it succeeds changing nothing when the command left FlexRef's records in sync.</summary>
   public ToolRunAfterTheCommand FlexRefSyncAfterIt { get; }

   /// <summary>
   /// The csproj check, <c>C-Ensure-CsprojfilesExcludeCsFilesFromProjectsInSubfoldersAndDocsFolders</c>, run after that sync: it succeeds<br/>
   /// changing nothing when the command left the sections it maintains right, and where the sync leaves them.
   /// </summary>
   public ToolRunAfterTheCommand CsprojCheckAfterTheSync { get; }

   /// <summary>The build of <see cref="ScenarioRepository.AllProjectsSolution"/> after the command and those tools: exit code 0 when it built.</summary>
   public ProgramRun Build { get; }
}
