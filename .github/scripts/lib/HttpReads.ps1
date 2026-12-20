# HTTP reads retry on server errors and missing responses. The release scripts read from nuget.org, the
# assets of GitHub releases, compze.net. Such a failure passes when the read is repeated:
#   - On 2026-12-10 nuget.org closed connections while 20 requests to it ran at once: two runs of C-SimulateRelease in a row
#     failed on "An existing connection was forcibly closed by the remote host", and the third passed.
#   - On 2026-12-11 the shared feed responded to C-SimulateRelease with HTTP 503. A retry succeeded.
#   - On 2026-12-11 a read of nuget.org's, in Create Releases' pack job, got no response within its timeout: "The request was
#     canceled due to the configured HttpClient.Timeout of 30 seconds elapsing."; run again, the job passed.
# Other responses, such as HTTP 404 for a missing version, return to the caller immediately without a retry.
#
# Every HTTP read of the release scripts and DevScripts goes through InvokeHttpRead, as every read of GitHub's API goes
# through GitHubReads.ps1's InvokeGitHubRead: ReleaseScripts.Specifications' CodePolicies.ReadRetryOnServerErrorPolicy enforces
# this. A failed write may already have taken effect, so it is never retried.
#
# DevScripts dot-sources this file into an interactive PowerShell session, so nothing in it may call exit.

function InvokeHttpRead {
    # Invoke-WebRequest reads $Uri with the supplied parameters. It makes up to five attempts, retrying on a server
    # error (5xx), a connection failure, a disconnect before the response, or a timeout (-TimeoutSec).
    # A warning precedes each retry. After the last attempt the caller receives the response with
    # -SkipHttpErrorCheck, or the error.
    #
    # ForEach-Object -Parallel runs its block in runspaces of their own, which don't see this file's functions: such a block
    # defines this one from its definition, as DevScripts' Get-NuGetPackageVersionListings does. So it calls no other
    # function of this file.
    param([uri]$Uri)
    for ($attempt = 1; ; $attempt++) {
        $pause = [Math]::Min(5 * $attempt, 15)
        try {
            $response = Invoke-WebRequest -Uri $Uri @args
            if ($attempt -ge 5 -or [int]$response.StatusCode -lt 500) { return $response }
            Write-Warning "$Uri responded with $($response.StatusCode): retrying in $pause s."
        } catch [System.Net.Http.HttpRequestException] {
            # Without -SkipHttpErrorCheck, an unsuccessful response throws HttpResponseException, an HttpRequestException
            # with the response. Any other HttpRequestException came with no response.
            $answer = if ($_.Exception -is [Microsoft.PowerShell.Commands.HttpResponseException]) { [int]$_.Exception.Response.StatusCode }
            if ($attempt -ge 5 -or ($answer -and $answer -lt 500)) { throw }
            $what = if ($answer) { "responded with $answer" } else { "returned no response ($($_.Exception.GetBaseException().Message.TrimEnd('.')))" }
            Write-Warning "$Uri ${what}: retrying in $pause s."
        } catch [System.Threading.Tasks.TaskCanceledException] {
            # .NET cancels a read whose timeout elapsed with a TimeoutException inside. Any other cancellation is the caller's at
            # once. Ctrl+C never gets here: it stops the pipeline, for which PowerShell runs no catch block.
            if ($attempt -ge 5 -or $_.Exception.InnerException -isnot [TimeoutException]) { throw }
            Write-Warning "$Uri timed out ($($_.Exception.Message.TrimEnd('.'))): retrying in $pause s."
        }
        Start-Sleep -Seconds $pause
    }
}
