# Which CI runs cover a commit.
#
# The CI workflow (ci.yml) builds the solution and runs its tests. Neither reads the files in $FilesCiDoesNotTest:
# documentation, the DevScripts commands, and the rules and settings of development tools. So two commits that differ only
# in such files are the same to CI: its verdict on one holds for the other. A CI run covers a commit when it is a run of
# that commit, or of a commit that is the same to CI.
#
# Two things rest on this:
#   - The CI workflow tests a commit only when no earlier CI run covers it (Find-EarlierCiRunCoveringCommit.ps1).
#   - The release gate accepts a commit when a CI run that covers it has passed (Assert-CiPassedForCommit.ps1).
#
# Only a run of the full matrix covers anything. A run started by hand may test part of it (lib/CiTestJobs.ps1), and such a
# partial run counts for neither: it never passes, whatever it tested. It is told two ways. Its title starts with
# "Partial CI", which ci.yml gives every run started by hand with choices, and which is known from the moment the run is
# started. And its test jobs, once it has run them, are not those of the full matrix, which is checked by their names:
# a run whose test jobs aren't the full matrix's hasn't passed, whatever its title says.
#
# The functions read the clone of the repository that this file is in. It must have the commits asked about, with their
# history. They need gh, with read access to the repository's Actions (GH_TOKEN in a workflow).

# Wildcard patterns, matched with -like against a file's path from the root of the repository, so * also matches across
# folders. A file belongs here only when it is certain that neither the build of Compze.AllProjects.slnx nor its tests
# read it. Every other file is tested, whatever it is.
$FilesCiDoesNotTest = @(
    '*.md'               # Documentation. A package's README.md and CHANGELOG.md are read when it is packed, and CI packs nothing.
    '.claude/*'          # Claude's rules, skills and settings.
    'DevScripts/*.ps1'   # The DevScripts commands, none of which CI runs. The project file beside them is in the solution, so it is tested.
    'DevScripts/*.psm1'
    '.idea/*'            # The settings of editors and other development tools.
    '.vscode/*'
    '.serena/*'
    '.mcp.json'
    '.royder.json'       # Which solution Royder, the code-analysis MCP server, opens for this repository's files.
    '.github/scripts/AcknowledgedUnreleasedChanges.txt'  # Read only by the release scripts, never by the build or the tests.
    '*.DotSettings'
    '*.ncrunchsolution'
    '*.ncrunchproject'
    # DbPool, which Compze.AllProjects.slnx leaves out: Compze takes its packages from nuget, and .github/workflows/dbpool-ci.yml
    # tests it. Directory.Build.targets imports DbPool's client's build file only into a build that has the client as a project.
    'src/Compze.DbPool*'
    'test/Compze.DbPool*'
    'test/Compze.Tests.DbPool*'
    'Compze.DbPool.slnx'
    '.github/workflows/dbpool-ci.yml'
)

# What covers a commit is nearly always the commit before it, or one a few commits before. So only a commit's ancestors are
# looked at, and of them only this many of the nearest.
$AncestorsLookedAtForTheSameToCi = 100

$RepositoryRoot = git -C $PSScriptRoot rev-parse --show-toplevel

. "$PSScriptRoot/CiTestJobs.ps1"

function IsTestedByCi([string]$File) {
    foreach ($pattern in $FilesCiDoesNotTest) {
        if ($File -like $pattern) { return $false }
    }
    return $true
}

function FilesThatDifferBetween([string]$Commit, [string]$OtherCommit) {
    # --no-renames: finding renames compares the contents of files, which a clone made without them would have to download.
    # The CI workflow's clone is one.
    return @(git -C $RepositoryRoot -c core.quotePath=false diff --name-only --no-renames $Commit $OtherCommit)
}

function AreTheSameToCi([string]$Commit, [string]$OtherCommit) {
    $testedFilesThatDiffer = @(FilesThatDifferBetween $Commit $OtherCommit | Where-Object { IsTestedByCi $_ })
    return $testedFilesThatDiffer.Count -eq 0
}

# The commit itself, as its full id, then those of its nearest ancestors that are the same to CI as it, nearest first.
function GetCommitsTheSameToCiAs([string]$Commit) {
    $theCommitThenItsNearestAncestors = @(git -C $RepositoryRoot rev-list --max-count=$(1 + $AncestorsLookedAtForTheSameToCi) $Commit)
    return @($theCommitThenItsNearestAncestors | Where-Object { AreTheSameToCi $_ $Commit })
}

function GetCiRunsOf([string]$Repository, [string]$Commit) {
    $lines = @(gh api "repos/$Repository/actions/workflows/ci.yml/runs?head_sha=$Commit&per_page=100" `
                   --jq '.workflow_runs[] | [.id, .status, (.conclusion // ""), (.head_branch // ""), .html_url, .event, .display_title] | @tsv')
    foreach ($line in $lines) {
        $fields = $line -split "`t"
        [PSCustomObject]@{ Id = [long]$fields[0]; Commit = $Commit; Status = $fields[1]; Conclusion = $fields[2]; Branch = $fields[3]; Url = $fields[4]
                           Event = $fields[5]; Title = $fields[6] }
    }
}

function GetJobsOf([string]$Repository, $Run) {
    $lines = @(gh api "repos/$Repository/actions/runs/$($Run.Id)/jobs?per_page=100" --paginate `
                   --jq '.jobs[] | [.name, (.conclusion // "")] | @tsv')
    foreach ($line in $lines) {
        $fields = $line -split "`t"
        [PSCustomObject]@{ Name = $fields[0]; Conclusion = $fields[1] }
    }
}

function IsTestJob($Job) { $Job.Name -like 'Test (*' -or $Job.Name -like 'Windows Test (*' }

function IsStillRunning($Run) { $Run.Status -ne 'completed' }

# Whether the run was started by hand with choices, which ci.yml's run-name says in its title. Only such a run's title is
# looked at: a push's run is titled with its commit's message, which may start with anything.
function WasStartedAsAPartialRun($Run) { $Run.Event -eq 'workflow_dispatch' -and $Run.Title -like 'Partial CI*' }

# $null when the test jobs that ran are exactly those of the full matrix (lib/CiTestJobs.ps1). Otherwise how they differ.
function WhyTheTestJobsAreNotTheFullMatrix($TestJobsThatRan) {
    $theFullMatrix = @(GetTheNamesOfTheFullCiMatrix)
    $namesThatRan = @($TestJobsThatRan | ForEach-Object Name)
    $missing = @($theFullMatrix | Where-Object { $_ -notin $namesThatRan })
    $notInTheFullMatrix = @($namesThatRan | Where-Object { $_ -notin $theFullMatrix })
    if ($missing.Count -eq 0 -and $notInTheFullMatrix.Count -eq 0) { return $null }
    $why = "its test jobs are not the full matrix's, and only a full run counts as verification"
    if ($missing.Count -gt 0) { $why += ". Of the full matrix's $($theFullMatrix.Count), it didn't run: $($missing -join '; ')" }
    if ($notInTheFullMatrix.Count -gt 0) { $why += ". It ran, and the full matrix doesn't have: $($notInTheFullMatrix -join '; ')" }
    return $why
}

# $null when the run has passed: it ran the test jobs of the full matrix, and every one of its jobs succeeded. Otherwise
# why it hasn't. A run's conclusion alone doesn't tell: a run that an earlier run covered skips its test jobs and still
# concludes success, and a partial run concludes success when the part it ran passed.
function WhyTheRunHasNotPassed($Run, $Jobs) {
    if (IsStillRunning $Run) { return "still running" }
    if (WasStartedAsAPartialRun $Run) {
        return "is a partial run, started by hand to test part of the full matrix ('$($Run.Title)'), which never counts as verification"
    }
    $testJobsThatRan = @($Jobs | Where-Object { (IsTestJob $_) -and $_.Conclusion -ne 'skipped' })
    if ($testJobsThatRan.Count -eq 0) {
        return "skipped its test jobs, as CI does when an earlier CI run covers the commit"
    }
    $whyNotTheFullMatrix = WhyTheTestJobsAreNotTheFullMatrix $testJobsThatRan
    if ($null -ne $whyNotTheFullMatrix) { return $whyNotTheFullMatrix }
    $jobsThatDidNotSucceed = @($Jobs | Where-Object { $_.Conclusion -ne 'success' })
    if ($jobsThatDidNotSucceed.Count -gt 0) {
        $listed = ($jobsThatDidNotSucceed | ForEach-Object { "$($_.Name): $($_.Conclusion)" }) -join "; "
        return "$($jobsThatDidNotSucceed.Count) of its $($Jobs.Count) jobs did not succeed: $listed"
    }
    return $null
}
