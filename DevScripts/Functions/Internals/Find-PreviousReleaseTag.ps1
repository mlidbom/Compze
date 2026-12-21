# NOTE: Scripts that make changes should NOT log everything they do. They should only write output if something goes wrong.
function Find-PreviousReleaseTag {
    <#
    .SYNOPSIS
    The last release before a commit: the release tag, v<version>, of the release that the commit comes after

    .DESCRIPTION
    The most recently created release tag that the commit's history holds, leaving out a tag of the commit itself: the
    release that the commit makes, once Create Releases has tagged it there, comes after nothing. So at a release's commit,
    before its release or after it, it is the release before; at a commit after a release, it is that release.

    .PARAMETER Commit
    The commit, or a name of it, such as a branch.

    .PARAMETER IncludeCommitTags
    Counts a tag of the commit itself: for what the working tree changes since the commit, which comes after the commit's
    release.

    .OUTPUTS
    The release tag; $null when no release is before the commit.
    #>
    [CmdletBinding()]
    param(
        [Parameter(Mandatory = $true)]
        [string]$Commit,
        [switch]$IncludeCommitTags
    )

    $tags = @(git -C $script:CompzeRoot tag --list 'v*' --merged $Commit --sort=-creatordate)
    if (-not $IncludeCommitTags) {
        $commitTags = @(git -C $script:CompzeRoot tag --points-at $Commit)
        $tags = @($tags | Where-Object { $commitTags -notcontains $_ })
    }
    $tags | Select-Object -First 1
}
