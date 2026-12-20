# Reads through gh retry on a GitHub API server error. On 2026-12-07 GitHub returned
# HTTP 502 to both C-Verify-ReleaseCommit and C-Wait-ForReleaseToFinishPublishing. Both waits ended while the runs
# continued. Retrying the reads succeeded. Other failures throw immediately.
#
# Every read of GitHub's API in the release scripts and DevScripts goes through InvokeGitHubRead, as every HTTP read goes
# through HttpReads.ps1's InvokeHttpRead: ReleaseScripts.Specifications' CodePolicies.ReadRetryOnServerErrorPolicy enforces this.
# Never a write, such as a release, a tag or a dispatch: one GitHub failed may have been done.
#
# DevScripts dot-sources this file into an interactive PowerShell session, so nothing in it may call exit.

function InvokeGitHubRead([string[]]$GhArguments, [switch]$NothingWhenNotFound, [ValidateRange(1, 100)][int]$Attempts = 5) {
    # What gh writes to standard output for $GhArguments. A server error triggers a retry, up to $Attempts attempts in all, each
    # time with a warning that says so. The default five take under a minute; a wait that lasts as long as a CI run gives
    # more, to outlast more of a disruption.
    #
    # With -NothingWhenNotFound, GitHub's HTTP 404 indicates a missing resource, such as a run in its first
    # seconds. The function returns nothing in that case. Otherwise HTTP 404 throws immediately.
    $PSNativeCommandUseErrorActionPreference = $false
    for ($attempt = 1; ; $attempt++) {
        $output = @(gh @GhArguments 2>&1)
        if ($LASTEXITCODE -eq 0) { return $output | Where-Object { $_ -isnot [Management.Automation.ErrorRecord] } }
        if ($NothingWhenNotFound -and "$output" -match '\bHTTP 404\b') { return }
        if ($attempt -ge $Attempts -or "$output" -notmatch '\bHTTP 5\d\d\b') { throw "gh $GhArguments failed: $output" }
        $pause = [Math]::Min(5 * $attempt, 15)
        Write-Warning "gh $GhArguments got a server error from GitHub, $($Matches[0]): retrying in $pause s."
        Start-Sleep -Seconds $pause
    }
}
