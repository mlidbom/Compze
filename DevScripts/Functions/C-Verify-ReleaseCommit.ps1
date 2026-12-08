Function C-Verify-ReleaseCommit {
    <#
    .SYNOPSIS
    Verifies the pushed Compze commit a release is to be made from: full CI on it, and one verdict.
    .DESCRIPTION
    Starts full CI on the branch's pushed commit, which builds and tests the whole pluggable-component matrix on Linux and
    Windows, including a Release build. Nothing runs on this machine or on threadripper: CI covers it all.

    Uses the run URL returned by gh workflow run, and checks that GitHub started that run on the branch's pushed commit.
    Waits quietly, then reports the run URL, each job that didn't succeed, the release gate's verdict
    (Assert-CiPassedForCommit.ps1, which Create Releases checks too), and the warnings CI's builds reported, of which a
    release has none. Throws unless both pass.

    A failure of GitHub's API while waiting, such as an HTTP 502, doesn't end the wait.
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
    . "$script:CompzeRoot/.github/scripts/lib/GitHubReads.ps1"
    $repository = 'mlidbom/Compze'
    if ($PSCmdlet.ParameterSetName -eq 'Resume') {
        $url = "https://github.com/$repository/actions/runs/$RunId"
        $commit = InvokeGitHubRead 'api', "repos/$repository/actions/runs/$RunId", '--jq', '.head_sha'
        git -C $script:CompzeRoot fetch --quiet --no-tags --no-write-fetch-head "https://github.com/$repository.git" $commit
    } else {
        if (!$Branch) { $Branch = git -C $script:CompzeRoot symbolic-ref --short HEAD }
        $remote = "https://github.com/$repository.git"
        $pushedRef = git ls-remote --exit-code $remote "refs/heads/$Branch"
        $commit = ($pushedRef -split "`t")[0]
        git -C $script:CompzeRoot fetch --quiet --no-tags --no-write-fetch-head $remote $commit

        $dispatch = gh workflow run ci.yml --repo $repository --ref $Branch
        $url = $dispatch | Where-Object { $_ -cmatch '^https://github\.com/mlidbom/Compze/actions/runs/[0-9]+$' }
        if (!$url) { throw "GitHub accepted the CI dispatch on $Branch but gh returned no run URL. Output: $dispatch" }
        $RunId = ([uri]$url).Segments[-1]
        $runCommit = WaitForDispatchedCiRun $repository $RunId
        if ($runCommit -ne $commit) { throw "$url started on $runCommit. Expected $commit on $Branch." }
    }
    Write-Host "Verifying release commit $commit, by CI run $url"

    WaitForCiRunToComplete $repository $RunId
    $finished = InvokeGitHubRead 'run', 'view', $RunId, '--repo', $repository, '--json', 'jobs' | ConvertFrom-Json
    foreach ($job in $finished.jobs) {
        if ($job.conclusion -notin 'success', 'skipped') { Write-Host "  $($job.name): $($job.conclusion)" }
    }
    & "$script:CompzeRoot/.github/scripts/Assert-CiPassedForCommit.ps1" -Repository $repository -CommitSha $commit
    $ciPassed = $LASTEXITCODE -eq 0
    $warningCount = ReportTheWarningsCiBuildsReported $repository $finished.jobs
    if (!$ciPassed -or $warningCount) { throw "Release commit $commit failed its verification: see above." }
    Write-Host "Release commit $commit is verified."
}

function WaitForDispatchedCiRun([string]$Repository, [long]$RunId) {
    $PSNativeCommandUseErrorActionPreference = $false
    $url = "https://github.com/$Repository/actions/runs/$RunId"
    $elapsed = [Diagnostics.Stopwatch]::StartNew()
    while ($true) {
        $response = gh api "repos/$Repository/actions/runs/$RunId" --jq '.head_sha' 2>&1
        if ($LASTEXITCODE -eq 0) { return $response }
        if ("$response" -notmatch '\bHTTP 404\b') { throw "Could not read ${Url}: $response" }
        if ($elapsed.Elapsed.TotalMinutes -ge 2) { throw "$Url did not appear within two minutes. $response" }
        Start-Sleep -Seconds 3
    }
}

#gh run watch ends with an error when one of the many API calls it makes fails, such as on an HTTP 502 from GitHub,
#while the run goes on. So the watch is repeated until the run itself says it has completed.
function WaitForCiRunToComplete([string]$Repository, [long]$RunId) {
    $PSNativeCommandUseErrorActionPreference = $false
    $failedReadsInARow = 0
    while ($true) {
        gh run watch $RunId --repo $Repository --compact --interval 15 *> $null
        $status = gh run view $RunId --repo $Repository --json status --jq '.status' 2>&1
        if ($LASTEXITCODE -ne 0) {
            if (++$failedReadsInARow -ge 20) { throw "Could not read https://github.com/$Repository/actions/runs/$RunId 20 times in a row: $status" }
        } elseif ($status -eq 'completed') { return }
        else { $failedReadsInARow = 0 }
        Start-Sleep -Seconds 15
    }
}

# Writes how many warnings the builds of a CI run's jobs reported, and each of them once, with the path of the job's checkout
# left out, and returns how many. Read from each job's log, where MSBuild writes each warning, and ends a build with how many it
# reported, "    0 Warning(s)": a job that builds nothing, such as Choose the test jobs, has none. Throws when no job's log has
# that count: the warnings would go unseen.
function ReportTheWarningsCiBuildsReported([string]$Repository, [object[]]$Jobs) {
    $warnings = [Collections.Generic.SortedSet[string]]::new([StringComparer]::Ordinal)
    $builds = 0
    $warningsCounted = 0
    foreach ($job in $Jobs) {
        $log = InvokeGitHubRead 'api', '--allow-escape-sequences', "repos/$Repository/actions/jobs/$($job.databaseId)/logs"
        foreach ($line in $log -split "`r?`n") {
            $text = $line -replace '^\d{4}-\d\d-\d\dT[\d:.]+Z ', ''
            if ($text -match '^\s+(\d+) Warning\(s\)$') {
                $builds++
                $warningsCounted += [int]$Matches[1]
            } elseif ($text -match ': warning [A-Z]+\d+: ') {
                $null = $warnings.Add((WithoutTheCheckoutsPath $text.Trim()))
            }
        }
    }
    if ($builds -eq 0) { throw "No job's log says how many warnings its build reported: MSBuild's '0 Warning(s)' is missing, so the warnings can't be checked." }
    if ($warningsCounted -eq 0) {
        Write-Host "The $builds builds of CI reported no warnings."
    } else {
        Write-Host "The $builds builds of CI reported $warningsCounted warnings, these $($warnings.Count) distinct:"
        foreach ($warning in $warnings) { Write-Host "  $warning" }
    }
    return $warningsCounted
}

# A line of a runner's log, without the folder of the job's checkout, which differs between Linux and Windows runners, and
# with forward slashes: so that the same warning reads the same from every job.
function WithoutTheCheckoutsPath([string]$Line) {
    return ($Line -replace '(/home/runner/work|[A-Za-z]:\\a)[/\\][^/\\]+[/\\][^/\\]+[/\\]', '') -replace '\\', '/'
}
