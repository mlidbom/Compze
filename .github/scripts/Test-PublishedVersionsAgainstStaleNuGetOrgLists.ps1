# Checks, against nuget.org, that what is published (GetPublishedVersionsMap in lib/PublicFeeds.ps1) holds a tagged version
# that nuget.org serves though the public feeds' lists of versions lack it, as nuget.org's CDN can serve its list just
# after prune (GetVersionsNuGetOrgServes says why), and lacks a tagged version that nuget.org lacks. And so that the check
# for an earlier release that hasn't finished publishing (GetEarlierReleasesNotFinishedPublishing in
# lib/ReleaseSelection.ps1) reports only the version nuget.org lacks.
#
# It simulates the stale lists: neither public feed's list of versions has any version, and both versions have release
# tags. nuget.org answers for each version's own file.
#
# Exits 1 when a check fails, 0 otherwise. Takes about 45 seconds: each check asks three times for the missing version.
# Run it after changing either library.
#
# Usage:
#   & .github/scripts/Test-PublishedVersionsAgainstStaleNuGetOrgLists.ps1

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"
. "$PSScriptRoot/lib/GitTagging.ps1"
. "$PSScriptRoot/lib/PublicFeeds.ps1"
. "$PSScriptRoot/lib/ReleaseSelection.ps1"

$packageName = 'Compze.Teventive.TeventStore.Sqlite'
$versionNuGetOrgServes = '0.7.11-alpha' # Released on 2026-12-05: the version the stale list lacked that day.
$versionNuGetOrgLacks = '0.0.1-never-published'

# Replace the libraries' reads of the feeds' lists and of the release tags: lists read stale, lacking every version, and a
# release tag for both versions.
function ReadSharedFeedVersionsMap { return @{} }
function GetNuGetOrgRestorableVersionsMap($PackageNames) {
    $versionsByPackageName = @{}
    foreach ($name in $PackageNames) { $versionsByPackageName[$name] = @() }
    return $versionsByPackageName
}
function ReadReleaseTaggedVersionsMap($PackageNames) {
    $versionsByPackageName = @{}
    foreach ($name in $PackageNames) { $versionsByPackageName[$name] = @(if ($name -eq $packageName) { $versionNuGetOrgServes, $versionNuGetOrgLacks }) }
    return $versionsByPackageName
}
function TestTagExists([string]$Tag) { return $true }

$failures = @()

$published = @((GetPublishedVersionsMap @($packageName))[$packageName])
if ($published -notcontains $versionNuGetOrgServes) {
    $failures += "What is published lacks $packageName $versionNuGetOrgServes, which nuget.org serves, as the stale lists lack it."
}
if ($published -contains $versionNuGetOrgLacks) {
    $failures += "What is published has $packageName $versionNuGetOrgLacks, which nuget.org lacks."
}

$reported = @(GetEarlierReleasesNotFinishedPublishing @(
    foreach ($version in $versionNuGetOrgServes, $versionNuGetOrgLacks) {
        [PSCustomObject]@{ PackageName = $packageName; Version = $version; Tag = FormatTag $packageName $version }
    }))
if (@($reported | Where-Object { $_ -like "$packageName $versionNuGetOrgServes *" }).Count -gt 0) {
    $failures += "The earlier-release check reported $packageName $versionNuGetOrgServes, which nuget.org serves, as the stale lists would have it."
}
if (@($reported | Where-Object { $_ -like "$packageName $versionNuGetOrgLacks has its release tag, but neither public feed has it.*" }).Count -ne 1) {
    $failures += "The earlier-release check didn't report $packageName $versionNuGetOrgLacks, which nuget.org lacks, as tagged and on neither public feed."
}
if ($reported.Count -ne 1) {
    $failures += "The earlier-release check reported $($reported.Count) problems, where one was expected:$(($reported | ForEach-Object { "`n    $_" }) -join '')"
}

if ($failures.Count -gt 0) {
    Write-Host "Stale lists of versions mislead what is published:" -ForegroundColor Red
    $failures | ForEach-Object { Write-Host "  - $_" -ForegroundColor Red }
    exit 1
}
Write-Host "What is published, and the earlier-release check, count only the version nuget.org serves, though the lists of versions read lack both."
exit 0
