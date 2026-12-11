# Reads from GitHub through gh that are repeated when GitHub's API answers with a server error. On 2026-12-07 it answered
# an HTTP 502 to a read of C-Verify-ReleaseCommit's and one of C-Wait-ForReleaseToFinishPublishing's, ending each wait while the run
# went on; the same read succeeded when repeated. Any other failure throws at once.
#
# Every read of GitHub's API in the release scripts and DevScripts goes through InvokeGitHubRead, as every HTTP read goes
# through HttpReads.ps1's InvokeHttpRead: ReleaseScripts.Specifications' ReadsTryAgainOnServerErrorsPolicy keeps it so.
# Never a write, such as a release, a tag or a dispatch: one GitHub failed may have been done.
#
# DevScripts dot-sources this file into an interactive PowerShell session, so nothing in it may call exit.

function InvokeGitHubRead([string[]]$GhArguments, [switch]$NothingWhenNotFound, [ValidateRange(1, 100)][int]$Attempts = 5) {
    # What gh writes to standard output for $GhArguments. A server error is tried again, up to $Attempts times in all, each
    # time with a warning that says so. The default five take under a minute; a wait that lasts as long as a CI run gives
    # more, to outlast more of a disruption.
    #
    # With -NothingWhenNotFound, GitHub's HTTP 404 is an answer, for what may not exist yet, such as a run in its first
    # seconds: nothing. Without it, as any other failure, it throws at once.
    $PSNativeCommandUseErrorActionPreference = $false
    for ($attempt = 1; ; $attempt++) {
        $probeLog = if ($env:SCRIPT_SCENARIOS_PROBE_FOLDER) { Join-Path $env:SCRIPT_SCENARIOS_PROBE_FOLDER "pwsh-$PID.log" }
        if ($probeLog) { "$(Get-Date -Format HH:mm:ss.fff) gh started: $($GhArguments[1])" | Add-Content $probeLog }
        $output = @(gh @GhArguments 2>&1)
        if ($probeLog) { "$(Get-Date -Format HH:mm:ss.fff) gh ended, exit code ${LASTEXITCODE}: $($GhArguments[1])" | Add-Content $probeLog }
        if ($LASTEXITCODE -eq 0) { return $output | Where-Object { $_ -isnot [Management.Automation.ErrorRecord] } }
        if ($NothingWhenNotFound -and "$output" -match '\bHTTP 404\b') { return }
        if ($attempt -ge $Attempts -or "$output" -notmatch '\bHTTP 5\d\d\b') { throw "gh $GhArguments failed: $output" }
        $pause = [Math]::Min(5 * $attempt, 15)
        Write-Warning "gh $GhArguments got a server error from GitHub, $($Matches[0]): trying again in $pause s."
        Start-Sleep -Seconds $pause
    }
}
