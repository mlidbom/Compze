# NOTE: Scripts that make changes should NOT log everything they do. They should only write output if something goes wrong.
function C-Get-PackagesChangedSinceTheirRelease {
    <#
    .SYNOPSIS
    Lists the packages whose shipped files or dependencies changed since their last release tag, for checking a release's changelogs

    .DESCRIPTION
    For each packable project under src that is released, whose <Version> isn't 0.0.0-not-published-to-nuget: its last
    release tag merged into HEAD (<PackageId>/v<Version>, the most recently created), and what it ships that changed
    between that tag and HEAD:
    - the files of its project folder, leaving out its CHANGELOG.md and its _docs and dev_docs folders, which the package
      doesn't ship;
    - its shipped dependencies, what its nuspec says it depends on, as MSBuild evaluates its project with the build-wide
      files, such as a version that CompzePackagesFromOtherRepositories.props sets
      (.github/scripts/lib/ShippedDependencies.ps1 says which).
    Changes acknowledged in .github/scripts/AcknowledgedUnreleasedChanges.txt, as shipping nothing a consumer sees, need no
    changelog entry: for a package named there, only what changed after the commit it names counts, when that commit comes
    after the tag. C-Prepare-Release, C-SimulateRelease and the Create Releases workflow refuse to leave such changes
    behind by the same functions (.github/scripts/lib/UnreleasedChanges.ps1).

    Lists only the packages with such changes, and those never released. For each it says whether the version has been
    bumped since the release, which C-Prepare-Release does, and whether the changelog changed since the tag: a package
    that changed without either needs a changelog entry, and a version bump through C-Prepare-Release. Whether the
    entries cover the changes is for a reader of the diff to judge: git diff <ReleaseTag> HEAD -- src/<PackageId>, and the
    changed dependencies it lists.

    For each it also names the packages its release releases as well: those that use its internals, which require its exact
    version (.github/scripts/lib/ExactVersionDependencies.ps1), and those that use theirs, and so on. C-Prepare-Release
    prepares them, so this shows what a release of the package costs before it is prepared.

    .PARAMETER PackageId
    Limits the list to these packages.

    .OUTPUTS
    One object per package: PackageId, ReleaseTag (null when never released), Version, IsBumped, ChangelogChanged,
    ChangedSince (the release tag, or the commit the package's changes are acknowledged up to), ChangedFiles, the paths
    relative to the repository root, ChangedDependencies, each change to its shipped dependencies as a line such as
    "dependency on Compze.DbPool for net11.0: 0.18.0-alpha, was 0.16.0-alpha" (none for a package never released), and
    ReleasedWithIt, the packages its release releases as well.

    .EXAMPLE
    C-Get-PackagesChangedSinceTheirRelease | Format-Table PackageId, ReleaseTag, Version, IsBumped, ChangelogChanged, @{ n = 'Files'; e = { $_.ChangedFiles.Count } }, @{ n = 'Dependencies'; e = { $_.ChangedDependencies.Count } }, @{ n = 'ReleasedWithIt'; e = { $_.ReleasedWithIt.Count } }

    .EXAMPLE
    (C-Get-PackagesChangedSinceTheirRelease -PackageId Compze.Sql.Common).ChangedFiles

    .EXAMPLE
    (C-Get-PackagesChangedSinceTheirRelease -PackageId Compze.Sql.Testing).ChangedDependencies
    #>
    [CmdletBinding()]
    [Diagnostics.CodeAnalysis.SuppressMessageAttribute('PSUseApprovedVerbs', '')]
    param(
        [string[]]$PackageId
    )

    $ErrorActionPreference = 'Stop'

    . (Join-Path $script:CompzeRoot ".github/scripts/lib/UnreleasedChanges.ps1")
    . (Join-Path $script:CompzeRoot ".github/scripts/lib/ExactVersionDependencies.ps1")
    $acknowledgements = ReadUnreleasedChangeAcknowledgements
    $publishablePackages = @(GetPublishablePackagesUnderSrc)
    $packagesWhoseInternalsEachUses = ReadPackagesWhoseInternalsEachPackageUses @($publishablePackages | ForEach-Object { $_.PackageId })

    $packagesListed = @(foreach ($package in $publishablePackages) {
        if ($PackageId -and $PackageId -notcontains $package.PackageId) { continue }
        $releaseTag = @(git -C $script:CompzeRoot tag --list "$($package.PackageId)/v*" --merged HEAD --sort=-creatordate) | Select-Object -First 1
        $changedSince = if ($releaseTag) { GetUnreleasedChangesStart $releaseTag $acknowledgements[$package.PackageId] } else { $null }
        [PSCustomObject]@{ Package = $package; ReleaseTag = $releaseTag; ChangedSince = $changedSince }
    })
    $changes = GetUnreleasedChangesOfEachPackage @($packagesListed | Where-Object { $_.ReleaseTag })

    foreach ($listed in $packagesListed) {
        $package = $listed.Package
        $releaseTag = $listed.ReleaseTag
        if ($releaseTag -and -not $changes.ContainsKey($package.PackageId)) { continue }
        $change = if ($releaseTag) {
            $changes[$package.PackageId]
        } else {
            [PSCustomObject]@{ ChangedFiles = @(SelectShippedFiles $package @(git -C $script:CompzeRoot -c core.quotePath=false ls-files -- @($package.ShippedFolders))); ChangedDependencies = @() }
        }

        $changelog = "$($package.ProjectFolder)/CHANGELOG.md"
        $changelogChanged = if ($releaseTag) { [bool](git -C $script:CompzeRoot diff --name-only $releaseTag HEAD -- $changelog) } else { Test-Path -LiteralPath (Join-Path $script:CompzeRoot $changelog) }
        [PSCustomObject]@{
            PackageId           = $package.PackageId
            ReleaseTag          = $releaseTag
            Version             = $package.Version
            IsBumped            = -not $releaseTag -or $releaseTag -ne "$($package.PackageId)/v$($package.Version)"
            ChangelogChanged    = $changelogChanged
            ChangedSince        = $listed.ChangedSince
            ChangedFiles        = $change.ChangedFiles
            ChangedDependencies = $change.ChangedDependencies
            ReleasedWithIt      = @(GetPackagesThatUseTheInternalsOf @($package.PackageId) $packagesWhoseInternalsEachUses)
        }
    }
}
