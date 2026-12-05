# Checks the release that the packed packages make, as Create Releases checks it before publishing anything, and shows what
# it would publish. With -StageDirectory, stages it for the workflow's publishing jobs. Publishes nothing itself: the
# workflow's shared-feed, github-releases and nuget-org jobs publish what its pack job staged here
# (Publish-ReleaseArtifact.ps1). Used by the Create Releases workflow's pack job and by C-SimulateRelease.
#
# Prerequisites: Run C-Pack -CI first to create nupkg files in nupkgs/, each with its changelog section for its version as
# its release notes
#
# Sequence:
#   1. Refuse when a package that the release doesn't release has shipped files that changed since its release tag, and the
#      changes aren't acknowledged in AcknowledgedUnreleasedChanges.txt, or shipped dependencies that changed since that tag,
#      such as a version that CompzePackagesFromOtherRepositories.props sets (lib/UnreleasedChanges.ps1)
#   2. Refuse while an earlier release hasn't finished publishing: a version with a release tag that neither public feed
#      has, or one on a public feed with no release tag (lib/ReleaseSelection.ps1). What is published is what nuget.org or
#      the shared feed has (lib/PublicFeeds.ps1), so a release needn't wait for nuget.org to serve the one before it.
#   3. Detect which packages are new by checking for existing git tags ({PackageName}/v{Version})
#   4. Validate that every new package has a CHANGELOG.md entry for its version, and that the entry states the dependency
#      floors the version raises across a minor version over the previous published version (lib/DependencyFloors.ps1)
#      and the exact-version dependencies it changes (lib/ExactVersionDependencies.ps1); and that the packages' exact-version
#      dependencies hold: each requires an exact version of exactly the packages whose internals it uses, each of those
#      versions is published by the release or is the newest published, and no package the release leaves behind uses the
#      internals of one it publishes (lib/ExactVersionDependencies.ps1)
#   5. Run the post-release binding check (Invoke-PostReleaseBindingCheck.ps1): the new packages and the newest published
#      version of every other package must not fail at runtime against each other
#   6. Show each new package's release: its tag, at the commit built, and its changelog section, its release notes. With
#      -StageDirectory, copy each new package's nupkg and snupkg there, with release.json, which names the commit built and
#      the new packages with their release notes.
#
# Exits 1 when the release is refused, 0 otherwise.
#
# Usage:
#   ./Invoke-ReleaseChecks.ps1                            # Check the release and show it
#   ./Invoke-ReleaseChecks.ps1 -StageDirectory release   # ...and stage it in ./release, which must not exist yet

param(
    # Show each new package's tag and the files its release publishes too.
    [switch]$Verbose,
    [switch]$NoSummary,
    [string]$StageDirectory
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
. "$scriptDir/lib/ReleaseDetails.ps1"
. "$scriptDir/lib/ReleaseSelection.ps1"
. "$scriptDir/lib/GitHubReleases.ps1"
. "$scriptDir/lib/PublicFeeds.ps1"
. "$scriptDir/lib/SummaryReport.ps1"
. "$scriptDir/lib/UnreleasedChanges.ps1"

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

$unacknowledgedUnreleasedChanges = @(GetUnacknowledgedUnreleasedChanges)
if ($unacknowledgedUnreleasedChanges.Count -gt 0) {
    Write-Host "`n::error::Unreleased changes: packages the release doesn't release changed since their release." -ForegroundColor Red
    Write-Host (FormatUnreleasedChangesRefusal $unacknowledgedUnreleasedChanges) -ForegroundColor Red
    exit 1
}

$nupkgsPath = "nupkgs"

# @(...) keeps each result a collection: PowerShell unwraps an empty array to $null on assignment,
# and under Set-StrictMode the later `.Count` access throws on $null. Forcing array context keeps
# `.Count` valid whether 0, 1, or many packages match.
$allPackages = @(GetPublishablePackages @(GetPackagesFromNupkgFiles $nupkgsPath))
$newPackages = @(GetPackagesToRelease $allPackages)

if ($newPackages.Count -eq 0) {
    Write-Host "`nNo new packages to release."
} else {
    Write-Host "`nNew packages to release:"
    foreach ($pkg in $newPackages) {
        Write-Host "  $($pkg.PackageName) v$($pkg.Version)"
        $exactVersionDependencies = (ReadNupkgManifest ($allPackages | Where-Object PackageName -eq $pkg.PackageName).NupkgPath).CompzeExactVersionDependencies
        if ($exactVersionDependencies.Count -gt 0) {
            Write-Host "    requires exactly: $(($exactVersionDependencies.Keys | ForEach-Object { "$_ $($exactVersionDependencies[$_])" }) -join ', ')"
        }
    }

    & "$scriptDir/Invoke-PostReleaseBindingCheck.ps1" -NupkgsPath $nupkgsPath
    if ($LASTEXITCODE -ne 0) {
        Write-Error "The post-release binding check failed (see above), so the release is refused."
        exit 1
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

if (-not $NoSummary) {
    $changelogMap = @{}
    foreach ($pkg in $newPackages) {
        $changelogMap[$pkg.PackageName] = $pkg.ChangelogContent
    }
    WriteSummaryReport $allPackages $changelogMap
}
exit 0
