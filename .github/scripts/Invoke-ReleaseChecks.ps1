# Checks the release that the packed packages make, as Create Releases checks it before publishing anything, and shows what
# it would publish. With -StageDirectory, stages it for the workflow's publishing jobs. Publishes nothing itself: the
# workflow's shared-feed, github-releases and nuget-org jobs publish what its pack job staged here
# (Publish-ReleaseArtifact.ps1). Used by the Create Releases workflow's pack job and by C-SimulateRelease.
#
# Prerequisites: Run C-Pack -CI first to create nupkg files in nupkgs/, each with its changelog section for its version as
# its release notes
#
# Sequence:
#   1. Reject the release if a package isn't at Compze's one version, which CompzeVersion.props sets (lib/CompzeVersion.ps1): every
#      release publishes all of Compze's packages, at one version
#   2. Detect which packages are new by checking for existing git tags ({PackageName}/v{Version})
#   3. Validate that every new package has a CHANGELOG.md entry for its version
#   4. Show each new package's release: its tag, at the commit built, and its changelog section, its release notes. With
#      -StageDirectory, copy each new package's nupkg and snupkg there, with release.json, which names the commit built and
#      the new packages with their release notes.
#
# Exits 1 when the release is rejected, 0 otherwise.
#
# Usage:
#   ./Invoke-ReleaseChecks.ps1                            # Check the release and show it
#   ./Invoke-ReleaseChecks.ps1 -StageDirectory release   # ...and stage it in ./release, which must not exist yet

param(
    # Show each new package's tag and the files its release publishes too.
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

function ShowRelease($Package, [string]$NupkgsPath, [string]$Commit) {
    Write-Host "── $($Package.PackageName) v$($Package.Version) ──"
    if ($Verbose) {
        Write-Host "  Release $($Package.Tag) at $Commit"
        Write-Host "    Files: $((@(GetReleaseAssets $Package $NupkgsPath) | Split-Path -Leaf) -join ', ')"
    }
    Write-Host "    ┌──────────────────────────────────"
    $Package.ChangelogContent -split "`n" | ForEach-Object { Write-Host "    │ $_" }
    Write-Host "    └──────────────────────────────────"
    Write-Host ""
}

# ── Main ──

$nupkgsPath = "nupkgs"

# @(...) preserves the array shape. PowerShell unwraps an empty array to $null on assignment,
# and under Set-StrictMode the later `.Count` access throws on $null. Forcing array context makes
# `.Count` valid whether 0, 1, or many packages match.
$allPackages = @(GetPublishablePackages @(GetPackagesFromNupkgFiles $nupkgsPath))
$packagesNotAtCompzesVersion = @(GetPackagesNotAtCompzesVersion $allPackages (ReadCompzeVersion (Get-Content -Raw $CompzeVersionFile)))
if ($packagesNotAtCompzesVersion.Count -gt 0) {
    Write-Host "`n::error::Packages at another version than Compze's:" -ForegroundColor Red
    foreach ($message in $packagesNotAtCompzesVersion) { Write-Host "  - $message" -ForegroundColor Red }
    exit 1
}
$newPackages = @(GetPackagesToRelease $allPackages)

if ($newPackages.Count -eq 0) {
    Write-Host "`nNo new packages to release."
} else {
    Write-Host "`nNew packages to release:"
    foreach ($pkg in $newPackages) {
        Write-Host "  $($pkg.PackageName) v$($pkg.Version)"
    }

    # The commit checked out and built: each release's tag names it, whatever the branch has moved to since.
    $builtCommit = (git rev-parse HEAD).Trim()

    Write-Host ""
    foreach ($pkg in $newPackages) { ShowRelease $pkg $nupkgsPath $builtCommit }

    if ($StageDirectory) {
        New-Item -ItemType Directory -Path $StageDirectory -ErrorAction Stop | Out-Null
        foreach ($package in $newPackages) {
            GetReleaseAssets $package $nupkgsPath | Copy-Item -Destination $StageDirectory
        }
        @{ Commit = $builtCommit; Packages = $newPackages } | ConvertTo-Json -Depth 4 |
            Set-Content -LiteralPath (Join-Path $StageDirectory 'release.json')
    }

    Write-Host "$($newPackages.Count) package(s) in this release."
}

exit 0
