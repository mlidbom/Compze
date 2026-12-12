# NOTE: Scripts that make changes should NOT log everything they do. They should only write output if something goes wrong.

function Get-PublishedVersions {
    <#
    .SYNOPSIS
    Gets, for each package id, its published versions: those a restore can download from the shared feed right now

    .DESCRIPTION
    Answers "has a release published this version yet". The shared feed serves a release minutes after its merge.

    The implementation is the release scripts' own (.github/scripts/lib/SharedFeed.ps1), so the release preparation and
    the release's checks never disagree about what is published.

    .PARAMETER PackageId
    The package ids to query.

    .OUTPUTS
    Hashtable from package id to its versions, normalized, lowercase as NuGet compares them and in ascending semver order;
    an empty array when the shared feed doesn't have the package.
    #>
    [CmdletBinding()]
    param(
        [Parameter(Mandatory = $true)]
        [string[]]$PackageId
    )

    . (Join-Path $script:CompzeRoot ".github/scripts/lib/SharedFeed.ps1")
    return GetPublishedVersionsMap $PackageId
}
