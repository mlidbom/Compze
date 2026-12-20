# Fails when the solution structure is broken: a solution file at the root of the repository names a project file that
# doesn't exist, or a project is outside the flat layout. lib/SolutionStructure.ps1 says what the checks are, and why.
#
# Used by the build-and-test action, before it builds, so that every CI run and every release runs the checks.
# C-Validate-SolutionStructure runs the same checks, before each C-Build.
#
# Exits 0 when the structure is sound, 1 otherwise, listing the violations.
#
# Usage:
#   & .github/scripts/Assert-SolutionStructure.ps1

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"
$PSNativeCommandUseErrorActionPreference = $true

. "$PSScriptRoot/lib/SolutionStructure.ps1"

$violations = @(Get-SolutionStructureViolations)
if ($violations.Count -eq 0) { exit 0 }

$violations | ForEach-Object { Write-Host $_ }
Write-Host "The solution structure has $($violations.Count) violation(s)."
exit 1
