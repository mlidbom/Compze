# NOTE: Scripts that make changes should NOT log everything they do. They should only write output if something goes wrong.
function C-Publish-ToPendingReleaseFeed {
    <#
    .SYNOPSIS
    Publishes prepared package versions to this machine's pending-release feed for a local migration

    .DESCRIPTION
    The pending-release feed is a local NuGet folder feed that every repository on this machine restores from
    (see Get-PendingReleaseFeedDirectory). It holds trial and migration builds. Create Releases publishes ordinary
    releases to the shared feed, where consumers on every machine and in CI can restore them.

    Packs with the real versions (C-Pack -CI) and publishes exactly what the release would publish: the versions without
    a release tag, each with its changelog entry. The selection is the release workflow's own
    (.github/scripts/Get-PackagesToRelease.ps1).

    A version published here must be the version that ships, so:
    - It refuses while a Create Releases run hasn't finished publishing, as C-Prepare-Release and C-SimulateRelease do
      (.github/scripts/lib/ReleaseRunsStillPublishing.ps1): until it has, that release's versions have no release tag, and
      would be published here as this release's own, built from HEAD.
    - It packs what HEAD holds, in a temporary clean worktree of HEAD that it removes afterwards
      (Invoke-InCleanWorktreeOfHead), whatever the checkout's working tree holds. Uncommitted changes in the checkout
      don't stop it, and are not published: it warns that they exist. It builds the solution from scratch there.
    - A version nuget.org already has is refused.
    - So is a set of versions the release would refuse because the post-release binding check fails for it
      (.github/scripts/Invoke-PostReleaseBindingCheck.ps1): a consumer here would get the same runtime failures.
    - So is a set the release would refuse because it leaves behind a package whose shipped files changed since its
      release, unacknowledged (.github/scripts/lib/UnreleasedChanges.ps1): the release would never publish that set.
    - A version already in the feed is republished only when its package's source (src/<PackageId>) changed since it was
      published, or the source of a package whose internals it uses, which it was built against: it requires that
      package's exact version (.github/scripts/lib/ExactVersionDependencies.ps1). And only with -Replace. Without it,
      bump the version instead.

    The output names each version published; reference exactly those versions from the consumer. A consumer commit
    referencing one can be pushed once the shared feed or nuget.org serves it. Once nuget.org has a version,
    C-Clear-ReleasedLocalBuilds removes the local build of it, and a user-level SessionStart hook runs that in
    every Claude session on this machine.

    .PARAMETER Replace
    Replace a version already in the feed whose package source, or the source of a package whose internals it uses, has
    changed since: the feed gets the new build, and the old one is removed from the NuGet global packages folder so every
    restore on this machine extracts the new one.

    .EXAMPLE
    C-Publish-ToPendingReleaseFeed
    #>
    [CmdletBinding()]
    [Diagnostics.CodeAnalysis.SuppressMessageAttribute('PSUseApprovedVerbs', '')]
    [Diagnostics.CodeAnalysis.SuppressMessageAttribute('PSAvoidGlobalVars', '')]
    param(
        [switch]$Replace
    )

    # Stop at the first error, inherited by every function this calls: a failed lookup must never read as
    # "nuget.org has not released it" or "has released it", and carry on deleting or publishing on that misreading.
    $ErrorActionPreference = 'Stop'

    Assert-NoReleaseIsPublishing 'C-Publish-ToPendingReleaseFeed'
    Invoke-PendingReleasePublication -Command 'C-Publish-ToPendingReleaseFeed' -Replace:$Replace
}
