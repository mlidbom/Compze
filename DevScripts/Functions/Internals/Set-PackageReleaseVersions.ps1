function Set-PackageReleaseVersions {
    [CmdletBinding()]
    param(
        [string[]]$PackageId,
        [switch]$Patch,
        [string[]]$PatchPackageId = @(),
        [string]$TrialVersionSuffix
    )

    $ErrorActionPreference = 'Stop'

    function Get-ReleasePackages {
        $tags = @(git -C $script:CompzeRoot tag --list '*/v*')
        foreach ($package in GetPublishablePackagesUnderSrc) {
            $folder = Join-Path $script:CompzeRoot $package.ProjectFolder
            $changelog = Join-Path $folder 'CHANGELOG.md'
            if (-not $TrialVersionSuffix -and -not (Test-Path -LiteralPath $changelog)) { continue }
            [PSCustomObject]@{
                PackageId   = $package.PackageId
                Version     = $package.Version
                ProjectFile = Join-Path $folder "$($package.PackageId).csproj"
                Changelog   = $changelog
                IsReleased  = $tags -contains "$($package.PackageId)/v$($package.Version)"
            }
        }
    }

    function Get-PackagesAwaitingRelease($Packages) {
        $Packages | Where-Object { -not $_.IsReleased -and ($TrialVersionSuffix -or
            (Get-TopChangelogSection (Read-ReleaseTextFile $_.Changelog).Lines).Version -eq $_.Version) }
    }

    function Get-PackagesToPrepareForTheInternalsTheyUse($Packages, $ToPrepare, $AlreadyAwaitingRelease, $PackagesWhoseInternalsEachUses) {
        # The packages at a released version that use the internals of a package the release releases, one of $ToPrepare
        # or one already awaiting release, or of one this adds: each as a preparation, with what its changelog gained and
        # the packages whose internals it uses as its reason. -PackageId doesn't limit them: the release can't leave them
        # behind, since each requires the exact version of the packages whose internals it uses.
        $released = @(@($ToPrepare | ForEach-Object { $_.Package.PackageId }) + @($AlreadyAwaitingRelease | ForEach-Object { $_.PackageId }))
        $added = @(GetPackagesThatUseTheInternalsOf $released $PackagesWhoseInternalsEachUses)
        $releasedTogether = $released + $added
        foreach ($package in @($Packages | Where-Object { $_.IsReleased -and $added -contains $_.PackageId })) {
            $usesTheInternalsOf = @($PackagesWhoseInternalsEachUses[$package.PackageId] | Where-Object { $releasedTogether -contains $_ })
            $gainedLines = @(if (-not $TrialVersionSuffix) { Get-ChangelogLinesGainedSinceTheRelease $package })
            [PSCustomObject]@{
                Package     = $package
                GainedLines = $gainedLines
                Patch       = -not ($gainedLines | Where-Object { $_.Trim() })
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

    $packages = @(Get-ReleasePackages)
    $alreadyAwaitingRelease = @(Get-PackagesAwaitingRelease $packages)
    $changedSinceRelease = @(if ($TrialVersionSuffix) { GetUnacknowledgedUnreleasedChanges | ForEach-Object PackageId })
    $toPrepare = @(foreach ($package in $packages) {
        if (-not $package.IsReleased -or ($PackageId -and $PackageId -notcontains $package.PackageId)) { continue }
        if ($changedSinceRelease -contains $package.PackageId) {
            [PSCustomObject]@{ Package = $package; GainedLines = @(); Reason = 'its shipped files'; Patch = $false }
            continue
        }
        $gainedLines = @(Get-ChangelogLinesGainedSinceTheRelease $package)
        if ($gainedLines | Where-Object { $_.Trim() }) { [PSCustomObject]@{ Package = $package; GainedLines = $gainedLines; Reason = 'its changelog'; Patch = $false } }
    })
    $packagesWhoseInternalsEachUses = ReadPackagesWhoseInternalsEachPackageUses @($packages | ForEach-Object { $_.PackageId })
    $toPrepare += @(Get-PackagesToPrepareForTheInternalsTheyUse $packages $toPrepare $alreadyAwaitingRelease $packagesWhoseInternalsEachUses)
    if ($toPrepare.Count -eq 0 -and @($alreadyAwaitingRelease | Where-Object { -not $PackageId -or $PackageId -contains $_.PackageId }).Count -eq 0) {
        Write-Host "Nothing to prepare: no released package's changelog has gained entries since its release."
        return
    }

    $notPrepared = @($PatchPackageId | Where-Object { @($toPrepare | ForEach-Object { $_.Package.PackageId }) -notcontains $_ })
    if ($notPrepared.Count -gt 0) { throw "C-Prepare-Release refuses, and prepared nothing: -PatchPackageId names packages it doesn't prepare in this run: $($notPrepared -join ', ')." }

    if ($TrialVersionSuffix) {
        $toPrepare += @(foreach ($package in $alreadyAwaitingRelease) {
            [PSCustomObject]@{ Package = $package; GainedLines = @(); Reason = 'its unreleased version'; Patch = $false }
        })
    } else {
        $unacknowledgedUnreleasedChanges = @(GetUnacknowledgedUnreleasedChanges -PackagesBeingPrepared @($toPrepare | ForEach-Object { $_.Package.PackageId }))
        if ($unacknowledgedUnreleasedChanges.Count -gt 0) { throw "C-Prepare-Release refuses, and prepared nothing: $(FormatUnreleasedChangesRefusal $unacknowledgedUnreleasedChanges)" }
    }

    $prepared = @(foreach ($preparation in $toPrepare) {
        $newVersion = $preparation.Package.Version
        if ($preparation.Package.IsReleased) {
            $newVersion = Get-BumpedVersion $newVersion -Patch:($Patch -or $preparation.Patch -or $PatchPackageId -contains $preparation.Package.PackageId)
        }
        if ($TrialVersionSuffix) {
            $trialVersion = ($newVersion -split '-', 2)[0] + $TrialVersionSuffix
            if ([semver]$trialVersion -ge [semver]$newVersion) { throw "Trial version $trialVersion must precede its release $newVersion." }
            $newVersion = $trialVersion
            # This changelog lives only in the detached worktree. Give even a new package a nonempty section.
            Set-Content -LiteralPath $preparation.Package.Changelog -Value @("# $($preparation.Package.PackageId)", "", "## $newVersion", "", "- Local trial build of $($preparation.Package.PackageId).")
        } else {
            Split-ReleasedChangelogSection $preparation.Package $newVersion $preparation.GainedLines
        }
        Set-ProjectVersion $preparation.Package $newVersion
        [PSCustomObject]@{ PackageId = $preparation.Package.PackageId; From = $preparation.Package.Version; To = $newVersion; Reason = $preparation.Reason }
    })
    if ($prepared.Count -gt 0) { RemoveUnreleasedChangeAcknowledgements @($prepared | ForEach-Object { $_.PackageId }) }
    # Every version awaiting release gets its lines, also with -PackageId: a version prepared earlier that depends on a package
    # prepared now has a line naming that package's version, and the release checks every version's lines.
    $awaitingRelease = @(Get-PackagesAwaitingRelease (Get-ReleasePackages))

    [PSCustomObject]@{ Prepared = $prepared; AwaitingRelease = $awaitingRelease }
}
