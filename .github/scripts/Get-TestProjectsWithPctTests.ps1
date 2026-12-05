# Writes the folder of each project of a solution that has [PCT] tests, one per line, relative to the repository's root:
# the test projects a CI test job runs when another job of its operating system runs every test project
# (lib/CiTestJobs.ps1 says why).
#
# A [PCT] test runs once for each combination of pluggable components in the job's combinations file. A test outside [PCT]
# can't reach the job's components, so it runs the same in every job, and one job of each operating system runs it. That
# goes for [PCTSerializer] tests too: they run both serializers whatever the job's combinations.
#
# A project has [PCT] tests when one of its source files that git tracks applies [PCT], or [PCTAttribute], at the start of
# a line. A mention in a comment or a string doesn't count. An attribute that derives from PCTAttribute under another name,
# of which there is none, would not be found, and its tests would run only in the jobs that run every test project.
#
# Fails when it finds none: a job that ran no test would look like a green one.
#
# Usage:
#   pwsh .github/scripts/Get-TestProjectsWithPctTests.ps1

param(
    [string]$Solution = 'Compze.AllProjects.slnx'
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$repositoryRoot = (Resolve-Path "$PSScriptRoot/../..").Path
$appliesPct = '^[[:space:]]*\[([^]]*,[[:space:]]*)?PCT(Attribute)?[[:space:]]*[](,]'

$filesApplyingPct = @(git -C $repositoryRoot grep -l -E $appliesPct -- '*.cs')
if ($LASTEXITCODE -gt 1) { throw "git grep failed with exit code $LASTEXITCODE." }

$projectFolders = @(([xml](Get-Content -Raw -LiteralPath (Join-Path $repositoryRoot $Solution))).SelectNodes('//Project') |
    ForEach-Object { $_.GetAttribute('Path') } |
    Where-Object { $_ -like '*.csproj' } |
    ForEach-Object { (Split-Path -Parent $_) -replace '\\', '/' } |
    Select-Object -Unique)

# A file belongs to the project whose folder holds it most nearly.
function ProjectFolderOf([string]$File) {
    $projectFolders | Where-Object { $File.StartsWith("$_/", [StringComparison]::Ordinal) } |
        Sort-Object Length -Descending | Select-Object -First 1
}

$withPctTests = @($filesApplyingPct | ForEach-Object { ProjectFolderOf $_ } | Where-Object { $_ } | Sort-Object -Unique)
if ($withPctTests.Count -eq 0) { throw "No project of $Solution applies [PCT]: the regular expression in $PSCommandPath no longer finds the attribute." }

$withPctTests
