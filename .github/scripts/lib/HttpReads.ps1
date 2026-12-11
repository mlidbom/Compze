# Reads over HTTP that are tried again when the server answers with a server error, or no answer comes: the public feeds
# (PublicFeeds.ps1), the assets of GitHub releases, compze.net. Such a failure passes when the read is repeated:
#   - On 2026-12-10 nuget.org closed connections while 20 requests to it ran at once: two runs of C-SimulateRelease in a row
#     failed on "An existing connection was forcibly closed by the remote host", and the third passed.
#   - On 2026-12-11 the shared feed answered a read of C-SimulateRelease's with an HTTP 503; run again, it passed.
#   - On 2026-12-11 a read of nuget.org's, in Create Releases' pack job, got no answer within its timeout: "The request was
#     canceled due to the configured HttpClient.Timeout of 30 seconds elapsing."; run again, the job passed.
# Any other answer, such as a 404 for a version a feed doesn't have, is the caller's at once: it is an answer, not a failure.
#
# Every HTTP read of the release scripts and DevScripts goes through InvokeHttpRead, as every read of GitHub's API goes
# through GitHubReads.ps1's InvokeGitHubRead: ReleaseScripts.Specifications' ReadsTryAgainOnServerErrorsPolicy keeps
# it so. Never a write: one the server failed may have been done.
#
# DevScripts dot-sources this file into an interactive PowerShell session, so nothing in it may call exit.

function InvokeHttpRead {
    # Invoke-WebRequest, with $Uri and its other parameters, for a read. Tried again, up to five times in all, which take under
    # a minute, while the server answers with a server error (5xx), the connection fails or is dropped before an answer, or no
    # answer comes within the read's timeout (-TimeoutSec): each time with a warning that says so. Then it gives what the last
    # try gave: the response, with -SkipHttpErrorCheck, or the error.
    #
    # ForEach-Object -Parallel runs its block in runspaces of their own, which don't see this file's functions: such a block
    # defines this one from its definition, as PublicFeeds.ps1's GetNuGetOrgRestorableVersionsMap does. So it calls no other
    # function of this file.
    param([uri]$Uri)
    for ($attempt = 1; ; $attempt++) {
        $pause = [Math]::Min(5 * $attempt, 15)
        try {
            $response = Invoke-WebRequest -Uri $Uri @args
            if ($attempt -ge 5 -or [int]$response.StatusCode -lt 500) { return $response }
            Write-Warning "$Uri answered $($response.StatusCode): trying again in $pause s."
        } catch [System.Net.Http.HttpRequestException] {
            # Without -SkipHttpErrorCheck, an answer other than success throws HttpResponseException, an HttpRequestException
            # with the answer. Any other HttpRequestException came with no answer.
            $answer = if ($_.Exception -is [Microsoft.PowerShell.Commands.HttpResponseException]) { [int]$_.Exception.Response.StatusCode }
            if ($attempt -ge 5 -or ($answer -and $answer -lt 500)) { throw }
            $what = if ($answer) { "answered $answer" } else { "gave no answer ($($_.Exception.GetBaseException().Message.TrimEnd('.')))" }
            Write-Warning "$Uri ${what}: trying again in $pause s."
        } catch [System.Threading.Tasks.TaskCanceledException] {
            # .NET cancels a read whose timeout elapsed with a TimeoutException inside. Any other cancellation is the caller's at
            # once. Ctrl+C never gets here: it stops the pipeline, for which PowerShell runs no catch block.
            if ($attempt -ge 5 -or $_.Exception.InnerException -isnot [TimeoutException]) { throw }
            Write-Warning "$Uri timed out ($($_.Exception.Message.TrimEnd('.'))): trying again in $pause s."
        }
        Start-Sleep -Seconds $pause
    }
}
