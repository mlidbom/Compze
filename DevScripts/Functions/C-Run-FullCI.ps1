function C-Run-FullCI {
    <#
    .SYNOPSIS
    Starts full CI on a pushed Compze branch and waits for the release gate's verdict.
    .DESCRIPTION
    Uses the run URL returned by gh workflow run. Checks that GitHub started that run on the
    branch's pushed commit, waits quietly, then reports the run URL, any failed jobs,
    and the verdict from Assert-CiPassedForCommit.ps1.
    .PARAMETER Branch
    The pushed branch to verify. Defaults to the branch in the checkout the module was imported from.
    .EXAMPLE
    C-Run-FullCI -Branch my-work-branch
    #>
    [CmdletBinding()]
    param([string]$Branch)

    $ErrorActionPreference = 'Stop'
    $PSNativeCommandUseErrorActionPreference = $true
    $repository = 'mlidbom/Compze'
    if (!$Branch) { $Branch = git -C $script:CompzeRoot symbolic-ref --short HEAD }
    $remote = "https://github.com/$repository.git"
    $pushedRef = git ls-remote --exit-code $remote "refs/heads/$Branch"
    $commit = ($pushedRef -split "`t")[0]
    git -C $script:CompzeRoot fetch --quiet --no-tags --no-write-fetch-head $remote $commit

    $dispatch = gh workflow run ci.yml --repo $repository --ref $Branch
    $url = $dispatch | Where-Object { $_ -cmatch '^https://github\.com/mlidbom/Compze/actions/runs/[0-9]+$' }
    if (!$url) { throw "GitHub accepted the CI dispatch on $Branch but gh returned no run URL. Output: $dispatch" }
    $runId = ([uri]$url).Segments[-1]
    $runCommit = WaitForDispatchedCiRun $repository $runId
    if ($runCommit -ne $commit) { throw "$url started on $runCommit. Expected $commit on $Branch." }

    gh run watch $runId --repo $repository --compact --interval 15 > $null
    Write-Host "CI run: $url"
    $finished = gh run view $runId --repo $repository --json jobs | ConvertFrom-Json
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
