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

    A package whose top section gained nothing isn't prepared: a change no changelog entry describes isn't one to release.
    Neither is a package without a release tag at its version: a new package, or one already prepared.

    With nothing to release, it reports that.

    It refuses, before changing anything, while a Create Releases run hasn't finished publishing: until its
    shared-feed and github-releases jobs are done, that release's versions are on no public feed or have no release tag,
    and the preparation would take them for this release's own. Create Releases and C-SimulateRelease refuse by the same
    check (.github/scripts/lib/ReleaseRunsStillPublishing.ps1). So the next release's preparation can start the moment the
    preceding release is on main: this stops it only for those minutes, and says when to run it again.

    Returns what it prepared in this run: each package, and its version before and after. Review the changes with git
    diff, then run C-SimulateRelease, which checks them as the release will.

    .PARAMETER PackageId
    Prepare only these packages.

    .PARAMETER Patch
    Bump the patch version instead of the minor version: for releases whose changes no consumer meets.

    .PARAMETER PatchPackageId
    Bump the patch version of these packages, and the minor version of the others it prepares for their changelogs: for a
    release that mixes the two. Each must be one it prepares in this run; it refuses otherwise, changing nothing.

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
        [string[]]$PatchPackageId = @()
    )

    $ErrorActionPreference = 'Stop'

    Assert-NoReleaseIsPublishing 'C-Prepare-Release'
    Update-CompzeReleaseTags
    Set-PackageReleaseVersions -PackageId $PackageId -Patch:$Patch -PatchPackageId $PatchPackageId
}
