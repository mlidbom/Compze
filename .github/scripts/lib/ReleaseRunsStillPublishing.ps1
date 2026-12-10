# The Create Releases runs (publish-nuget.yml) that haven't finished publishing: whose pack, shared-feed or github-releases
# job is unfinished. Until those are done, such a run's versions are on no public feed, or have no release tag yet, and a
# release prepared, simulated or packed meanwhile would take them for its own: it would publish them again, built from its
# own commit. From the shared-feed job on, ReleaseSelection.ps1 refuses too, by what the feeds and the tags show; before the
# run publishes anything, only the run tells.
#
# A run's nuget-org and website jobs don't count: no release waits for nuget.org (PublicFeeds.ps1), which nuget-org pushes
# to, and a failed nuget-org job is rerun on its own. A dry run, a run of
# create-releases-dry-run.yml, publishes nothing, and isn't a run of publish-nuget.yml. Nor does a run that GitHub never
# started, with no jobs ten minutes after it was created (GitHubNeverStarted).
#
# Used by the Create Releases workflow's pack job (Assert-NoEarlierReleaseIsPublishing.ps1), and by C-Prepare-Release,
# C-SimulateRelease and C-Publish-ToPendingReleaseFeed. DevScripts dot-sources this file into an interactive PowerShell
# session, so nothing in it may call exit. Needs gh, with read access to the repository's Actions (GH_TOKEN in a workflow).

. "$PSScriptRoot/GitHubReads.ps1"

function GetReleaseRunsStillPublishing([string]$Repository, [long]$CreatedBeforeRunId) {
    # A line for each of the repository's Create Releases runs that hasn't finished publishing, naming it and its unfinished
    # jobs; none when none is publishing. With $CreatedBeforeRunId, the id of a Create Releases run, only the runs created
    # before that one count: of two runs started together, the earlier publishes and the later refuses.
    $ErrorActionPreference = 'Stop'
    $PSNativeCommandUseErrorActionPreference = $true
    $createdBefore = if ($CreatedBeforeRunId) { [DateTimeOffset](InvokeGitHubRead 'api', "repos/$Repository/actions/runs/$CreatedBeforeRunId", '--jq', '.created_at') } else { [DateTimeOffset]::MaxValue }
    foreach ($run in @(GetUnfinishedReleaseRuns $Repository | Where-Object { $_.Id -ne $CreatedBeforeRunId -and $_.CreatedAt -lt $createdBefore })) {
        $unfinishedJobs = @(GetUnfinishedPublishingJobs $Repository $run)
        if ($unfinishedJobs.Count -gt 0) { "Create Releases run #$($run.Number), $($run.Url): its $($unfinishedJobs -join ', ') job(s) haven't finished." }
    }
}

function GetUnfinishedReleaseRuns([string]$Repository) {
    # The repository's Create Releases runs that haven't completed, the newest first.
    $lines = @(InvokeGitHubRead 'api', "repos/$Repository/actions/workflows/publish-nuget.yml/runs?per_page=50",
                   '--jq', '.workflow_runs[] | select(.status != "completed") | [.id, .run_number, .created_at, .html_url] | @tsv')
    foreach ($line in $lines) {
        $fields = $line -split "`t"
        [PSCustomObject]@{ Id = [long]$fields[0]; Number = $fields[1]; CreatedAt = [DateTimeOffset]$fields[2]; Url = $fields[3] }
    }
}

function GetUnfinishedPublishingJobs([string]$Repository, $Run) {
    $release = GetCreateReleasesRun $Repository $Run.Id
    if (GitHubNeverStarted $Run $release) { return }
    foreach ($publishingJob in 'pack', 'shared-feed', 'github-releases') {
        $job = GetReleaseJob $release $publishingJob
        if (!$job -or $job.status -ne 'completed') { $publishingJob }
    }
}

function GitHubNeverStarted($Run, $Release) {
    # Whether $Run still has no jobs ten minutes after it was created. GitHub can leave a run so, listed as queued for good:
    # on 2026-12-10 it answered a dispatch with HTTP 500 and made run 48496268258 anyway, which it then would neither cancel,
    # force-cancel nor delete, and which held up every release after it. Such a run has packed nothing, so no release can
    # take its versions. A run dispatched minutes ago has no jobs yet either, and counts: of two runs started together, the
    # earlier publishes and the later refuses.
    @($Release.jobs).Count -eq 0 -and $Run.CreatedAt -lt [DateTimeOffset]::UtcNow.AddMinutes(-10)
}

function GetCreateReleasesRun([string]$Repository, [long]$RunId) {
    $run = InvokeGitHubRead 'run', 'view', $RunId, '--repo', $Repository, '--json', 'workflowName,url,status,jobs,number,headSha,createdAt' | ConvertFrom-Json
    if ($run.workflowName -cne 'Create Releases') { throw "$($run.url) is a '$($run.workflowName)' run. Expected Create Releases." }
    return $run
}

function GetReleaseJob($Run, [string]$JobName) {
    # GitHub lists the reusable workflow's job as "shared-feed / publish", or just "shared-feed" when skipped.
    $Run.jobs | Where-Object { $_.name -ceq $JobName -or ($JobName -ceq 'shared-feed' -and $_.name -ceq 'shared-feed / publish') }
}
