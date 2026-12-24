using ScriptScenarios;

namespace DevScripts.Specifications.Scenarios;

/// <summary>
/// A run, after the command a scenario is about, of the csproj check,<br/>
/// <c>C-Ensure-CsprojfilesExcludeCsFilesFromProjectsInSubfoldersAndDocsFolders</c>: whether it succeeded, and the files it changed.<br/>
/// It succeeds changing nothing when the command left the repository in the format the check enforces.
/// </summary>
public sealed class CsprojCheckRun
{
   internal CsprojCheckRun(ScriptRun run, IReadOnlyList<string> changedFiles)
   {
      Run = run;
      ChangedFiles = changedFiles;
   }

   /// <summary>The check's run: its exit code, 1 when it failed, and what it printed.</summary>
   public ScriptRun Run { get; }

   /// <summary>The paths of the files the check changed, added or removed, from the repository's root.</summary>
   public IReadOnlyList<string> ChangedFiles { get; }
}
