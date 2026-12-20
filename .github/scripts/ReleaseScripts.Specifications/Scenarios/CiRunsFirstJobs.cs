using ScriptScenarios;

namespace ReleaseScripts.Specifications.Scenarios;

/// <summary>
/// What the first jobs of a CI run did, run as <c>ci.yml</c> runs them for a push: the search for an earlier CI run that covers the<br/>
/// commit, <c>Find-EarlierCiRunCoveringCommit.ps1</c>, which decides whether the run skips its test jobs, and, when the run it found is<br/>
/// still running, the wait for that run, <c>Wait-ForTheCiRunItReliesOn.ps1</c>.
/// </summary>
public sealed class CiRunsFirstJobs
{
   internal CiRunsFirstJobs(string commit, ScriptRun look, bool skipsItsTestJobs, long? runItWaitsFor, ScriptRun? wait)
   {
      Commit = commit;
      Look = look;
      SkipsItsTestJobs = skipsItsTestJobs;
      RunItWaitsFor = runItWaitsFor;
      Wait = wait;
   }

   /// <summary>The full id of the commit the run is of.</summary>
   public string Commit { get; }

   /// <summary>The run of <c>Find-EarlierCiRunCoveringCommit.ps1</c>.</summary>
   public ScriptRun Look { get; }

   /// <summary>Whether the search found an earlier CI run that covers the commit, so that the run skips its test jobs: its output <c>found</c>.</summary>
   public bool SkipsItsTestJobs { get; }

   /// <summary>The id of the run the search found still running, which the run waits for: its output <c>run-to-wait-for</c>. <c>null</c> when it named none.</summary>
   public long? RunItWaitsFor { get; }

   /// <summary>The run of <c>Wait-ForTheCiRunItReliesOn.ps1</c>, when the search named a run to wait for; <c>null</c> otherwise.</summary>
   public ScriptRun? Wait { get; }
}
