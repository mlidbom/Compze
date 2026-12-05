# The post-release binding check (see PostReleaseBindingCheck/README.md): fails when, once this release is out, the Compze
# packages the public feeds serve would fail at runtime against each other. It checks the release's own build of each
# package it publishes together with the newest published version of every other package (lib/PublicFeeds.ps1).
#
# Used by Publish-NuGetWithReleases.ps1 (so by the Create Releases workflow and C-SimulateRelease), and by
# C-Publish-ToPendingReleaseFeed, before either publishes anything.
#
# Prerequisites: run from the repository root, after C-Pack -CI.
# Exits 1 when the packages would fail against each other, printing why. Silent, with exit code 0, when they bind or when
# the release publishes nothing. A script rather than a library, for the reason Get-PackagesToRelease.ps1 gives.
#
# Usage:
#   & .github/scripts/Invoke-PostReleaseBindingCheck.ps1 -NupkgsPath nupkgs

param(
    [Parameter(Mandatory)][string]$NupkgsPath
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$scriptDir = $PSScriptRoot
. "$scriptDir/lib/GitTagging.ps1"
. "$scriptDir/lib/NupkgParsing.ps1"
. "$scriptDir/lib/Changelogs.ps1"
. "$scriptDir/lib/PackageManifests.ps1"
. "$scriptDir/lib/DependencyFloors.ps1"
. "$scriptDir/lib/ExactVersionDependencies.ps1"
. "$scriptDir/lib/CarriedCompzePackages.ps1"
. "$scriptDir/lib/ReleaseDetails.ps1"
. "$scriptDir/lib/ReleaseSelection.ps1"
. "$scriptDir/lib/PublicFeeds.ps1"

function GetNewestPublishedVersions($PackagesTheReleaseLeavesAsTheyAre) {
    # For each package, its newest published version: what a consumer gets. Each has one: GetPackagesToRelease refuses a
    # release while a version with a release tag isn't published yet.
    $versionsByPackageName = GetPublishedVersionsMap @($PackagesTheReleaseLeavesAsTheyAre | ForEach-Object { $_.PackageName })
    foreach ($package in $PackagesTheReleaseLeavesAsTheyAre) {
        [PSCustomObject]@{ PackageName = $package.PackageName; Version = @($versionsByPackageName[$package.PackageName])[-1] }
    }
}

$publishablePackages = @(GetPublishablePackages @(GetPackagesFromNupkgFiles $NupkgsPath))
$packagesToRelease = @(GetPackagesToRelease $publishablePackages)
if ($packagesToRelease.Count -eq 0) { exit 0 }

$namesOfPackagesToRelease = @($packagesToRelease | ForEach-Object { $_.PackageName })
$packagesTheReleaseLeavesAsTheyAre = @($publishablePackages | Where-Object { $namesOfPackagesToRelease -notcontains $_.PackageName })

$downloadDirectory = Join-Path ([IO.Path]::GetTempPath()) "compze-post-release-binding-check-$([guid]::NewGuid())"
New-Item -ItemType Directory -Path $downloadDirectory | Out-Null
try {
    $publishedNupkgs = @(SavePublishedNupkgs @(GetNewestPublishedVersions $packagesTheReleaseLeavesAsTheyAre) $downloadDirectory)
    $thisReleaseNupkgs = @($packagesToRelease | ForEach-Object { Join-Path $NupkgsPath "$($_.PackageName).$($_.Version).nupkg" })

    & dotnet run --project (Join-Path $scriptDir "PostReleaseBindingCheck") --configuration Release --verbosity quiet -- --this-release @thisReleaseNupkgs --published @publishedNupkgs
    $checkExitCode = $LASTEXITCODE
} finally {
    Remove-Item -LiteralPath $downloadDirectory -Recurse -Force
}
exit $checkExitCode
