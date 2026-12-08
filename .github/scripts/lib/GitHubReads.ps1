# Reads from GitHub through gh that are repeated when GitHub's API answers with a server error. On 2026-12-07 it answered
# an HTTP 502 to a read of C-Verify-ReleaseCommit's and one of C-Wait-ForReleaseToFinishPublishing's, ending each wait while the run
# went on; the same read succeeded when repeated. Any other failure throws at once.
#
# DevScripts dot-sources this file into an interactive PowerShell session, so nothing in it may call exit.

function InvokeGitHubRead([string[]]$GhArguments) {
    # What gh writes to standard output for $GhArguments. A server error is tried again, up to five times in all.
    $PSNativeCommandUseErrorActionPreference = $false
    for ($attempt = 1; ; $attempt++) {
        $output = @(gh @GhArguments 2>&1)
        if ($LASTEXITCODE -eq 0) { return $output | Where-Object { $_ -isnot [Management.Automation.ErrorRecord] } }
        if ($attempt -ge 5 -or "$output" -notmatch '\bHTTP 5\d\d\b') { throw "gh $GhArguments failed: $output" }
        Start-Sleep -Seconds (5 * $attempt)
    }
}
