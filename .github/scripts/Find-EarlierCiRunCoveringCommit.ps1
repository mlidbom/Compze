# Reports to the CI workflow (ci.yml) whether to test the commit it was started for: it does unless an earlier CI run covers the
# commit, and has passed or is still running. When the run it then relies on is still running, it names that run, which
# the workflow waits for, taking its conclusion (Wait-ForTheCiRunItReliesOn.ps1).
#
# A CI run covers a commit when it is a run of that commit, or of a commit that differs from it only in files CI doesn't
# test, such as documentation: lib/CiCoverage.ps1 says which files, and why its verdict then holds for both. So a push that
# changes nothing CI tests starts no test jobs, and neither does a commit that CI already runs under another branch.
#
# A covering run that failed doesn't count: the commit is then tested again, as it was before CI skipped anything.
# A covering run that is still running does count, although it may yet fail: the workflow waits for it, and fails with it.
# Until 2026-12 it didn't wait, and a run that relied on one still running showed green at once, whatever that run ended
# with. A covering run that has passed is relied on before one still running, wherever each is in the history: it needs no
# wait.
#
# A partial run, started by hand to test part of the full matrix, covers nothing, passed or still running. A running one
# is identified by its title. For a completed run, lib/CiCoverage.ps1 also checks its test jobs.
#
# Only earlier runs are considered, those with a lower id than this run's. Of all the runs that cover one another, the
# earliest then finds none and tests, so some run always does, and no two runs wait for each other. The one race is an
# earlier run that the API doesn't list yet, in its first seconds: that costs a run too many, never one too few.
#
# Writes to the step's outputs (GITHUB_OUTPUT), when it runs in a workflow:
#   - found: true when an earlier run covers the commit, so that the workflow skips its test jobs; false otherwise.
#   - run-to-wait-for: the id of that run when it is still running; empty when it has passed, or when none was found.
# And what it found to the run's summary (GITHUB_STEP_SUMMARY).
#
# Usage:
#   & .github/scripts/Find-EarlierCiRunCoveringCommit.ps1 -Repository mlidbom/Compze -CommitSha <commit> -RunId <this run's id>

param(
    [Parameter(Mandatory)][string]$Repository,
    [Parameter(Mandatory)][string]$CommitSha,
    [Parameter(Mandatory)][long]$RunId
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"
$PSNativeCommandUseErrorActionPreference = $true

. "$PSScriptRoot/lib/CiCoverage.ps1"

$equivalentCommits = @(Get-CiEquivalentCommits $CommitSha)
$targetCommit = $equivalentCommits[0]

function Test-CiRunPassed($Run) { $null -eq (Find-CiVerificationFailure $Run @(Get-CiRunJobs $Repository $Run)) }

# The earliest covering run that has passed, of the nearest commit that has one. Otherwise the earliest still running, of the
# nearest commit that has one. Otherwise $null.
function Find-EarlierCoveringRun {
    $earliestPendingRun = $null
    foreach ($commit in $equivalentCommits) {
        $earlierRuns = @(Get-CommitCiRuns $Repository $commit | Where-Object { $_.Id -lt $RunId -and -not (Test-PartialCiRun $_) } | Sort-Object Id)
        foreach ($run in $earlierRuns) {
            if (-not (Test-PendingCiRun $run)) {
                if (Test-CiRunPassed $run) { return $run }
            } elseif ($null -eq $earliestPendingRun) {
                $earliestPendingRun = $run
            }
        }
    }
    return $earliestPendingRun
}

function Format-CoveringRun($Run) {
    $coverageDescription = if ($Run.Commit -eq $targetCommit) { "An earlier CI run of commit $targetCommit" }
                    else { "Commit $targetCommit is the same to CI as commit $($Run.Commit), and an earlier CI run of that commit" }
    if (Test-PendingCiRun $Run) {
        return "$coverageDescription is still running: $($Run.Url). The commit is not tested again: this run waits for that run, and takes its conclusion."
    }
    return "$coverageDescription passed: $($Run.Url). The commit is not tested again."
}

function Write-CiSummary([string]$Message) {
    Write-Host $Message
    if ($env:GITHUB_STEP_SUMMARY) { $Message >> $env:GITHUB_STEP_SUMMARY }
}

$earlierRun = Find-EarlierCoveringRun
$found = $null -ne $earlierRun
$pendingRunId = if ($found -and (Test-PendingCiRun $earlierRun)) { $earlierRun.Id } else { '' }

if ($found) { Write-CiSummary (Format-CoveringRun $earlierRun) }
else { Write-CiSummary "No earlier CI run that passed or is still running covers commit ${targetCommit}: it is tested now." }

if ($env:GITHUB_OUTPUT) {
    "found=$("$found".ToLowerInvariant())" >> $env:GITHUB_OUTPUT
    "run-to-wait-for=$pendingRunId" >> $env:GITHUB_OUTPUT
}
