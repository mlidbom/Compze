# Checks, against nuget.org, that the check for an earlier release that hasn't finished publishing
# (GetEarlierReleasesNotFinishedPublishing in lib/ReleaseSelection.ps1) tells a list of versions that nuget.org's CDN serves
# out of date from a version that is really missing (lib/PublicFeeds.ps1, GetVersionsNuGetOrgServes, says why it must):
# - a tagged version that nuget.org serves, but that the lists of versions lack, isn't reported;
# - a tagged version that nuget.org lacks is reported.
# It simulates the stale read: neither public feed's list of versions has any version, and every version counts as tagged.
# nuget.org answers for each version's own file.
#
# Exits 1 when either fails, 0 otherwise. Takes about 20 seconds: the check asks for a missing version three times. Run it
# after changing either library.
#
# Usage:
#   & .github/scripts/Test-EarlierReleaseCheckAgainstStaleNuGetOrgLists.ps1

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"
. "$PSScriptRoot/lib/GitTagging.ps1"
. "$PSScriptRoot/lib/PublicFeeds.ps1"
. "$PSScriptRoot/lib/ReleaseSelection.ps1"

# Replace the libraries' functions: lists of versions read stale, lacking every version, and a release tag for each version.
function GetPublishedVersionsMap($PackageNames) {
    $versionsByPackageName = @{}
    foreach ($name in $PackageNames) { $versionsByPackageName[$name] = @() }
    return $versionsByPackageName
}
function TestTagExists([string]$Tag) { return $true }

function NewPackage([string]$PackageName, [string]$Version) {
    return [PSCustomObject]@{ PackageName = $PackageName; Version = $Version; Tag = FormatTag $PackageName $Version }
}

# Released on 2026-12-05: the version the stale list lacked that day.
$servedByNuGetOrg = NewPackage 'Compze.Teventive.TeventStore.Sqlite' '0.7.11-alpha'
$missingFromNuGetOrg = NewPackage 'Compze.Teventive.TeventStore.Sqlite' '0.0.1-never-published'

$reported = @(GetEarlierReleasesNotFinishedPublishing @($servedByNuGetOrg, $missingFromNuGetOrg))

$failures = @()
if (@($reported | Where-Object { $_ -like "$($servedByNuGetOrg.PackageName) $($servedByNuGetOrg.Version) *" }).Count -gt 0) {
    $failures += "It reported $($servedByNuGetOrg.PackageName) $($servedByNuGetOrg.Version), which nuget.org serves, as a stale list would have it."
}
if (@($reported | Where-Object { $_ -like "$($missingFromNuGetOrg.PackageName) $($missingFromNuGetOrg.Version) has its release tag, but neither public feed has it.*" }).Count -ne 1) {
    $failures += "It didn't report $($missingFromNuGetOrg.PackageName) $($missingFromNuGetOrg.Version), which nuget.org lacks, as tagged and on neither public feed."
}
if ($reported.Count -ne 1) {
    $failures += "It reported $($reported.Count) problems, where one was expected:$(($reported | ForEach-Object { "`n    $_" }) -join '')"
}

if ($failures.Count -gt 0) {
    Write-Host "The earlier-release check fails against stale lists of versions:" -ForegroundColor Red
    $failures | ForEach-Object { Write-Host "  - $_" -ForegroundColor Red }
    exit 1
}
Write-Host "The earlier-release check reports only the version nuget.org lacks, though the lists of versions it read lack both."
exit 0
