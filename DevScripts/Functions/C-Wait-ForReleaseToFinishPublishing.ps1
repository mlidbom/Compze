function C-Wait-ForReleaseToFinishPublishing {
    <#
    .SYNOPSIS
    Waits until a Create Releases run has published to the shared feed and created its GitHub release, which tags it.
    .DESCRIPTION
    Returns as soon as both jobs succeed, even if nuget-org or website is still running.
    Throws with the run URL if packing or publishing fails, a required job is skipped, or 15 minutes elapse.
    Throws after 3 minutes if GitHub hasn't started the run. Start Create Releases again then: a run that GitHub starts
    late finds every package released by then, and releases nothing.

    It writes which run it follows, with its URL, at the start, and the reason when it fails, to the information stream,
    which *> captures, never to the output stream.
    .PARAMETER RunId
    The Create Releases run to follow. Defaults to the latest publish-nuget.yml run on main.
    .EXAMPLE
    C-Wait-ForReleaseToFinishPublishing -RunId 47735071757
    #>
    [CmdletBinding()]
    param([ValidateRange(1, [long]::MaxValue)][long]$RunId)

    $ErrorActionPreference = 'Stop'
    $PSNativeCommandUseErrorActionPreference = $true
    . "$script:CompzeRoot/.github/scripts/lib/CreateReleasesRuns.ps1"
    $repository = 'mlidbom/Compze'
    $elapsed = [Diagnostics.Stopwatch]::StartNew()
    try {
        $whichRun = if ($RunId) { '' } else { ', the latest on main' }
        if (!$RunId) {
            $latest = InvokeGitHubRead 'run', 'list', '--repo', $repository, '--workflow', 'publish-nuget.yml', '--branch', 'main', '--limit', '1', '--json', 'databaseId' | ConvertFrom-Json
            if (!$latest) { throw "No Create Releases run on main in $repository." }
            $RunId = $latest[0].databaseId
        }

        $run = GetCreateReleasesRun $repository $RunId
        Write-Host "Following Create Releases run #$($run.number) of commit $($run.headSha.Substring(0, 12)), created $(([DateTimeOffset]$run.createdAt).ToLocalTime().ToString('yyyy-MM-dd HH:mm'))${whichRun}: $($run.url)"
        while ($true) {
            $pending = foreach ($jobName in 'pack', 'shared-feed', 'github-release') {
                $job = GetReleaseJob $run $jobName
                if ($job -and $job.status -eq 'completed' -and $job.conclusion -ne 'success') {
                    throw "$($job.name) ended with '$($job.conclusion)' in $($run.url)."
                }
                if ($jobName -ne 'pack' -and (!$job -or $job.conclusion -ne 'success')) { $jobName }
            }
            if (!$pending) { return }
            if ($run.status -eq 'completed') { throw "$($run.url) completed without success for $($pending -join ', ')." }
            if (IsGitHubLateToStart $run) { throw "GitHub hasn't started $($run.url) in 3 minutes. Start it again: gh workflow run publish-nuget.yml --repo $repository --ref main -f commit=$($run.headSha)" }
            if ($elapsed.Elapsed.TotalMinutes -ge 15) { throw "Timed out after 15 minutes waiting for $($pending -join ', ') in $($run.url)." }
            Start-Sleep -Seconds 10
            $run = GetCreateReleasesRun $repository $RunId
        }
    } catch {
        # A terminating error escapes a caller's *> redirection, reaching only the console, so the reason is written here too.
        Write-Host "Failed after waiting $($elapsed.Elapsed.ToString('mm\:ss')): $($_.Exception.Message)"
        throw
    }
}
