# NOTE: Scripts that make changes should NOT log everything they do. They should only write output if something goes wrong.
function Get-LastReleaseTagBefore {
    <#
    .SYNOPSIS
    A package's last release before a commit: the release tag, <PackageId>/v<Version>, of the release that the commit comes after

    .DESCRIPTION
    The most recently created of the package's release tags that the commit's history holds, as
    C-Get-PackagesChangedSinceTheirRelease finds a package's last release, leaving out a tag of the commit itself: the release
    that the commit makes, once Create Releases has tagged it there, comes after nothing. So at a release's commit, before its
    release or after it, it is the release before; at a commit after a release, it is that release.

    .PARAMETER PackageId
    The package, such as Compze.DependencyInjection.

    .PARAMETER Commit
    The commit, or a name of it, such as a branch.

    .PARAMETER IncludeTagsOfTheCommit
    Counts a tag of the commit itself: for what the working tree changes since the commit, which comes after the commit's
    release.

    .OUTPUTS
    The release tag; $null for a package never released before the commit.
    #>
    [CmdletBinding()]
    param(
        [Parameter(Mandatory = $true)]
        [string]$PackageId,
        [Parameter(Mandatory = $true)]
        [string]$Commit,
        [switch]$IncludeTagsOfTheCommit
    )

    $tags = @(git -C $script:CompzeRoot tag --list "$PackageId/v*" --merged $Commit --sort=-creatordate)
    if (-not $IncludeTagsOfTheCommit) {
        $tagsOfTheCommit = @(git -C $script:CompzeRoot tag --points-at $Commit)
        $tags = @($tags | Where-Object { $tagsOfTheCommit -notcontains $_ })
    }
    $tags | Select-Object -First 1
}
