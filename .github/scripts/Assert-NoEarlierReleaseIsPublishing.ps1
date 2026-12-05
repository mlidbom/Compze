# Fails while an earlier Create Releases run hasn't finished publishing: while its pack, shared-feed or github-releases job
# is unfinished. lib/ReleaseRunsStillPublishing.ps1 says why a release packed meanwhile would go wrong.
#
# Used by the Create Releases workflow's pack job, before it builds. Earlier means created earlier: of two runs started
# together, the earlier publishes and the later refuses. A dry run, a run of create-releases-dry-run.yml, publishes
# nothing, so no run waits for one; one waits for every Create Releases run created before it. C-Prepare-Release and
# C-SimulateRelease refuse by the same check, while any Create Releases run is publishing.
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
. "$PSScriptRoot/lib/ReleaseRunsStillPublishing.ps1"

$publishing = @(GetReleaseRunsStillPublishing $Repository -CreatedBeforeRunId $RunId)
if ($publishing.Count -eq 0) { exit 0 }
Write-Host "An earlier release hasn't finished publishing, so this release stops here: packed now, it would take that release's versions for its own."
$publishing | ForEach-Object { Write-Host "  $_" }
Write-Host "Its shared-feed and github-releases jobs take minutes. Start this release again once they have succeeded."
exit 1
