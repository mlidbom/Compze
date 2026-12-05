# Fails while an earlier Create Releases run (publish-nuget.yml) hasn't finished publishing: while its pack, shared-feed or
# github-releases job is unfinished. Until those are done, the earlier release's versions are on no public feed, or have
# no release tag yet, and a release packed meanwhile would take them for its own: it would publish them again, built from
# its own commit. From the shared-feed job on, lib/ReleaseSelection.ps1 refuses too, by what the feeds and the tags show;
# before the earlier release publishes anything, only its run tells.
#
# The earlier run's nuget-org, prune and website jobs don't count: no release waits for nuget.org (lib/PublicFeeds.ps1),
# which nuget-org pushes to and prune waits for, and a failed nuget-org job is rerun on its own.
#
# Used by the Create Releases workflow's pack job, before it builds. Earlier means created earlier: of two runs started
# together, the earlier publishes and the later refuses. A dry run, a run of create-releases-dry-run.yml, publishes
# nothing, so no run waits for one; one waits for every Create Releases run created before it.
#
# Exits 0 when no earlier run is publishing, 1 otherwise, saying which. Needs gh, with read access to the repository's
# Actions (GH_TOKEN in a workflow).
#
# Usage:
#   & .github/scripts/Assert-NoEarlierReleaseIsPublishing.ps1 -Repository mlidbom/Compze -RunId <the id of this run>

param(
    [Parameter(Mandatory)][string]$Repository,
    [Parameter(Mandatory)][long]$RunId
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"
$PSNativeCommandUseErrorActionPreference = $true

$publishingJobs = @('pack', 'shared-feed', 'github-releases')

function GetUnfinishedEarlierRuns([DateTimeOffset]$CreatedBefore) {
    # The Create Releases runs created before this one that haven't completed, the newest first.
    $lines = @(gh api "repos/$Repository/actions/workflows/publish-nuget.yml/runs?per_page=50" `
                   --jq '.workflow_runs[] | select(.status != "completed") | [.id, .run_number, .created_at, .html_url] | @tsv')
    foreach ($line in $lines) {
        $fields = $line -split "`t"
        if ([long]$fields[0] -eq $RunId -or [DateTimeOffset]$fields[2] -ge $CreatedBefore) { continue }
        [PSCustomObject]@{ Id = [long]$fields[0]; Number = $fields[1]; Url = $fields[3] }
    }
}

function GetUnfinishedPublishingJobs($Run) {
    # Those of the run's pack, shared-feed and github-releases jobs that haven't completed. GitHub lists a job only once it has
    # started, so one it doesn't list hasn't finished either. shared-feed calls a reusable workflow: GitHub lists its jobs
    # as "shared-feed / <job>", and the job as "shared-feed" when it was skipped.
    $jobs = @(gh api "repos/$Repository/actions/runs/$($Run.Id)/jobs?per_page=100" --paginate `
                  --jq '.jobs[] | [.name, .status] | @tsv' | ForEach-Object {
        $fields = $_ -split "`t"
        [PSCustomObject]@{ Name = $fields[0]; Status = $fields[1] }
    })
    foreach ($publishingJob in $publishingJobs) {
        $listed = @($jobs | Where-Object { $_.Name -eq $publishingJob -or $_.Name -like "$publishingJob / *" })
        if ($listed.Count -eq 0 -or @($listed | Where-Object { $_.Status -ne 'completed' }).Count -gt 0) { $publishingJob }
    }
}

$thisRunCreatedAt = [DateTimeOffset](gh api "repos/$Repository/actions/runs/$RunId" --jq '.created_at')
$publishing = @(foreach ($run in GetUnfinishedEarlierRuns $thisRunCreatedAt) {
    $unfinishedJobs = @(GetUnfinishedPublishingJobs $run)
    if ($unfinishedJobs.Count -gt 0) { "  Create Releases run #$($run.Number), $($run.Url): its $($unfinishedJobs -join ', ') job(s) haven't finished." }
})

if ($publishing.Count -eq 0) { exit 0 }
Write-Host "An earlier release hasn't finished publishing, so this release stops here: packed now, it would take that release's versions for its own."
$publishing | ForEach-Object { Write-Host $_ }
Write-Host "Its shared-feed and github-releases jobs take minutes. Start this release again once they have succeeded."
exit 1
