using ReleaseScripts.Specifications.Scenarios;
using ScriptScenarios;

namespace ReleaseScripts.Specifications.CiCoverage;

/// <summary>
/// The base of the specifications of how a CI run relies on an earlier CI run that covers its commit: scenarios that add CI runs to the<br/>
/// scenario's stand-in for GitHub, then start a CI run of the commit checked out, and run its first jobs as <c>ci.yml</c> runs them.
/// </summary>
public abstract class CiCoverageSpecification : ScenarioSpecification<ScenarioRepository, CiCoverageJobResults>
{
   /// <summary>How often the wait for a run reads it: often, so that a scenario's wait ends soon after the run it waits for.</summary>
   static readonly TimeSpan TimeBetweenReads = TimeSpan.FromSeconds(0.1);

   /// <summary>The longest the wait waits: short, so that a scenario whose run never ends takes no longer, and long enough for a few reads.</summary>
   protected virtual TimeSpan LongestWait => TimeSpan.FromSeconds(3);

   protected override CiCoverageJobResults Run(ScenarioRepository repository) => repository.RunCiCoverageJobs(TimeBetweenReads, LongestWait);

   /// <summary>What <c>Find-EarlierCiRunCoveringCommit.ps1</c> printed, as <see cref="ScriptRun.PrintedText"/>.</summary>
   protected string CoverageSearchOutput => Outcome.CoverageSearch.PrintedText;

   /// <summary>What <c>Wait-ForTheCiRunItReliesOn.ps1</c> printed, as <see cref="ScriptRun.PrintedText"/>.</summary>
   protected string WaitOutput => Outcome.Wait!.PrintedText;

   /// <summary>Where GitHub shows the CI run with the id <paramref name="id"/>.</summary>
   protected static Uri GetRunUrl(long id) => new($"https://github.com/mlidbom/Compze/actions/runs/{id}");
}
