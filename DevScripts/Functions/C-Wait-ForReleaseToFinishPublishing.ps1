function C-Wait-ForReleaseToFinishPublishing {
    <#
    .SYNOPSIS
    Waits until a Create Releases run has published to the shared feed and created its GitHub releases.
    .DESCRIPTION
    Returns as soon as both jobs succeed, even if nuget-org or website is still running.
    Throws with the run URL if packing or publishing fails, a required job is skipped, or 15 minutes elapse.

    As it waits, it writes to the information stream, which *> captures, never to the output stream: which run it follows,
    with its URL; each of the pack, shared-feed and github-releases jobs' state as it changes; and how the wait ended, with
    how long it took.
    .PARAMETER RunId
    The Create Releases run to follow. Defaults to the latest publish-nuget.yml run on main.
    .EXAMPLE
    C-Wait-ForReleaseToFinishPublishing -RunId 47735071757
    #>
    [CmdletBinding()]
    param([ValidateRange(1, [long]::MaxValue)][long]$RunId)

    $ErrorActionPreference = 'Stop'
    $PSNativeCommandUseErrorActionPreference = $true
    . "$script:CompzeRoot/.github/scripts/lib/ReleaseRunsStillPublishing.ps1"
    $repository = 'mlidbom/Compze'
    $elapsed = [Diagnostics.Stopwatch]::StartNew()

    function WriteProgress([string]$Line) { Write-Host "$($elapsed.Elapsed.ToString('mm\:ss')) $Line" }
    function StateOf($Job) {
        # GitHub's word for the job's state, such as 'queued', 'in progress', 'success' or 'failure'.
        if (!$Job) { 'not started' } elseif ($Job.status -eq 'completed') { $Job.conclusion -replace '_', ' ' } else { $Job.status -replace '_', ' ' }
    }

    try {
        $whichRun = if ($RunId) { '' } else { ', the latest on main' }
        if (!$RunId) {
            $latest = InvokeGitHubRead 'run', 'list', '--repo', $repository, '--workflow', 'publish-nuget.yml', '--branch', 'main', '--limit', '1', '--json', 'databaseId' | ConvertFrom-Json
            if (!$latest) { throw "No Create Releases run on main in $repository." }
            $RunId = $latest[0].databaseId
        }

        $run = GetCreateReleasesRun $repository $RunId
        Write-Host "Following Create Releases run #$($run.number) of commit $($run.headSha.Substring(0, 12)), created $(([DateTimeOffset]$run.createdAt).ToLocalTime().ToString('yyyy-MM-dd HH:mm'))${whichRun}: $($run.url)"
        $reportedStates = @{}
        while ($true) {
            $pending = foreach ($jobName in 'pack', 'shared-feed', 'github-releases') {
                $job = GetReleaseJob $run $jobName
                $state = StateOf $job
                if ($reportedStates[$jobName] -cne $state) {
                    WriteProgress "${jobName}: $state"
                    $reportedStates[$jobName] = $state
                }
                if ($job -and $job.status -eq 'completed' -and $job.conclusion -ne 'success') {
                    throw "$($job.name) ended with '$($job.conclusion)' in $($run.url)."
                }
                if ($jobName -ne 'pack' -and (!$job -or $job.conclusion -ne 'success')) { $jobName }
            }
            if (!$pending) {
                $notWaitedFor = @($run.jobs | Where-Object name -CNotIn 'pack', 'shared-feed', 'shared-feed / publish', 'github-releases' |
                                      ForEach-Object { "$($_.name) ($(StateOf $_))" })
                WriteProgress "Published after waiting $($elapsed.Elapsed.ToString('mm\:ss')): pack, shared-feed and github-releases succeeded.$(if ($notWaitedFor) { " Not waited for: $($notWaitedFor -join ', ')." })"
                return
            }
            if ($run.status -eq 'completed') { throw "$($run.url) completed without success for $($pending -join ', ')." }
            if ($elapsed.Elapsed.TotalMinutes -ge 15) { throw "Timed out after 15 minutes waiting for $($pending -join ', ') in $($run.url)." }
            Start-Sleep -Seconds 10
            $run = GetCreateReleasesRun $repository $RunId
        }
    } catch {
        # A terminating error escapes a caller's *> redirection, reaching only the console, so the reason is written here too.
        WriteProgress "Failed after waiting $($elapsed.Elapsed.ToString('mm\:ss')): $($_.Exception.Message)"
        throw
    }
}
