using ReleaseScripts.Specifications.Scenarios;
using ScriptScenarios;

namespace ReleaseScripts.Specifications.ReleasePreparation;

/// <summary>
/// The base of the release preparation's specifications: scenarios on which <c>C-Prepare-Release</c> runs, as a person runs it,<br/>
/// with <see cref="CommandLine"/>'s arguments.
/// </summary>
public abstract class ReleasePreparationSpecification : ScenarioSpecification<ScenarioRepository, ReleasePreparationRun>
{
   protected const string LibraryId = "Compze.Library";
   protected const string ApplicationId = "Compze.Application";

   /// <summary>The command the scenario runs: <c>C-Prepare-Release</c>, with no arguments unless a scenario gives some.</summary>
   protected virtual string CommandLine => "C-Prepare-Release";

   protected override ReleasePreparationRun Run(ScenarioRepository repository) => new(repository, repository.RunDevScriptsCommand(CommandLine));

   /// <summary>What <c>C-Prepare-Release</c> printed, as <see cref="ScriptRun.PrintedText"/>.</summary>
   protected string Printed => Outcome.Run.PrintedText;

   protected static string Lines(params string[] lines) => ScriptRun.Lines(lines);
}
