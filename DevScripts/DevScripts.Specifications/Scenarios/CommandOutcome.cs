using ScriptScenarios;

namespace DevScripts.Specifications.Scenarios;

/// <summary>
/// What a run of a DevScripts command left in a scenario's repository: the run itself and the repository as it left it. And, for a<br/>
/// scenario marked with <see cref="VerifyRepositoryAfterCommandAttribute"/>, what the csproj check,<br/>
/// <c>C-Ensure-CsprojfilesExcludeCsFilesFromProjectsInSubfoldersAndDocsFolders</c>, still found to change when run after it, and<br/>
/// the build of the solution after that.
/// </summary>
public sealed class CommandOutcome
{
   readonly CsprojCheckRun? _postCommandCsprojCheck;
   readonly ProgramRun? _build;

   internal CommandOutcome(ScenarioRepository repository, string commandLine, bool verifyRepositoryAfterCommand)
   {
      Run = repository.RunDevScriptsCommand(commandLine);
      ChangedFiles = repository.ChangedFiles();
      Repository = repository.Snapshot();
      if(!verifyRepositoryAfterCommand) return;

      var csprojCheck = repository.RunDevScriptsCommand("C-Ensure-CsprojfilesExcludeCsFilesFromProjectsInSubfoldersAndDocsFolders");
      _postCommandCsprojCheck = new CsprojCheckRun(csprojCheck, repository.Snapshot().GetChangedFiles(Repository));

      _build = repository.BuildSolution();
   }

   /// <summary>The run of the command: its exit code, 1 on rejection or failure, and what it printed.</summary>
   public ScriptRun Run { get; }

   /// <summary>The files the run changed, uncommitted, as <c>git status --porcelain</c> lists them.</summary>
   public IReadOnlyList<string> ChangedFiles { get; }

   /// <summary>The repository as the command left it.</summary>
   public RepositorySnapshot Repository { get; }

   /// <summary>
   /// The csproj check, <c>C-Ensure-CsprojfilesExcludeCsFilesFromProjectsInSubfoldersAndDocsFolders</c>, run after the command: it<br/>
   /// succeeds changing nothing when the command left the sections it maintains right.
   /// </summary>
   public CsprojCheckRun PostCommandCsprojCheck => _postCommandCsprojCheck ?? throw CreateMissingRepositoryCheckException();

   /// <summary>The build of <see cref="ScenarioRepository.AllProjectsSolution"/> after the command and that check: exit code 0 when it built.</summary>
   public ProgramRun Build => _build ?? throw CreateMissingRepositoryCheckException();

   static InvalidOperationException CreateMissingRepositoryCheckException() =>
      new($"The scenario didn't check the repository after the command: mark its class with [{nameof(VerifyRepositoryAfterCommandAttribute).Replace("Attribute", "", StringComparison.Ordinal)}].");
}
