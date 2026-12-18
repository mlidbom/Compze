using ReleaseScripts.Specifications.Scenarios;
using ScriptScenarios;

namespace ReleaseScripts.Specifications.ReleasePreparation;

/// <summary>A run of <c>C-Prepare-Release</c> in a scenario's repository: whether it succeeded, what it printed, and the version and changelogs it left.</summary>
public sealed class ReleasePreparationRun
{
   readonly IReadOnlyDictionary<string, string> _changelogOfEachPackage;

   internal ReleasePreparationRun(ScenarioRepository repository, ScriptRun run)
   {
      Run = run;
      ChangedFiles = repository.ChangedFiles();
      Version = repository.Version;
      _changelogOfEachPackage = repository.Packages.ToDictionary(package => package.Id, package => repository.ReadFile(package.Changelog));
   }

   /// <summary>The run of <c>C-Prepare-Release</c>: its exit code, 1 when it refused, and what it printed.</summary>
   public ScriptRun Run { get; }

   /// <summary>The files the run changed, uncommitted, as <c>git status --porcelain</c> lists them.</summary>
   public IReadOnlyList<string> ChangedFiles { get; }

   /// <summary>Compze's one version after the run.</summary>
   public string Version { get; }

   /// <summary>The text of the package's changelog after the run, with its lines ending in <c>\n</c>.</summary>
   public string ChangelogOf(string packageId) => _changelogOfEachPackage[packageId];
}
