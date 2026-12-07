function C-Wait-ForReleaseToFinishPublishing {
    <#
    .SYNOPSIS
    Waits until a Create Releases run has published to the shared feed and created its GitHub releases.
    .DESCRIPTION
    Returns as soon as both jobs succeed, even if nuget-org or website is still running.
    Throws with the run URL if packing or publishing fails, a required job is skipped, or 15 minutes elapse.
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
    if (!$RunId) {
        $latest = InvokeGitHubRead 'run', 'list', '--repo', $repository, '--workflow', 'publish-nuget.yml', '--branch', 'main', '--limit', '1', '--json', 'databaseId' | ConvertFrom-Json
        if (!$latest) { throw "No Create Releases run on main in $repository." }
        $RunId = $latest[0].databaseId
    }

    $elapsed = [Diagnostics.Stopwatch]::StartNew()
    while ($true) {
        $run = GetCreateReleasesRun $repository $RunId
        $pending = foreach ($jobName in 'pack', 'shared-feed', 'github-releases') {
            $job = GetReleaseJob $run $jobName
            if ($job -and $job.status -eq 'completed' -and $job.conclusion -ne 'success') {
                throw "$($job.name) ended with '$($job.conclusion)' in $($run.url)."
            }
            if ($jobName -ne 'pack' -and (!$job -or $job.conclusion -ne 'success')) { $jobName }
        }
        if (!$pending) { return }
        if ($run.status -eq 'completed') { throw "$($run.url) completed without success for $($pending -join ', ')." }
        if ($elapsed.Elapsed.TotalMinutes -ge 15) { throw "Timed out after 15 minutes waiting for $($pending -join ', ') in $($run.url)." }
        Start-Sleep -Seconds 10
    }
}
