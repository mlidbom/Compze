Function C-Run-FullCI {
    <#
    .SYNOPSIS
    Starts full CI on a pushed Compze branch and waits for the release gate's verdict.
    .DESCRIPTION
    Uses the run URL returned by gh workflow run. Checks that GitHub started that run on the
    branch's pushed commit, waits quietly, then reports the run URL, any failed jobs,
    and the verdict from Assert-CiPassedForCommit.ps1.
    A failure of GitHub's API while waiting, such as an HTTP 502, doesn't end the wait.
    .PARAMETER Branch
    The pushed branch to verify. Defaults to the branch in the checkout the module was imported from.
    .PARAMETER RunId
    A CI run already started, to wait for instead of starting one: such as after a wait that was interrupted.
    The verdict is for the commit that run tests.
    .EXAMPLE
    C-Run-FullCI -Branch my-work-branch
    .EXAMPLE
    C-Run-FullCI -RunId 47753221934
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

    WaitForCiRunToComplete $repository $RunId
    Write-Host "CI run: $url"
    $finished = InvokeGitHubRead 'run', 'view', $RunId, '--repo', $repository, '--json', 'jobs' | ConvertFrom-Json
    foreach ($job in $finished.jobs) {
        if ($job.conclusion -notin 'success', 'skipped') { Write-Host "  $($job.name): $($job.conclusion)" }
    }
    & "$script:CompzeRoot/.github/scripts/Assert-CiPassedForCommit.ps1" -Repository $repository -CommitSha $commit
    if ($LASTEXITCODE -ne 0) { throw "CI did not verify $commit. See the release gate's verdict above." }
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
