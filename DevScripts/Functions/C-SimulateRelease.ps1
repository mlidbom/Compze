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

    It refuses, before anything else, while a Create Releases run's pack, shared-feed or
    github-releases job is unfinished (.github/scripts/lib/ReleaseRunsStillPublishing.ps1),
    as the release itself refuses. Then, before packing, as C-Prepare-Release refuses, while
    a changelog's section for a released version differs from what its release published
    (Assert-ReleasedChangelogSectionsAreAsReleased), and while the version awaits its release
    and a changelog has entries in its ## Unreleased section, which would be in no release's
    notes: run C-Prepare-Release again, which moves them into the version's section.

    Release detection is driven entirely by local git tags, so the run first fetches every
    remote's tags (git fetch --all --tags). Without this, a clone
    whose tags lag behind the remote reports already-released packages as pending. If the
    fetch fails (e.g. offline) the run continues with a warning that tags may be stale.

    Use -NoBuild to skip building when only iterating on changelogs or versions.
    Use -NoPack to skip both building and packing, using existing nupkg files.
    Use -Verbose to show each release's tag and the files it publishes too.
    Use -MaxCpuCount for how many MSBuild nodes build and pack, 8 by default, or one for each
    logical processor on a machine with fewer: C-Pack's -MaxCpuCount. MSBuild keeps its nodes
    for later builds unless the environment variable MSBUILDDISABLENODEREUSE is 1.

    .EXAMPLE
    C-SimulateRelease

    .EXAMPLE
    C-SimulateRelease -NoBuild
    Skips building, just repacks and checks changelogs.

    .EXAMPLE
    C-SimulateRelease -NoPack
    Skips building and packing, just checks existing packages against changelogs.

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
        [ValidateRange(1, [int]::MaxValue)][int]$MaxCpuCount = $script:DefaultMaxCpuCount
    )

    . (Join-Path $script:CompzeRoot ".github/scripts/lib/CompzeVersion.ps1")
    Assert-NoReleaseIsPublishing 'C-SimulateRelease'
    Update-CompzeReleaseTags
    Assert-ReleasedChangelogSectionsAreAsReleased 'C-SimulateRelease'
    $version = ReadCompzeVersion ([System.IO.File]::ReadAllText((Join-Path $script:CompzeRoot $script:CompzeVersionFile)))
    if (-not @(git -C $script:CompzeRoot tag --list "*/v$version")) { Assert-NoChangelogEntryAwaitsPreparation 'C-SimulateRelease' }

    if (-not $NoPack) {
        C-Pack -CI -NoBuild:$NoBuild -MaxCpuCount $MaxCpuCount
        if ($global:LASTEXITCODE -ne 0) { return }
    }

    $extraParams = @{}
    if ($VerbosePreference -eq 'Continue') { $extraParams.Verbose = $true }
    & "$script:CompzeRoot/.github/scripts/Invoke-ReleaseChecks.ps1" @extraParams

    if ($LASTEXITCODE -ne 0) { throw "C-SimulateRelease failed validation. See the release check above." }
}
