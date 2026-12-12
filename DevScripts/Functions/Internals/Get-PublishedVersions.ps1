# NOTE: Scripts that make changes should NOT log everything they do. They should only write output if something goes wrong.

function Get-PublishedVersions {
    <#
    .SYNOPSIS
    Gets, for each package id, its published versions: those a restore can download from a public feed, nuget.org or the shared feed, right now

    .DESCRIPTION
    Answers "has a release published this version yet". The shared feed serves a release minutes after its merge, and
    until nuget.org serves it too, so a version on either is published, and the two together hold every published version.

    The implementation is the release scripts' own (.github/scripts/lib/PublicFeeds.ps1), so the release preparation and
    the release's checks never disagree about what is published.

    .PARAMETER PackageId
    The package ids to query. Queried in parallel.

    .OUTPUTS
    Hashtable from package id to its versions, normalized, lowercase as NuGet compares them and in ascending semver order;
    an empty array when neither public feed has the package.
    #>
    [CmdletBinding()]
    param(
        [Parameter(Mandatory = $true)]
        [string[]]$PackageId
    )

    . (Join-Path $script:CompzeRoot ".github/scripts/lib/PublicFeeds.ps1")
    return GetPublishedVersionsMap $PackageId
}
