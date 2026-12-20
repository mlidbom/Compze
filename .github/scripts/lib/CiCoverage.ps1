# Which CI runs cover a commit.
#
# The CI workflow (ci.yml) builds the solution and runs its tests. Neither reads the files in $CiIgnoredPaths:
# documentation, and the rules and settings of development tools. The DevScripts commands aren't among them: the release
# scripts' specifications run C-Prepare-Release and C-SimulateRelease. So two commits that differ only
# in such files are the same to CI: its verdict on one holds for the other. A CI run covers a commit when it is a run of
# that commit, or of a commit that is the same to CI.
#
# Two things rest on this:
#   - The CI workflow tests a commit only when no earlier CI run covers it (Find-EarlierCiRunCoveringCommit.ps1), and waits
#     for such a run that is still running (Wait-ForTheCiRunItReliesOn.ps1).
#   - The release gate accepts a commit when a CI run that covers it has passed (Assert-CiPassedForCommit.ps1).
#     C-Verify-ReleaseCommit checks the same condition before starting CI and checks the warnings of the run that passed.
#
# Only a run of the full matrix covers anything. A run started by hand may test part of it (lib/CiTestJobs.ps1), and such a
# partial run counts for neither: it never passes, whatever it tested. Two checks identify a partial run. Its title starts with
# "Partial CI", which ci.yml gives every run started by hand with choices, and which is known from the moment the run is
# started. And its test jobs, once it has run them, are not those of the full matrix, which is checked by their names:
# a run whose test jobs aren't the full matrix's hasn't passed, whatever its title says.
#
# The functions read the clone of the repository that this file is in. It must have the requested commits, with their
# history. They need gh, with read access to the repository's Actions (GH_TOKEN in a workflow), whose reads they retry
# on a server error (GitHubReads.ps1).

# Wildcard patterns, matched with -like against a file's path from the root of the repository, so * also matches across
# folders. A file belongs here only when it is certain that neither the build of Compze.AllProjects.slnx nor its tests
# read it. Every other file is tested, whatever it is.
$CiIgnoredPaths = @(
    '*.md'               # Documentation. A package's README.md and CHANGELOG.md are read when it is packed, and CI packs nothing.
    '.claude/*'          # Claude's rules, skills and settings.
    '.idea/*'            # The settings of editors and other development tools.
    '.vscode/*'
    '.serena/*'
    '.mcp.json'
    '.royder.json'       # Which solution Royder, the code-analysis MCP server, opens for this repository's files.
    '*.DotSettings'
    '*.ncrunchsolution'
    '*.ncrunchproject'
)

# What covers a commit is nearly always the commit before it, or one a few commits before. So only a commit's ancestors are
# examined, and of them only this many of the nearest.
$MaxCiComparisonAncestors = 100

$RepositoryRoot = git -C $PSScriptRoot rev-parse --show-toplevel

. "$PSScriptRoot/CiTestJobs.ps1"
. "$PSScriptRoot/GitHubReads.ps1"

function Test-CiInput([string]$File) {
    foreach ($pattern in $CiIgnoredPaths) {
        if ($File -like $pattern) { return $false }
    }
    return $true
}

function Get-ChangedFiles([string]$Commit, [string]$OtherCommit) {
    # --no-renames: finding renames compares the contents of files, which a clone made without them would have to download.
    # The CI workflow's clone is one.
    return @(git -C $RepositoryRoot -c core.quotePath=false diff --name-only --no-renames $Commit $OtherCommit)
}

function Test-CiEquivalence([string]$Commit, [string]$OtherCommit) {
    $changedCiInputs = @(Get-ChangedFiles $Commit $OtherCommit | Where-Object { Test-CiInput $_ })
    return $changedCiInputs.Count -eq 0
}

# The commit itself, as its full id, then those of its nearest ancestors that are the same to CI as it, nearest first.
function Get-CiEquivalentCommits([string]$Commit) {
    $commitAndAncestors = @(git -C $RepositoryRoot rev-list --max-count=$(1 + $MaxCiComparisonAncestors) $Commit)
    return @($commitAndAncestors | Where-Object { Test-CiEquivalence $_ $Commit })
}

function Get-CommitCiRuns([string]$Repository, [string]$Commit) {
    $lines = @(InvokeGitHubRead 'api', "repos/$Repository/actions/workflows/ci.yml/runs?head_sha=$Commit&per_page=100",
                   '--jq', ".workflow_runs[] | $CiRunTsvFilter")
    foreach ($line in $lines) { ConvertFrom-CiRunTsv $line }
}

# The current CI run. A server error triggers a retry, with up to $Attempts attempts in all
# (GitHubReads.ps1).
function Get-CiRun([string]$Repository, [long]$RunId, [int]$Attempts = 5) {
    ConvertFrom-CiRunTsv (InvokeGitHubRead 'api', "repos/$Repository/actions/runs/$RunId", '--jq', $CiRunTsvFilter -Attempts $Attempts)
}

# What the functions read of a run that GitHub's API lists, as a jq filter that writes it on one line, and the run read from
# that line.
$CiRunTsvFilter = '[.id, .head_sha, .status, (.conclusion // ""), (.head_branch // ""), .html_url, .event, .display_title] | @tsv'

function ConvertFrom-CiRunTsv([string]$Line) {
    $fields = $Line -split "`t"
    [PSCustomObject]@{ Id = [long]$fields[0]; Commit = $fields[1]; Status = $fields[2]; Conclusion = $fields[3]; Branch = $fields[4]
                       Url = $fields[5]; Event = $fields[6]; Title = $fields[7] }
}

function Get-CiRunJobs([string]$Repository, $Run) {
    $lines = @(InvokeGitHubRead 'api', "repos/$Repository/actions/runs/$($Run.Id)/jobs?per_page=100", '--paginate',
                   '--jq', '.jobs[] | [.name, (.conclusion // ""), .id] | @tsv')
    foreach ($line in $lines) {
        $fields = $line -split "`t"
        [PSCustomObject]@{ Name = $fields[0]; Conclusion = $fields[1]; DatabaseId = $fields[2] }
    }
}

function Test-CiTestJob($Job) { $Job.Name -like 'Test (*' -or $Job.Name -like 'Windows Test (*' }

function Test-PendingCiRun($Run) { $Run.Status -ne 'completed' }

# Whether the run was started by hand with choices, which ci.yml's run-name says in its title. Only such a run's title is
# looked at: a push's run is titled with its commit's message, which may start with anything.
function Test-PartialCiRun($Run) { $Run.Event -eq 'workflow_dispatch' -and $Run.Title -like 'Partial CI*' }

# $null when the test jobs that ran are exactly those of the full matrix (lib/CiTestJobs.ps1). Otherwise how they differ.
function Find-CiMatrixMismatch($ExecutedTestJobs) {
    $fullMatrix = @(GetTheNamesOfTheFullCiMatrix)
    $executedJobNames = @($ExecutedTestJobs | ForEach-Object Name)
    $missing = @($fullMatrix | Where-Object { $_ -notin $executedJobNames })
    $unexpectedJobNames = @($executedJobNames | Where-Object { $_ -notin $fullMatrix })
    if ($missing.Count -eq 0 -and $unexpectedJobNames.Count -eq 0) { return $null }
    $mismatchReason = "its test jobs are not the full matrix's, and only a full run counts as verification"
    if ($missing.Count -gt 0) { $mismatchReason += ". Of the full matrix's $($fullMatrix.Count), it didn't run: $($missing -join '; ')" }
    if ($unexpectedJobNames.Count -gt 0) { $mismatchReason += ". It ran, and the full matrix doesn't have: $($unexpectedJobNames -join '; ')" }
    return $mismatchReason
}

# $null when the run has passed: it ran the test jobs of the full matrix, and every one of its jobs that ran succeeded.
# Otherwise why it hasn't. The conclusion alone is insufficient because a run that an earlier run covered skips its test jobs and
# still concludes success, and a partial run concludes success when the part it ran passed.
#
# A skipped job is no failure: a run that tests skips its wait for the run it relies on, and the test jobs it must run are
# those of the full matrix, which it is held to above.
function Find-CiVerificationFailure($Run, $Jobs) {
    if (Test-PendingCiRun $Run) { return "still running" }
    if (Test-PartialCiRun $Run) {
        return "is a partial run, started by hand to test part of the full matrix ('$($Run.Title)'), which never counts as verification"
    }
    $executedTestJobs = @($Jobs | Where-Object { (Test-CiTestJob $_) -and $_.Conclusion -ne 'skipped' })
    if ($executedTestJobs.Count -eq 0) {
        return "skipped its test jobs, as CI does when an earlier CI run covers the commit"
    }
    $matrixMismatch = Find-CiMatrixMismatch $executedTestJobs
    if ($null -ne $matrixMismatch) { return $matrixMismatch }
    $jobsThatDidNotSucceed = @($Jobs | Where-Object { $_.Conclusion -notin 'success', 'skipped' })
    if ($jobsThatDidNotSucceed.Count -gt 0) {
        $listed = ($jobsThatDidNotSucceed | ForEach-Object { "$($_.Name): $($_.Conclusion)" }) -join "; "
        return "$($jobsThatDidNotSucceed.Count) of its $($Jobs.Count) jobs did not succeed: $listed"
    }
    return $null
}

# The release gate's verdict, including the jobs whose build logs C-Verify-ReleaseCommit must check.
# A full run still in progress is worth waiting for only when no run has passed yet.
function Get-CiVerification([string]$Repository, [string]$CommitSha) {
    $equivalentCommits = @(Get-CiEquivalentCommits $CommitSha)
    $targetCommit = $equivalentCommits[0]
    $stillRunning = $null
    $verificationFailures = [System.Collections.Generic.List[string]]::new()
    foreach ($commit in $equivalentCommits) {
        $description = "commit $commit"
        if ($commit -ne $targetCommit) { $description += ", which is the same to CI as commit $targetCommit" }
        foreach ($run in Get-CommitCiRuns $Repository $commit) {
            $jobs = @(if (-not (Test-PendingCiRun $run)) { Get-CiRunJobs $Repository $run })
            $verificationFailure = Find-CiVerificationFailure $run $jobs
            if ($null -eq $verificationFailure) {
                $executedJobs = @($jobs | Where-Object { $_.Conclusion -ne 'skipped' })
                $testJobCount = @($executedJobs | Where-Object { Test-CiTestJob $_ }).Count
                return [pscustomobject]@{
                    PassedRun = $run
                    Jobs = $executedJobs
                    StillRunning = $null
                    Report = "CI passed on $description`: all $($executedJobs.Count) jobs that $($run.Url) ran succeeded, $testJobCount of them test jobs."
                }
            }
            if (!$stillRunning -and (Test-PendingCiRun $run) -and !(Test-PartialCiRun $run)) { $stillRunning = $run }
            $verificationFailures.Add("  $($run.Url) ($($run.Branch)), of $description`: $verificationFailure")
        }
    }

    $report = if ($verificationFailures.Count -eq 0) {
        "No CI run covers commit $targetCommit."
    } else {
        "No CI run that covers commit $targetCommit has passed."
        $verificationFailures
    }
    [pscustomobject]@{ PassedRun = $null; Jobs = @(); StillRunning = $stillRunning; Report = $report }
}
