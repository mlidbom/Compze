# Waits for the CI run that this CI run relies on, and takes its conclusion: passes when it passed, and fails, naming it,
# when it ended any other way, failed or cancelled, or when it is still running after -LongestWait.
#
# The CI workflow (ci.yml) skips its test jobs for a commit that an earlier CI run covers, when that run has passed or is
# still running (Find-EarlierCiRunCoveringCommit.ps1). Until 2026-12 a run that relied on one still running concluded success
# at once, whatever that run ended with, so the run list showed green for a tree that failed: run 44395870179, of commit
# 2ca8ae284, was green while run 44393908202, which it relied on, failed, and that hid a defect for seven hours on
# 2026-11-18. So such a run waits for that run in a job of its own, which runs this. Magnus, 2026-12-04, topic
# f3b6866051923c89245da8c8a42d21a3, accepted the cost: a runner held by a small job that reads the run now and then.
#
# The run's conclusion is enough to go by: the run waited for is a full run, never a partial one, and a full run concludes
# success only when its test jobs passed, or when the run it relied on had passed or, waited for, passed. The release gate
# (Assert-CiPassedForCommit.ps1) still requires a run that ran the tests itself.
#
# How long it waits, at most: 2 hours by default. The longest of the 60 CI runs before 2026-12-11 took 17 minutes from
# start to end, and each test job stops itself after 30, so 2 hours leaves room for a run whose jobs queue behind other
# runs' for GitHub's runners. It still ends a wait for a run that never ends, such as one GitHub never starts, as it left
# Create Releases run 48496268258 queued for good on 2026-12-10, so that it holds a runner no longer than that.
#
# Exits 0 when the run passed, 1 otherwise, saying why. Writes what it found to the run's summary (GITHUB_STEP_SUMMARY),
# when it runs in a workflow. Needs gh, with read access to the repository's Actions (GH_TOKEN in a workflow).
#
# Usage:
#   & .github/scripts/Wait-ForTheCiRunItReliesOn.ps1 -Repository mlidbom/Compze -RunId <the id of the run it relies on>

param(
    [Parameter(Mandatory)][string]$Repository,
    [Parameter(Mandatory)][long]$RunId,
    [TimeSpan]$TimeBetweenReads = [TimeSpan]::FromSeconds(30),
    [TimeSpan]$LongestWait = [TimeSpan]::FromHours(2)
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"
$PSNativeCommandUseErrorActionPreference = $true

. "$PSScriptRoot/lib/CiCoverage.ps1"

# A wait that lasts as long as a CI run tries each read again more often than the default, to outlast more of a disruption
# of GitHub's API (GitHubReads.ps1).
$attemptsOfEachRead = 20

function DescribeDuration([TimeSpan]$Duration) {
    if ($Duration.TotalMinutes -ge 1) { return "$([Math]::Round($Duration.TotalMinutes, 1)) min" }
    return "$([Math]::Round($Duration.TotalSeconds, 1)) s"
}

function Tell([string]$What) {
    Write-Host $What
    if ($env:GITHUB_STEP_SUMMARY) { $What >> $env:GITHUB_STEP_SUMMARY }
}

function Fail([string]$Why, [string]$WhatToDo) {
    Write-Host "::error::$Why"
    Write-Host $WhatToDo
    if ($env:GITHUB_STEP_SUMMARY) { $Why, $WhatToDo >> $env:GITHUB_STEP_SUMMARY }
    exit 1
}

$waited = [Diagnostics.Stopwatch]::StartNew()
if ($env:SCRIPT_SCENARIOS_PROBE_FOLDER) { "$(Get-Date -Format HH:mm:ss.fff) the wait's longest wait started: $LongestWait" | Add-Content (Join-Path $env:SCRIPT_SCENARIOS_PROBE_FOLDER "pwsh-$PID.log") }
$run = GetCiRun $Repository $RunId -Attempts $attemptsOfEachRead
$theRun = "CI run $($run.Url), of commit $($run.Commit) on $($run.Branch), which this run relies on,"
if (IsStillRunning $run) {
    Tell "$theRun is still running: this run waits for it, reading it every $(DescribeDuration $TimeBetweenReads), for at most $(DescribeDuration $LongestWait)."
}
while ((IsStillRunning $run) -and $waited.Elapsed -lt $LongestWait) {
    Start-Sleep -Milliseconds $TimeBetweenReads.TotalMilliseconds
    $run = GetCiRun $Repository $RunId -Attempts $attemptsOfEachRead
}

if (IsStillRunning $run) {
    Fail "$theRun is still running after $(DescribeDuration $LongestWait), the longest this run waits for it: this run fails." `
         "Rerun this job to wait for it again, or start a run of the commit by hand to test it: gh workflow run ci.yml --repo $Repository --ref <branch>"
}
if ($run.Conclusion -ne 'success') {
    Fail "$theRun concluded $($run.Conclusion): this run fails with it, as its commit is the same to CI." `
         "That run says why. Once what made it fail is fixed or gone, a new run tests the commit: push, or start a run by hand: gh workflow run ci.yml --repo $Repository --ref <branch>"
}
Tell "$theRun passed: so does this run, as its commit is the same to CI."
