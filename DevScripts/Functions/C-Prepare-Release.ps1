# NOTE: Scripts that make changes should NOT log everything they do. They should only write output if something goes wrong.
function C-Prepare-Release {
    <#
    .SYNOPSIS
    Prepares the next release of Compze: raises its one version, and moves each changelog's unreleased entries into a section for it

    .DESCRIPTION
    Every release publishes all of Compze's packages at one version, the one CompzeVersion.props sets. On main, that is the
    version last released. Preparing the next release, after the last merge of main:
    - Raises the version above main's: the minor version by default, the patch version with -Patch, or to -Version. The
      prerelease label stays.
    - Gives each package's changelog, src/<PackageId>/CHANGELOG.md, a section for the new version below its ## Unreleased
      section, and moves the entries of ## Unreleased into it. A package with none gets the one entry that says it has no
      changes of its own.

    Running it again prepares the same release: the entries ## Unreleased has gained since join the new version's section.
    With -Patch or -Version, or after main has released meanwhile, the section is renamed for the version it raises to now.

    It refuses, changing nothing:
    - when main has commits that the checkout hasn't merged: the release must come after main's;
    - when a section of a changelog, for a version that has its release tag, differs from what that release published:
      an entry there is in no release's notes (Assert-ReleasedChangelogSectionsAreAsReleased);
    - when a package has no changelog;
    - when no changelog has entries: a release's notes say what it changes;
    - when the version isn't higher than every version a release has published of a Compze package, as -Version may be;
    - while a Create Releases run hasn't finished publishing (.github/scripts/lib/ReleaseRunsStillPublishing.ps1).

    Returns the version before and after, and the packages with changes of their own: those whose changelog had entries.
    Review the changes with git diff, then run C-SimulateRelease, which checks them as the release will.

    .PARAMETER Patch
    Raise the patch version instead of the minor version: for a release whose changes no consumer meets.

    .PARAMETER Version
    The version to raise to, instead of the next minor or patch version: such as the first release at one version, which
    no version on main precedes.

    .EXAMPLE
    C-Prepare-Release

    .EXAMPLE
    C-Prepare-Release -Patch
    #>
    [CmdletBinding()]
    [Diagnostics.CodeAnalysis.SuppressMessageAttribute('PSUseApprovedVerbs', '')]
    param(
        [switch]$Patch,
        [string]$Version
    )

    $ErrorActionPreference = 'Stop'
    . (Join-Path $script:CompzeRoot ".github/scripts/lib/CompzeVersion.ps1")

    # The helpers come first: PowerShell knows a function only once its definition has run.

    function Get-RaisedVersion([string]$version) {
        $match = [regex]::Match($version, '^(\d+)\.(\d+)\.(\d+)(-.+)?$')
        if (-not $match.Success) { throw "C-Prepare-Release: can't raise the version '$version': it isn't <major>.<minor>.<patch>[-<prerelease>]." }
        $major = [int]$match.Groups[1].Value
        $minor = [int]$match.Groups[2].Value
        $patchNumber = [int]$match.Groups[3].Value
        $prerelease = $match.Groups[4].Value
        if ($Patch) { return "$major.$minor.$($patchNumber + 1)$prerelease" }
        return "$major.$($minor + 1).0$prerelease"
    }

    function ConvertTo-SemanticVersion([string]$version) {
        # $null for a version that isn't one, such as a heading's word in an old changelog.
        $semanticVersion = $null
        if ([System.Management.Automation.SemanticVersion]::TryParse($version, [ref]$semanticVersion)) { return $semanticVersion }
        return $null
    }

    function Get-NewestReleasedVersion([string[]]$packageIds) {
        # The highest version that a release tag names of one of the packages, with the package.
        $releases = @(foreach ($tag in @(git -C $script:CompzeRoot tag --list '*/v*')) {
            $packageId, $tagVersion = $tag -split '/v', 2
            $semanticVersion = ConvertTo-SemanticVersion $tagVersion
            if ($packageIds -contains $packageId -and $semanticVersion) { [PSCustomObject]@{ PackageId = $packageId; Version = $semanticVersion } }
        })
        @($releases | Sort-Object Version) | Select-Object -Last 1
    }

    function Set-ReleaseSection($changelog, [string]$awaitingAbove) {
        # Moves the entries of ## Unreleased, and of the sections of versions above $awaitingAbove, those of an earlier run,
        # into a section for $newVersion. Returns whether the package has changes of its own.
        $awaiting = @($changelog.Sections | Where-Object { $sectionVersion = ConvertTo-SemanticVersion $_.Version; $sectionVersion -and $sectionVersion -gt [semver]$awaitingAbove })
        $entries = @(@($awaiting | ForEach-Object { $_.Entries }) + @($changelog.Unreleased) | Where-Object { $_ -cne $script:NoChangesOfItsOwnEntry })
        $changelog.Unreleased = @()
        $changelog.Sections = @([PSCustomObject]@{ Version = $newVersion; Heading = "## $newVersion"; Entries = $(if ($entries.Count -gt 0) { $entries } else { @($script:NoChangesOfItsOwnEntry) }) }) +
                              @($changelog.Sections | Where-Object { $awaiting -notcontains $_ })
        return $entries.Count -gt 0
    }

    Assert-NoReleaseIsPublishing 'C-Prepare-Release'
    Update-CompzeReleaseTags
    git -C $script:CompzeRoot merge-base --is-ancestor origin/main HEAD
    if ($LASTEXITCODE -ne 0) { throw "C-Prepare-Release refuses, and changed nothing: main has commits this checkout hasn't merged, and the release must come after main's. Merge origin/main, then prepare." }
    Assert-ReleasedChangelogSectionsAreAsReleased 'C-Prepare-Release'

    $packages = @(GetCompzePackages $script:CompzeRoot)
    $withoutChangelog = @($packages | Where-Object { -not (Test-Path -LiteralPath (Join-Path $script:CompzeRoot $_.Changelog)) })
    if ($withoutChangelog.Count -gt 0) { throw "C-Prepare-Release refuses, and changed nothing: these packages have no src/<PackageId>/CHANGELOG.md, whose sections are their releases' notes: $(@($withoutChangelog.PackageId) -join ', '). Give each one, with a '# <PackageId>' title and a '$script:UnreleasedHeading' section." }

    $versionFile = Read-ReleaseTextFile (Join-Path $script:CompzeRoot $script:CompzeVersionFile)
    $versionBefore = ReadCompzeVersion $versionFile.Text
    $mainVersion = ReadCompzeVersion ((Read-CompzeFileAtRevision -Revision origin/main -Path $script:CompzeVersionFile) -join "`n")
    if (-not $Version -and -not $mainVersion) { throw "C-Prepare-Release refuses, and changed nothing: main has no $script:CompzeVersionFile whose version to raise. Give the version with -Version." }
    $newVersion = if ($Version) { $Version } else { Get-RaisedVersion $mainVersion }
    if (-not (ConvertTo-SemanticVersion $newVersion)) { throw "C-Prepare-Release refuses, and changed nothing: '$newVersion' isn't a version." }
    $newestReleased = Get-NewestReleasedVersion @($packages.PackageId)
    if ($newestReleased -and [semver]$newVersion -le $newestReleased.Version) { throw "C-Prepare-Release refuses, and changed nothing: $newVersion isn't higher than $($newestReleased.Version), which a release published of $($newestReleased.PackageId)." }
    if ($mainVersion -and [semver]$newVersion -le [semver]$mainVersion) { throw "C-Prepare-Release refuses, and changed nothing: $newVersion isn't higher than main's version, $mainVersion." }
    # The sections of versions above the newest released are those an earlier run prepared.
    $awaitingAbove = if ($mainVersion) { $mainVersion } elseif ($newestReleased) { "$($newestReleased.Version)" } else { '0.0.0' }

    $preparations = @(foreach ($package in $packages) {
        $changelog = Read-ReleaseChangelog (Join-Path $script:CompzeRoot $package.Changelog)
        [PSCustomObject]@{ PackageId = $package.PackageId; Changelog = $changelog; HasChangesOfItsOwn = (Set-ReleaseSection $changelog $awaitingAbove) }
    })
    $withChangesOfTheirOwn = @($preparations | Where-Object HasChangesOfItsOwn | ForEach-Object PackageId)
    if ($withChangesOfTheirOwn.Count -eq 0) { throw "C-Prepare-Release refuses, and changed nothing: no changelog has entries in its $script:UnreleasedHeading section, and a release's notes say what it changes. Write the entries that describe the changes first." }

    foreach ($preparation in $preparations) { Write-ReleaseChangelog $preparation.Changelog }
    Write-ReleaseTextFile $versionFile ($versionFile.Text.Replace("<Version>$versionBefore</Version>", "<Version>$newVersion</Version>") -split "`n")

    [PSCustomObject]@{ From = $versionBefore; To = $newVersion; WithChangesOfTheirOwn = $withChangesOfTheirOwn }
}
