# NOTE: Scripts that make changes should NOT log everything they do. They should only write output if something goes wrong.
function C-SimulateRelease {
    <#
    .SYNOPSIS
    Simulates a release without publishing anything

    .DESCRIPTION
    Packs all projects with real versions (C-Pack -CI), which builds the whole solution in
    Release unless given -NoBuild or -NoPack, then runs the release's checks,
    as Create Releases' pack job runs them before it publishes anything
    (.github/scripts/Invoke-ReleaseChecks.ps1). This shows what the release would
    publish, including each new package and its changelog entry.

    Published means on a public feed: the shared feed, which serves a release minutes
    after its merge, or nuget.org (.github/scripts/lib/PublicFeeds.ps1). So it can run as
    soon as the release before has finished publishing, and refuses, before anything else,
    until then: while a Create Releases run's pack, shared-feed or github-releases job is
    unfinished (.github/scripts/lib/ReleaseRunsStillPublishing.ps1), as the release itself
    refuses, and while a version with a release tag is on neither feed, or one on a feed
    has no release tag.

    It refuses, before packing, as the release refuses, when a package that the release
    doesn't release, its version having a release tag, ships something that changed since
    that tag: its shipped files, its project folder's files but its CHANGELOG.md and its _docs
    and dev_docs folders, or its shipped dependencies, what its nuspec says it depends on, such
    as a version that CompzePackagesFromOtherRepositories.props sets
    (.github/scripts/lib/ShippedDependencies.ps1). The release would leave such a package at
    its released version, and a package released beside it that needs what changed would fail
    against it. The refusal names each package and its changed files and dependencies. Either
    give the package a changelog entry and run C-Prepare-Release, so that it is released, or,
    when its changed files ship nothing a consumer sees, acknowledge them with
    C-Acknowledge-UnreleasedChanges. A changed dependency always ships: only a release clears it.

    Release detection and the summary table are driven entirely by local git tags, so the
    run first fetches every remote's tags (git fetch --all --tags). Without this, a clone
    whose tags lag behind the remote reports already-released packages as pending. If the
    fetch fails (e.g. offline) the run continues with a warning that tags may be stale.

    Use -NoBuild to skip building when only iterating on changelogs or versions.
    Use -NoPack to skip both building and packing, using existing nupkg files.
    Use -NoSummary to skip the end-of-run summary table (which queries nuget.org).
    Use -Verbose to show each release's tag and the files it publishes too.
    Use -MaxCpuCount for how many MSBuild nodes build and pack, 8 by default, or one for each
    logical processor on a machine with fewer: C-Pack's -MaxCpuCount. MSBuild keeps its nodes
    for later builds unless the environment variable MSBUILDDISABLENODEREUSE is 1.

    The run ends with a summary table listing every package whose local version
    differs from its latest git tag or its latest version on nuget.org — useful
    for spotting failed publishes (TAG MISSING / NUGET MISSING) as well as the
    normal PENDING set.

    .EXAMPLE
    C-SimulateRelease

    .EXAMPLE
    C-SimulateRelease -NoBuild
    Skips building, just repacks and checks changelogs.

    .EXAMPLE
    C-SimulateRelease -NoPack
    Skips building and packing, just checks existing packages against changelogs.

    .EXAMPLE
    C-SimulateRelease -NoSummary
    Skips the nuget.org lookup at the end (faster, works offline).

    .EXAMPLE
    C-SimulateRelease -Verbose
    Shows each release's tag and the files it publishes too.
    #>
    [CmdletBinding()]
    [Diagnostics.CodeAnalysis.SuppressMessageAttribute('PSUseApprovedVerbs', '')]
    [Diagnostics.CodeAnalysis.SuppressMessageAttribute('PSAvoidGlobalVars', '')]
    param(
        [switch]$NoBuild,
        [switch]$NoPack,
        [switch]$NoSummary,
        [ValidateRange(1, [int]::MaxValue)][int]$MaxCpuCount = $script:DefaultMaxCpuCount
    )

    . (Join-Path $script:CompzeRoot ".github/scripts/lib/UnreleasedChanges.ps1")

    Assert-NoReleaseIsPublishing 'C-SimulateRelease'
    Update-CompzeReleaseTags

    $unacknowledgedUnreleasedChanges = @(GetUnacknowledgedUnreleasedChanges)
    if ($unacknowledgedUnreleasedChanges.Count -gt 0) { throw "C-SimulateRelease refuses: $(FormatUnreleasedChangesRefusal $unacknowledgedUnreleasedChanges)" }

    if (-not $NoPack) {
        C-Pack -CI -NoBuild:$NoBuild -MaxCpuCount $MaxCpuCount
        if ($global:LASTEXITCODE -ne 0) { return }
    }

    $extraParams = @{}
    if ($VerbosePreference -eq 'Continue') { $extraParams.Verbose = $true }
    if ($NoSummary) { $extraParams.NoSummary = $true }
    & "$script:CompzeRoot/.github/scripts/Invoke-ReleaseChecks.ps1" @extraParams

    if ($LASTEXITCODE -ne 0) { throw "C-SimulateRelease failed validation. See the release check above." }
}
