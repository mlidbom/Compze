function Set-PackageReleaseVersions {
    [CmdletBinding()]
    param(
        [string[]]$PackageId,
        [switch]$Patch,
        [string[]]$PatchPackageId = @()
    )

    $ErrorActionPreference = 'Stop'

    function Get-PackagesWithAChangelog([string[]]$PackageId) {
        # The packable projects under src that have a changelog, limited to $PackageId when given, each with whether its
        # <Version> has a release tag (<PackageId>/v<Version>).
        $tags = @(git -C $script:CompzeRoot tag --list "*/v*")
        foreach ($project in Get-ChildItem -Path (Join-Path $script:CompzeRoot "src") -Directory) {
            if ($PackageId -and $PackageId -notcontains $project.Name) { continue }
            $projectFile = Join-Path $project.FullName "$($project.Name).csproj"
            $changelog = Join-Path $project.FullName "CHANGELOG.md"
            if (-not ((Test-Path -LiteralPath $projectFile) -and (Test-Path -LiteralPath $changelog))) { continue }
            $versionMatch = [regex]::Match((Read-ReleaseTextFile $projectFile).Text, '<Version>([^<]+)</Version>')
            if (-not $versionMatch.Success) { continue }
            $version = $versionMatch.Groups[1].Value
            [PSCustomObject]@{
                PackageId     = $project.Name
                Version       = $version
                ProjectFile   = $projectFile
                Changelog     = $changelog
                IsReleased    = $tags -contains "$($project.Name)/v$version"
            }
        }
    }

    function Get-PackagesAwaitingRelease([string[]]$PackageId) {
        # The packages whose version has no release tag, and has its changelog section: prepared, now or before.
        Get-PackagesWithAChangelog $PackageId | Where-Object { -not $_.IsReleased -and (Get-TopChangelogSection (Read-ReleaseTextFile $_.Changelog).Lines).Version -eq $_.Version }
    }

    function Get-PackagesToPrepareForTheInternalsTheyUse($ToPrepare, $PackagesWhoseInternalsEachUses) {
        # The packages at a released version that use the internals of a package the release releases, one of $ToPrepare
        # or one already awaiting release, or of one this adds: each as a preparation, with what its changelog gained and
        # the packages whose internals it uses as its reason. -PackageId doesn't limit them: the release can't leave them
        # behind, since each requires the exact version of the packages whose internals it uses.
        $released = @(@($ToPrepare | ForEach-Object { $_.Package.PackageId }) + @(Get-PackagesAwaitingRelease | ForEach-Object { $_.PackageId }))
        $added = @(GetPackagesThatUseTheInternalsOf $released $PackagesWhoseInternalsEachUses)
        $releasedTogether = $released + $added
        foreach ($package in @(Get-PackagesWithAChangelog | Where-Object { $_.IsReleased -and $added -contains $_.PackageId })) {
            $usesTheInternalsOf = @($PackagesWhoseInternalsEachUses[$package.PackageId] | Where-Object { $releasedTogether -contains $_ })
            [PSCustomObject]@{
                Package     = $package
                GainedLines = @(Get-ChangelogLinesGainedSinceTheRelease $package)
                Reason      = "uses the internals of $($usesTheInternalsOf -join ', ')"
            }
        }
    }

    function Get-ChangelogLinesGainedSinceTheRelease($Package) {
        # The lines of the changelog's top section that its text at the release tag doesn't have, in their order. The top
        # section must be the released version's.
        $current = Get-TopChangelogSection (Read-ReleaseTextFile $Package.Changelog).Lines
        if ($current.Version -ne $Package.Version) {
            throw "C-Prepare-Release: the top section of src/$($Package.PackageId)/CHANGELOG.md is $($current.Version), but the package's version, which has a release tag, is $($Package.Version)."
        }
        $released = Get-ReleasedChangelogSection $Package
        $releasedLineCounts = @{}
        foreach ($line in $released.BodyLines) { $releasedLineCounts[$line] = 1 + [int]$releasedLineCounts[$line] }
        foreach ($line in $current.BodyLines) {
            if ([int]$releasedLineCounts[$line] -gt 0) { $releasedLineCounts[$line]--; continue }
            $line
        }
    }

    function Get-ReleasedChangelogSection($Package) {
        # The released version's section of the changelog, as it was at the release tag.
        $changelogAtTheTag = Read-CompzeFileAtRevision -Revision "$($Package.PackageId)/v$($Package.Version)" -Path "src/$($Package.PackageId)/CHANGELOG.md"
        if ($null -eq $changelogAtTheTag) { throw "C-Prepare-Release: can't read src/$($Package.PackageId)/CHANGELOG.md at the release tag $($Package.PackageId)/v$($Package.Version)." }
        $section = Get-ChangelogSectionsWithLines @($changelogAtTheTag | ForEach-Object { $_.TrimEnd("`r") }) | Where-Object { $_.Version -eq $Package.Version } | Select-Object -First 1
        if (-not $section) { throw "C-Prepare-Release: src/$($Package.PackageId)/CHANGELOG.md had no $($Package.Version) section at its release tag." }
        return $section
    }

    function Split-ReleasedChangelogSection($Package, [string]$NewVersion, [string[]]$GainedLines) {
        # Puts a section for the new version, holding the gained lines, above the top section, and restores the top section
        # to its released text.
        $file = Read-ReleaseTextFile $Package.Changelog
        $top = Get-TopChangelogSection $file.Lines
        $released = Get-ReleasedChangelogSection $Package
        $newSection = @("## $NewVersion", "") + @($GainedLines | Where-Object { $_.Trim() }) + @("")
        $lines = @($file.Lines[0..($top.HeadingIndex - 1)]) + $newSection + @($file.Lines[$top.HeadingIndex]) + $released.BodyLines +
                 @(if ($top.EndIndex -lt $file.Lines.Count) { $file.Lines[$top.EndIndex..($file.Lines.Count - 1)] })
        Write-ReleaseTextFile $file $lines
    }

    function Get-BumpedVersion([string]$Version, [switch]$Patch) {
        $match = [regex]::Match($Version, '^(\d+)\.(\d+)\.(\d+)(-.+)?$')
        if (-not $match.Success) { throw "C-Prepare-Release: can't bump the version '$Version': it isn't <major>.<minor>.<patch>[-<prerelease>]." }
        $major = [int]$match.Groups[1].Value
        $minor = [int]$match.Groups[2].Value
        $patchNumber = [int]$match.Groups[3].Value
        $prerelease = $match.Groups[4].Value
        if ($Patch) { return "$major.$minor.$($patchNumber + 1)$prerelease" }
        return "$major.$($minor + 1).0$prerelease"
    }

    function Set-ProjectVersion($Package, [string]$NewVersion) {
        $file = Read-ReleaseTextFile $Package.ProjectFile
        $text = $file.Text.Replace("<Version>$($Package.Version)</Version>", "<Version>$NewVersion</Version>")
        Write-ReleaseTextFile $file ($text -split "`n")
    }

    . (Join-Path $script:CompzeRoot ".github/scripts/lib/ExactVersionDependencies.ps1")
    . (Join-Path $script:CompzeRoot ".github/scripts/lib/UnreleasedChanges.ps1")

    $toPrepare = @(foreach ($package in @(Get-PackagesWithAChangelog $PackageId | Where-Object IsReleased)) {
        $gainedLines = @(Get-ChangelogLinesGainedSinceTheRelease $package)
        if ($gainedLines | Where-Object { $_.Trim() }) { [PSCustomObject]@{ Package = $package; GainedLines = $gainedLines; Reason = 'its changelog' } }
    })
    $packagesWhoseInternalsEachUses = ReadPackagesWhoseInternalsEachPackageUses @(Get-PackagesWithAChangelog | ForEach-Object { $_.PackageId })
    $toPrepare += @(Get-PackagesToPrepareForTheInternalsTheyUse $toPrepare $packagesWhoseInternalsEachUses)
    if ($toPrepare.Count -eq 0 -and @(Get-PackagesAwaitingRelease $PackageId).Count -eq 0) {
        Write-Host "Nothing to prepare: no released package's changelog has gained entries since its release."
        return
    }

    $notPrepared = @($PatchPackageId | Where-Object { @($toPrepare | ForEach-Object { $_.Package.PackageId }) -notcontains $_ })
    if ($notPrepared.Count -gt 0) { throw "C-Prepare-Release refuses, and prepared nothing: -PatchPackageId names packages it doesn't prepare in this run: $($notPrepared -join ', ')." }

    $unacknowledgedUnreleasedChanges = @(GetUnacknowledgedUnreleasedChanges -PackagesBeingPrepared @($toPrepare | ForEach-Object { $_.Package.PackageId }))
    if ($unacknowledgedUnreleasedChanges.Count -gt 0) { throw "C-Prepare-Release refuses, and prepared nothing: $(FormatUnreleasedChangesRefusal $unacknowledgedUnreleasedChanges)" }

    $prepared = @(foreach ($preparation in $toPrepare) {
        $gainedNothing = -not ($preparation.GainedLines | Where-Object { $_.Trim() })
        $newVersion = Get-BumpedVersion $preparation.Package.Version -Patch:($Patch -or $gainedNothing -or $PatchPackageId -contains $preparation.Package.PackageId)
        Set-ProjectVersion $preparation.Package $newVersion
        Split-ReleasedChangelogSection $preparation.Package $newVersion $preparation.GainedLines
        [PSCustomObject]@{ PackageId = $preparation.Package.PackageId; From = $preparation.Package.Version; To = $newVersion; Reason = $preparation.Reason }
    })
    if ($prepared.Count -gt 0) { RemoveUnreleasedChangeAcknowledgements @($prepared | ForEach-Object { $_.PackageId }) }
    # Every version awaiting release gets its lines, also with -PackageId: a version prepared earlier that depends on a package
    # prepared now has a line naming that package's version, and the release checks every version's lines.
    $awaitingRelease = @(Get-PackagesAwaitingRelease)

    [PSCustomObject]@{ Prepared = $prepared; AwaitingRelease = $awaitingRelease }
}
