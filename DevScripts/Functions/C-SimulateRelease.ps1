# NOTE: Scripts that make changes should NOT log everything they do. They should only write output if something goes wrong.
function C-SimulateRelease {
    <#
    .SYNOPSIS
    Simulates a release without publishing anything

    .DESCRIPTION
    Packs every package at its release version (C-Pack -CI), which builds the whole solution in Release unless given
    -NoBuild or -NoPack, then runs the release's checks, as Create Releases' pack job runs them before it publishes
    anything (.github/scripts/Invoke-ReleaseChecks.ps1). This shows what the release would publish: every Compze package
    at Compze's one version, and the notes of its GitHub release, the changelog sections of the packages with changes of
    their own.

    It rejects the release before packing and leaves files unchanged in these cases.
    - A released changelog section differs from the published release notes. C-Prepare-Release performs the same
      check (Assert-UnchangedReleasedChangelogSections).
    - The version awaits release and a package still has individual changelog entries under
      src/<PackageId>/changelog-entries, which would be in no release's notes: run C-Prepare-Release again, which moves
      them into the version's section.

    Whether the version is released already, and so has its release tag, v<version>, is read from the local git tags, so
    the run first fetches every remote's tags (git fetch --all --tags). If the fetch fails, as offline, the run goes on with
    a warning that the tags may be stale.

    Use -NoBuild to skip building when only iterating on changelogs or versions.
    Use -NoPack to skip both building and packing, using existing nupkg files.
    Use -Verbose to show the release's tag and the files it publishes too.
    Use -MaxCpuCount for how many MSBuild nodes build and pack, 8 by default, or one for each logical processor on a
    machine with fewer: C-Pack's -MaxCpuCount. MSBuild retains its nodes for later builds unless the environment variable
    MSBUILDDISABLENODEREUSE is 1.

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
    Shows the release's tag and the files it publishes too.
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
    Update-CompzeReleaseTags
    Assert-UnchangedReleasedChangelogSections 'C-SimulateRelease'
    $version = Read-CompzeVersion ([System.IO.File]::ReadAllText((Join-Path $script:CompzeRoot $script:CompzeVersionFile)))
    if (-not @(git -C $script:CompzeRoot tag --list "v$version")) { Assert-NoPendingChangelogEntries 'C-SimulateRelease' }

    if (-not $NoPack) {
        C-Pack -CI -NoBuild:$NoBuild -MaxCpuCount $MaxCpuCount
        if ($global:LASTEXITCODE -ne 0) { return }
    }

    $extraParams = @{}
    if ($VerbosePreference -eq 'Continue') { $extraParams.Verbose = $true }
    & "$script:CompzeRoot/.github/scripts/Invoke-ReleaseChecks.ps1" @extraParams

    if ($LASTEXITCODE -ne 0) { throw "C-SimulateRelease failed validation. See the release check above." }
}
