# NOTE: Scripts that make changes should NOT log everything they do. They should only write output if something goes wrong.
function C-Prepare-Release {
    <#
    .SYNOPSIS
    Prepares the next release of every package whose changelog has gained entries since its last release

    .DESCRIPTION
    During development, new changelog entries go into a changelog's top section, which is the section of the version last
    released. Preparing a release splits that section. For each package (src/<PackageId>) whose version has a release
    tag, and whose top section has gained lines since that release:
    - Its <Version> is bumped: the minor version by default, the patch version with -Patch. The prerelease label stays.
    - A section for the new version goes above the released one, holding the lines the released section gained, in their
      order. Lines edited in place count as gained: they describe the code as it is now.
    - The released section is restored to the text it was released with, from the release tag.
    - Then everything is packed (C-Pack -CI), which builds the whole solution in Release, and the section of every version
      awaiting release, prepared now or before, gets the lines the release requires: when the version raises Compze
      dependency floors across a minor version (.github/scripts/lib/DependencyFloors.ps1 says why), and when it changes
      its exact-version dependencies (.github/scripts/lib/ExactVersionDependencies.ps1). It loses a line that no longer
      holds. They are computed as the release computes them, against the package's previous published version: the newest
      before it on nuget.org or the shared feed, which serves a release minutes after its merge. A version prepared before
      its dependencies were gets its lines then, so running the command again is safe.

    A package whose top section gained nothing isn't prepared: a change no changelog entry describes isn't one to release.
    Neither is a package without a release tag at its version: a new package, or one already prepared.

    But a package at a released version that uses the internals of a package the release releases is prepared too, and so
    on for those that use its internals: it requires the exact version of each package whose internals it uses, so the
    release can't leave it behind. Its section holds what it gained, if anything, and the line naming its exact-version
    dependencies. It gets a patch bump when it gained nothing: its own code didn't change.

    So before changing anything, it refuses, as C-SimulateRelease and the release do, when a package it doesn't prepare,
    whose version has a release tag, ships something that changed since that tag: its shipped files, its project folder's
    files but its CHANGELOG.md and its _docs and dev_docs folders, or its shipped dependencies, what its nuspec says it
    depends on, such as a version that CompzePackagesFromOtherRepositories.props sets
    (.github/scripts/lib/ShippedDependencies.ps1). The release would leave such a package at its released version, and a
    package released beside it that needs what changed would fail against it. The refusal names each package and its
    changed files and dependencies. Either give the package a changelog entry, so that it is prepared, or, when its changed
    files ship nothing a consumer sees, acknowledge them with C-Acknowledge-UnreleasedChanges, then run this again. A
    changed dependency always ships: only a release clears it. Preparing a package's release removes its acknowledgement,
    which the release makes moot. With nothing to release, it reports that and refuses nothing.

    It also refuses, before changing anything, while a Create Releases run hasn't finished publishing: until its
    shared-feed and github-releases jobs are done, that release's versions are on no public feed or have no release tag,
    and the preparation would take them for this release's own. Create Releases and C-SimulateRelease refuse by the same
    check (.github/scripts/lib/ReleaseRunsStillPublishing.ps1). So the next release's preparation can start the moment the
    preceding release is on main: this stops it only for those minutes, and says when to run it again.

    Returns what it prepared in this run: each package, its version before and after, and why it was prepared: its
    changelog, or the packages whose internals it uses. Review the changes with git diff, then run C-SimulateRelease, which
    checks them as the release will.

    .PARAMETER PackageId
    Prepare only these packages, and the packages that use their internals.

    .PARAMETER Patch
    Bump the patch version instead of the minor version: for releases whose changes no consumer meets.

    .PARAMETER PatchPackageId
    Bump the patch version of these packages, and the minor version of the others it prepares for their changelogs: for a
    release that mixes the two. Each must be one it prepares in this run; it refuses otherwise, changing nothing.

    .PARAMETER MaxCpuCount
    How many MSBuild nodes the build and pack use: C-Pack's -MaxCpuCount. By default 8, or one for each logical processor
    on a machine with fewer. MSBuild keeps them for later builds unless the environment variable MSBUILDDISABLENODEREUSE
    is 1.

    .EXAMPLE
    C-Prepare-Release

    .EXAMPLE
    C-Prepare-Release -PackageId Compze.Tessaging -Patch

    .EXAMPLE
    C-Prepare-Release -PatchPackageId Compze.Abstractions, Compze.Hosting
    #>
    [CmdletBinding()]
    [Diagnostics.CodeAnalysis.SuppressMessageAttribute('PSUseApprovedVerbs', '')]
    param(
        [string[]]$PackageId,
        [switch]$Patch,
        [string[]]$PatchPackageId = @(),
        [ValidateRange(1, [int]::MaxValue)][int]$MaxCpuCount = $script:DefaultMaxCpuCount
    )

    $ErrorActionPreference = 'Stop'

    Assert-NoReleaseIsPublishing 'C-Prepare-Release'
    Update-CompzeReleaseTags
    $release = Set-PackageReleaseVersions -PackageId $PackageId -Patch:$Patch -PatchPackageId $PatchPackageId
    if (-not $release) { return }

    C-Pack -CI -MaxCpuCount $MaxCpuCount
    if ($global:LASTEXITCODE -ne 0) { throw "C-Prepare-Release: packing failed (see above), so the lines about the versions' Compze dependencies weren't checked." }

    Set-ReleaseDependencyLines $release.AwaitingRelease
    $release.Prepared
}
