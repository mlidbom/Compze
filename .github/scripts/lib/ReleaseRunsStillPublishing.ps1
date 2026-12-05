# The Create Releases runs (publish-nuget.yml) that haven't finished publishing: whose pack, shared-feed or github-releases
# job is unfinished. Until those are done, such a run's versions are on no public feed, or have no release tag yet, and a
# release prepared, simulated or packed meanwhile would take them for its own: it would publish them again, built from its
# own commit. From the shared-feed job on, ReleaseSelection.ps1 refuses too, by what the feeds and the tags show; before the
# run publishes anything, only the run tells.
#
# A run's nuget-org, prune and website jobs don't count: no release waits for nuget.org (PublicFeeds.ps1), which nuget-org
# pushes to and prune waits for, and a failed nuget-org job is rerun on its own. A dry run, a run of
# create-releases-dry-run.yml, publishes nothing, and isn't a run of publish-nuget.yml.
#
# Used by the Create Releases workflow's pack job (Assert-NoEarlierReleaseIsPublishing.ps1), and by C-Prepare-Release,
# C-SimulateRelease and C-Publish-ToPendingReleaseFeed. DevScripts dot-sources this file into an interactive PowerShell
# session, so nothing in it may call exit. Needs gh, with read access to the repository's Actions (GH_TOKEN in a workflow).

function GetReleaseRunsStillPublishing([string]$Repository, [long]$CreatedBeforeRunId) {
    # A line for each of the repository's Create Releases runs that hasn't finished publishing, naming it and its unfinished
    # jobs; none when none is publishing. With $CreatedBeforeRunId, the id of a Create Releases run, only the runs created
    # before that one count: of two runs started together, the earlier publishes and the later refuses.
    $ErrorActionPreference = 'Stop'
    $PSNativeCommandUseErrorActionPreference = $true
    $createdBefore = if ($CreatedBeforeRunId) { [DateTimeOffset](gh api "repos/$Repository/actions/runs/$CreatedBeforeRunId" --jq '.created_at') } else { [DateTimeOffset]::MaxValue }
    foreach ($run in @(GetUnfinishedReleaseRuns $Repository | Where-Object { $_.Id -ne $CreatedBeforeRunId -and $_.CreatedAt -lt $createdBefore })) {
        $unfinishedJobs = @(GetUnfinishedPublishingJobs $Repository $run)
        if ($unfinishedJobs.Count -gt 0) { "Create Releases run #$($run.Number), $($run.Url): its $($unfinishedJobs -join ', ') job(s) haven't finished." }
    }
}

function GetUnfinishedReleaseRuns([string]$Repository) {
    # The repository's Create Releases runs that haven't completed, the newest first.
    $lines = @(gh api "repos/$Repository/actions/workflows/publish-nuget.yml/runs?per_page=50" `
                   --jq '.workflow_runs[] | select(.status != "completed") | [.id, .run_number, .created_at, .html_url] | @tsv')
    foreach ($line in $lines) {
        $fields = $line -split "`t"
        [PSCustomObject]@{ Id = [long]$fields[0]; Number = $fields[1]; CreatedAt = [DateTimeOffset]$fields[2]; Url = $fields[3] }
    }
}

function GetUnfinishedPublishingJobs([string]$Repository, $Run) {
    # Those of the run's pack, shared-feed and github-releases jobs that haven't completed. GitHub lists a job only once it
    # has started, so one it doesn't list hasn't finished either. shared-feed calls a reusable workflow: GitHub lists its
    # jobs as "shared-feed / <job>", and the job as "shared-feed" when it was skipped.
    $jobs = @(gh api "repos/$Repository/actions/runs/$($Run.Id)/jobs?per_page=100" --paginate `
                  --jq '.jobs[] | [.name, .status] | @tsv' | ForEach-Object {
        $fields = $_ -split "`t"
        [PSCustomObject]@{ Name = $fields[0]; Status = $fields[1] }
    })
    foreach ($publishingJob in 'pack', 'shared-feed', 'github-releases') {
        $listed = @($jobs | Where-Object { $_.Name -eq $publishingJob -or $_.Name -like "$publishingJob / *" })
        if ($listed.Count -eq 0 -or @($listed | Where-Object { $_.Status -ne 'completed' }).Count -gt 0) { $publishingJob }
    }
}
