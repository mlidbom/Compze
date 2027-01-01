Function C-Verify-ReleaseCommit {
    <#
    .SYNOPSIS
    Verifies the pushed Compze commit a release is to be made from: full CI on it, and one verdict.
    .DESCRIPTION
    Checks the pushed commit with the same gate as Create Releases (Assert-CiPassedForCommit.ps1). A full run that
    passed covers the commit itself and descendants that differ only in files CI ignores. If none passed, waits for
    a covering run in progress or starts full CI and checks that GitHub started it on the pushed commit.

    Reports the verdict and reads the build logs of the run that passed. Throws unless the full matrix passed and
    the builds reported no warnings.

    A server error from GitHub's API while waiting, such as an HTTP 502, doesn't end the wait unless it lasts for minutes.
    Once the run has completed, waits up to five minutes for GitHub's list of the commit's runs to show it as completed.
    .PARAMETER Branch
    The pushed branch to verify. Defaults to the branch in the checkout the module was imported from.
    .PARAMETER RunId
    A CI run already started, to wait for instead of starting one: such as after a wait that was interrupted.
    The verdict is for the commit that run tests.
    .EXAMPLE
    C-Verify-ReleaseCommit -Branch my-work-branch
    .EXAMPLE
    C-Verify-ReleaseCommit -RunId 47753221934
    #>
    [CmdletBinding(DefaultParameterSetName = 'Start')]
    param(
        [Parameter(ParameterSetName = 'Start')][string]$Branch,
        [Parameter(ParameterSetName = 'Resume', Mandatory)][ValidateRange(1, [long]::MaxValue)][long]$RunId)

    $ErrorActionPreference = 'Stop'
    $PSNativeCommandUseErrorActionPreference = $true
    . "$script:CompzeRoot/.github/scripts/lib/CiCoverage.ps1"
    $repository = 'mlidbom/Compze'
    $remote = "https://github.com/$repository.git"
    $resume = $PSCmdlet.ParameterSetName -eq 'Resume'
    if ($resume) {
        $commit = InvokeGitHubRead 'api', "repos/$repository/actions/runs/$RunId", '--jq', '.head_sha'
    } else {
        if (!$Branch) { $Branch = git -C $script:CompzeRoot symbolic-ref --short HEAD }
        $pushedRef = git ls-remote --exit-code $remote "refs/heads/$Branch"
        $commit = ($pushedRef -split "`t")[0]
    }
    git -C $script:CompzeRoot fetch --quiet --no-tags --no-write-fetch-head $remote $commit

    if (!$resume) {
        $verification = Get-CiVerification $repository $commit
        if ($verification.StillRunning) {
            $RunId = $verification.StillRunning.Id
        } elseif (!$verification.PassedRun) {
            Write-Host "No full run covering commit $commit has passed or is in progress. Starting CI on $Branch."
            $RunId = Start-FullCiRun $repository $Branch $commit
        }
    }
    if ($RunId) {
        Write-Host "Verifying release commit $commit, waiting for https://github.com/$repository/actions/runs/$RunId"
        Wait-CiRunCompletion $repository $RunId
        Wait-CompletedCiRunInList $repository $RunId
        $verification = Get-CiVerification $repository $commit
    }

    $verification.Report | ForEach-Object { Write-Host $_ }
    if (!$verification.PassedRun) { throw "Release commit $commit failed its CI verification." }
    $warningCount = Write-CiBuildWarnings $repository $verification.Jobs
    if ($warningCount) { throw "Release commit $commit failed verification because CI reported build warnings." }
    Write-Host "Release commit $commit is verified."
}

function Start-FullCiRun([string]$repository, [string]$Branch, [string]$commit) {
    $dispatch = gh workflow run ci.yml --repo $repository --ref $Branch
    $url = $dispatch | Where-Object { $_ -cmatch '^https://github\.com/mlidbom/Compze/actions/runs/[0-9]+$' }
    if (!$url) { throw "GitHub accepted the CI dispatch on $Branch but gh returned no run URL. Output: $dispatch" }
    $RunId = ([uri]$url).Segments[-1]
    $runCommit = Wait-DispatchedCiRunCommit $repository $RunId
    if ($runCommit -ne $commit) { throw "$url started on $runCommit. Expected $commit on $Branch." }
    return [long]$RunId
}

# The commit the run tests, once GitHub's API has the run: in the run's first seconds, it responds with HTTP 404.
function Wait-DispatchedCiRunCommit([string]$Repository, [long]$RunId) {
    $elapsed = [Diagnostics.Stopwatch]::StartNew()
    while ($true) {
        $commit = InvokeGitHubRead 'api', "repos/$Repository/actions/runs/$RunId", '--jq', '.head_sha' -NothingWhenNotFound
        if ($commit) { return $commit }
        if ($elapsed.Elapsed.TotalMinutes -ge 2) { throw "https://github.com/$Repository/actions/runs/$RunId did not appear within two minutes." }
        Start-Sleep -Seconds 3
    }
}

#gh run watch ends with an error when one of the many API calls it makes fails, such as on an HTTP 502 from GitHub,
#while the run goes on. So the watch is repeated until the run itself says it has completed. The status check tolerates
#a server error of about four and a half minutes, its 20 attempts: the wait is as long as a CI run, and ends on the first
#failure that isn't a server error.
function Wait-CiRunCompletion([string]$Repository, [long]$RunId) {
    $PSNativeCommandUseErrorActionPreference = $false
    while ($true) {
        gh run watch $RunId --repo $Repository --compact --interval 15 *> $null
        $status = InvokeGitHubRead 'run', 'view', $RunId, '--repo', $Repository, '--json', 'status', '--jq', '.status' -Attempts 20
        if ($status -eq 'completed') { return }
        Start-Sleep -Seconds 15
    }
}

# GitHub's list of a commit's runs, which Get-CiVerification reads, can lag behind the run itself: on 2027-01-01 it lacked a run
# that had just passed, and the commit failed its verification. Create Releases and CI on main look for the run in the same list,
# without waiting. So this waits for the list, rather than judge the run by its id, which would pass the failure on to them.
function Wait-CompletedCiRunInList([string]$Repository, [long]$RunId) {
    $run = Get-CiRun $Repository $RunId
    $minutes = 5
    $secondsBetweenReads = 5
    for ($seconds = 0; $seconds -le $minutes * 60; $seconds += $secondsBetweenReads) {
        $listed = Get-CommitCiRuns $Repository $run.Commit | Where-Object { $_.Id -eq $RunId -and !(Test-PendingCiRun $_) }
        if ($listed) { return }
        Start-Sleep -Seconds $secondsBetweenReads
    }
    throw "$($run.Url) completed with the conclusion $($run.Conclusion), but GitHub's list of the CI runs of commit $($run.Commit) " +
          "still lacks it, or has it as unfinished, after $minutes minutes. Create Releases reads the same list, so the commit isn't verified yet. " +
          "Run C-Verify-ReleaseCommit again later."
}

# Writes how many warnings the builds of a CI run's jobs reported, and each of them once, with the path of the job's checkout
# left out, and returns how many. Read from each job's log, where MSBuild writes each warning, and ends a build with how many it
# reported, "    0 Warning(s)": a job that builds nothing, such as Choose the test jobs, has none. Get-CiVerification
# leaves skipped jobs out because they have no logs. Throws
# when no job's log has that count: the warnings would go unseen.
function Write-CiBuildWarnings([string]$Repository, [object[]]$Jobs) {
    $warnings = [Collections.Generic.SortedSet[string]]::new([StringComparer]::Ordinal)
    $builds = 0
    $warningsCounted = 0
    foreach ($job in $Jobs) {
        $log = InvokeGitHubRead 'api', '--allow-escape-sequences', "repos/$Repository/actions/jobs/$($job.DatabaseId)/logs"
        foreach ($line in $log -split "`r?`n") {
            $text = $line -replace '^\d{4}-\d\d-\d\dT[\d:.]+Z ', ''
            if ($text -match '^\s+(\d+) Warning\(s\)$') {
                $builds++
                $warningsCounted += [int]$Matches[1]
            } elseif ($text -match ': warning [A-Z]+\d+: ') {
                $null = $warnings.Add((Remove-CheckoutPath $text.Trim()))
            }
        }
    }
    if ($builds -eq 0) { throw "No job's log says how many warnings its build reported: MSBuild's '0 Warning(s)' is missing, so the warnings can't be checked." }
    if ($warningsCounted -eq 0) {
        Write-Host "The $builds builds of CI reported no warnings."
    } else {
        $noun = if ($warningsCounted -eq 1) { 'warning' } else { 'warnings' }
        Write-Host "The $builds builds of CI reported $warningsCounted $noun, these $($warnings.Count) distinct:"
        foreach ($warning in $warnings) { Write-Host "  $warning" }
    }
    return $warningsCounted
}

# A line of a runner's log, without the folder of the job's checkout, which differs between Linux and Windows runners, and
# with forward slashes: so that the same warning reads the same from every job.
function Remove-CheckoutPath([string]$Line) {
    return ($Line -replace '(/home/runner/work|[A-Za-z]:\\a)[/\\][^/\\]+[/\\][^/\\]+[/\\]', '') -replace '\\', '/'
}
