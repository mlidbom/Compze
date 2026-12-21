# Checks the release that the packed packages make, as Create Releases checks it before publishing anything, and shows what
# it would publish. With -StageDirectory, stages it for the workflow's publishing jobs. Publishes nothing itself: the
# workflow's shared-feed, github-release and nuget-org jobs publish what its pack job staged here
# (Publish-ReleaseArtifact.ps1). Used by the Create Releases workflow's pack job and by C-SimulateRelease.
#
# Prerequisites: Run C-Pack -CI first to create nupkg files in nupkgs/, each with its changelog section for its version as
# its release notes
#
# Sequence:
#   1. Reject the release if a package isn't at Compze's one version, which CompzeVersion.props sets (lib/CompzeVersion.ps1): every
#      release publishes all of Compze's packages, at one version
#   2. Stop if the version has its release tag, v<version>: then it is released already
#   3. Validate that every package has a CHANGELOG.md entry for the version
#   4. Show the release: its tag, at the commit built, and its notes, which hold the changelog section of each package with
#      changes of its own. With -StageDirectory, copy each package's nupkg and snupkg there, with release.json, which
#      describes the release: its version, tag, commit, notes and packages.
#
# Exits 1 when the release is rejected, 0 otherwise.
#
# Usage:
#   ./Invoke-ReleaseChecks.ps1                            # Check the release and show it
#   ./Invoke-ReleaseChecks.ps1 -StageDirectory release   # ...and stage it in ./release, which must not exist yet

param(
    # Show the release's tag and the files it publishes too.
    [switch]$Verbose,
    [string]$StageDirectory
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$scriptDir = $PSScriptRoot
. "$scriptDir/lib/CompzeVersion.ps1"
. "$scriptDir/lib/GitTagging.ps1"
. "$scriptDir/lib/NupkgParsing.ps1"
. "$scriptDir/lib/Changelogs.ps1"
. "$scriptDir/lib/ReleaseDetails.ps1"
. "$scriptDir/lib/ReleaseSelection.ps1"
. "$scriptDir/lib/GitHubReleases.ps1"

function Show-Release($Release, [string]$NupkgsPath) {
    Write-Host "── Compze v$($Release.Version) ──"
    if ($Verbose) {
        Write-Host "  Release $($Release.Tag) at $($Release.Commit)"
        Write-Host "    Files: $((@(GetPackageFiles $Release.Packages $NupkgsPath) | Split-Path -Leaf) -join ', ')"
    }
    Write-Host "    ┌──────────────────────────────────"
    $Release.Notes -split "`n" | ForEach-Object { Write-Host "    │ $_" }
    Write-Host "    └──────────────────────────────────"
    Write-Host ""
}

function Save-StagedRelease($Release, [string]$NupkgsPath) {
    New-Item -ItemType Directory -Path $StageDirectory -ErrorAction Stop | Out-Null
    GetPackageFiles $Release.Packages $NupkgsPath | Copy-Item -Destination $StageDirectory
    $Release | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath (Join-Path $StageDirectory 'release.json')
}

# ── Main ──

$nupkgsPath = "nupkgs"

# @(...) preserves the array shape. PowerShell unwraps an empty array to $null on assignment,
# and under Set-StrictMode the later `.Count` access throws on $null. Forcing array context makes
# `.Count` valid whether 0, 1, or many packages match.
$allPackages = @(Get-PublishablePackages @(Get-PackedPackages $nupkgsPath))
$compzeVersion = Read-CompzeVersion (Get-Content -Raw $CompzeVersionFile)
$packageVersionMismatches = @(Get-PackageVersionMismatches $allPackages $compzeVersion)
if ($packageVersionMismatches.Count -gt 0) {
    Write-Host "`n::error::Packages at another version than Compze's:" -ForegroundColor Red
    foreach ($message in $packageVersionMismatches) { Write-Host "  - $message" -ForegroundColor Red }
    exit 1
}
$newPackages = @(Get-ReleasePackages $allPackages $compzeVersion)

if ($newPackages.Count -eq 0) {
    Write-Host "`nNo new packages to release."
} else {
    Write-Host "`nNew packages to release:"
    foreach ($pkg in $newPackages) {
        Write-Host "  $($pkg.PackageName) v$($pkg.Version)"
    }

    $release = [PSCustomObject]@{
        Version  = $compzeVersion
        Tag      = Format-ReleaseTag $compzeVersion
        Commit   = (git rev-parse HEAD).Trim() # The commit checked out and built, whatever the branch has moved to since.
        Notes    = Format-GitHubReleaseNotes $newPackages
        Packages = $newPackages
    }

    Write-Host ""
    Show-Release $release $nupkgsPath
    if ($StageDirectory) { Save-StagedRelease $release $nupkgsPath }

    Write-Host "$($newPackages.Count) package(s) in this release."
}

exit 0
