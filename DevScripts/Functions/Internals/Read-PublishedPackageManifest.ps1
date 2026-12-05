# NOTE: Scripts that make changes should NOT log everything they do. They should only write output if something goes wrong.

function Read-PublishedPackageManifest {
    <#
    .SYNOPSIS
    Reads the id, version, build commit and Compze dependency floors of a published version: one on a public feed, nuget.org or the shared feed

    .DESCRIPTION
    The implementation is the release scripts' own (.github/scripts/lib/PackageManifests.ps1, which says what a dependency
    floor is, and .github/scripts/lib/PublicFeeds.ps1, which says what the public feeds are).

    .OUTPUTS
    Object with PackageId, Version, RepositoryCommit ($null for an older release that predates the commit stamp),
    RepositoryUrl (the repository that built it), CompzeDependencyFloors (Compze package id to floor) and
    CompzeExactVersionDependencies (Compze package id to the exact version required, for the packages whose internals it
    uses)
    #>
    [CmdletBinding()]
    param(
        [Parameter(Mandatory = $true)]
        [string]$PackageId,
        [Parameter(Mandatory = $true)]
        [string]$Version
    )

    . (Join-Path $script:CompzeRoot ".github/scripts/lib/PublicFeeds.ps1")
    . (Join-Path $script:CompzeRoot ".github/scripts/lib/PackageManifests.ps1")
    return ReadPublishedPackageManifest $PackageId $Version
}
