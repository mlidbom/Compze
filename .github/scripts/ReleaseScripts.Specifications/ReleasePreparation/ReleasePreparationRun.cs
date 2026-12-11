using ReleaseScripts.Specifications.Scenarios;
using ScriptScenarios;

namespace ReleaseScripts.Specifications.ReleasePreparation;

/// <summary>A run of <c>C-Prepare-Release</c> in a scenario's repository: whether it succeeded, what it printed, and the packages it left.</summary>
public sealed class ReleasePreparationRun
{
   readonly IReadOnlyDictionary<string, string> _versionOfEachPackage;
   readonly IReadOnlyDictionary<string, string> _changelogOfEachPackage;

   internal ReleasePreparationRun(ScenarioRepository repository, ScriptRun run)
   {
      Run = run;
      ChangedFiles = repository.ChangedFiles();
      _versionOfEachPackage = repository.Packages.ToDictionary(package => package.Id, package => package.Version);
      _changelogOfEachPackage = repository.Packages.ToDictionary(package => package.Id, package => repository.ReadFile(package.Changelog));
      AcknowledgedUnreleasedChanges = repository.ReadFile(ScenarioRepository.AcknowledgedUnreleasedChangesFile);
   }

   /// <summary>The run of <c>C-Prepare-Release</c>: its exit code, 1 when it refused, and what it printed.</summary>
   public ScriptRun Run { get; }

   /// <summary>The files the run changed, uncommitted, as <c>git status --porcelain</c> lists them.</summary>
   public IReadOnlyList<string> ChangedFiles { get; }

   /// <summary>The text of <c>AcknowledgedUnreleasedChanges.txt</c> after the run, with its lines ending in <c>\n</c>.</summary>
   public string AcknowledgedUnreleasedChanges { get; }

   /// <summary>The version the package's project file states after the run.</summary>
   public string VersionOf(string packageId) => _versionOfEachPackage[packageId];

   /// <summary>The text of the package's changelog after the run, with its lines ending in <c>\n</c>.</summary>
   public string ChangelogOf(string packageId) => _changelogOfEachPackage[packageId];
}
