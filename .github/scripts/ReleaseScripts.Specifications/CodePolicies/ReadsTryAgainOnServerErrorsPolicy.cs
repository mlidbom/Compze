// ReSharper disable InconsistentNaming
using Compze.Must;
using Compze.xUnitBDD;
using ReleaseScripts.Specifications.Scenarios;

namespace ReleaseScripts.Specifications.CodePolicies;

/// <summary>
/// Holds the release scripts and DevScripts to reading GitHub's API and the web only through the reads that try again when the<br/>
/// server answers with a server error: <c>lib/GitHubReads.ps1</c>'s <c>InvokeGitHubRead</c> for gh, and <c>lib/HttpReads.ps1</c>'s<br/>
/// <c>InvokeHttpRead</c> for PowerShell's web cmdlets. A write is never tried again, and <c>gh run watch</c> only waits: both pass.
/// </summary>
/// <remarks>
/// Why: GitHub and the public feeds at times answer a read with a server error that a second try passes. A read that doesn't try<br/>
/// again ends the script that made it, as one HTTP 503 from the shared feed ended a run of C-SimulateRelease on 2026-12-11.
/// </remarks>
/// <remarks>
/// How: <c>Find-ReadsThatDoNotTryAgain.ps1</c> parses each script with PowerShell's parser, and lists each call of gh and of the web<br/>
/// cmdlets that neither is in one of those reads nor is a write or a wait. It reads the copies of the scripts that the scenarios'<br/>
/// repositories get. The calls in workflow files, such as Create Releases' check for an artifact already packed, it doesn't see.
/// </remarks>
public static class ReadsTryAgainOnServerErrorsPolicy
{
   static readonly string PolicyFolder = Path.Combine(AppContext.BaseDirectory, "CodePolicies");

   [XF] public static void No_script_reads_GitHub_or_the_web_without_trying_again() =>
      ReadsThatDoNotTryAgainUnder(Path.Combine(AppContext.BaseDirectory, "ScenarioRepositoryFiles")).Must().SequenceEqual([]);

   /// <summary>
   /// What the policy reaches: each form of read the scripts make, and what passes. Without this, a change to how PowerShell parses<br/>
   /// the scripts could blind the scan, and the policy would pass having found nothing.
   /// </summary>
   [XF] public static void It_finds_each_read_that_does_not_try_again_and_lets_writes_and_waits_pass() =>
      ReadsThatDoNotTryAgainUnder(Path.Combine(PolicyFolder, "ReadsThatDoNotTryAgainSample"))
        .Must().SequenceEqual([
            """ReadsWritesAndWaits.ps1:5: gh api "repos/owner/name/actions/runs" --jq '.total_count'""",
            """ReadsWritesAndWaits.ps1:6: gh run view 1 --repo owner/name --json status ` --jq '.status'""",
            """ReadsWritesAndWaits.ps1:8: gh.exe release view v1 --json assets""",
            """ReadsWritesAndWaits.ps1:9: & gh api --method GET "repos/owner/name/releases" --jq '.[].tag_name'""",
            """ReadsWritesAndWaits.ps1:13: Invoke-WebRequest -Uri 'https://example.com/index.json' -SkipHttpErrorCheck""",
            """ReadsWritesAndWaits.ps1:14: Invoke-RestMethod 'https://example.com/index.json'""",
            """ReadsWritesAndWaits.ps1:15: iwr https://example.com/ -Method Get"""
         ]);

   static IReadOnlyList<string> ReadsThatDoNotTryAgainUnder(string root) =>
      ProgramRun.Of("pwsh", ["-NoProfile", "-NonInteractive", "-File", Path.Combine(PolicyFolder, "Find-ReadsThatDoNotTryAgain.ps1"), "-Root", root], root, TimeSpan.FromMinutes(2))
                .Succeeded("Find-ReadsThatDoNotTryAgain.ps1")
                .Output;
}
