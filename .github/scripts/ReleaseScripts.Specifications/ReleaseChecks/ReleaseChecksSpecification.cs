using ReleaseScripts.Specifications.Scenarios;
using ScriptScenarios;

namespace ReleaseScripts.Specifications.ReleaseChecks;

/// <summary>
/// The base of the release checks' specifications: scenarios on which the release checks run as Create Releases' pack job runs<br/>
/// them, <c>C-Pack -CI</c> and then <c>Invoke-ReleaseChecks.ps1</c>, which C-SimulateRelease runs too.
/// </summary>
public abstract class ReleaseChecksSpecification : ScenarioSpecification<ScenarioRepository, ReleaseChecksRun>
{
   protected const string LibraryId = "Compze.Library";
   protected const string ApplicationId = "Compze.Application";

   protected override ReleaseChecksRun Run(ScenarioRepository repository) => repository.RunReleaseChecks();

   /// <summary>What <c>Invoke-ReleaseChecks.ps1</c> printed, as <see cref="ScriptRun.PrintedText"/>.</summary>
   protected string Printed => Outcome.Run.PrintedText;

   protected static string Lines(params string[] lines) => ScriptRun.Lines(lines);
}
