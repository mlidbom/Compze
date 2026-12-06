namespace ReleaseScripts.Specifications.Scenarios;

/// <summary>A run of the release checks, as Create Releases' pack job runs them: whether they passed, what they printed, and what they staged for publishing.</summary>
public sealed class ReleaseChecksRun
{
   internal ReleaseChecksRun(ScriptRun run, string commitCheckedOut, IReadOnlyList<string> stagedPackages)
   {
      Run = run;
      CommitCheckedOut = commitCheckedOut;
      StagedPackages = stagedPackages;
   }

   /// <summary>The run of <c>Invoke-ReleaseChecks.ps1</c>: its exit code, 1 when the checks refuse the release, and what it printed.</summary>
   public ScriptRun Run { get; }

   /// <summary>The full id of the commit checked out as the checks ran: the one each release's tag would name.</summary>
   public string CommitCheckedOut { get; }

   /// <summary>
   /// The packages the run staged for the workflow's publishing jobs, each as <c>&lt;PackageId&gt; &lt;Version&gt;</c>, from the<br/>
   /// <c>release.json</c> it staged: what the release would publish. None when it staged nothing, as when it refused.
   /// </summary>
   public IReadOnlyList<string> StagedPackages { get; }
}
