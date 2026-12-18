function Set-PackageReleaseVersions {
    [CmdletBinding()]
    param(
        [string[]]$PackageId,
        [switch]$Patch,
        [string[]]$PatchPackageId = @()
    )

    $ErrorActionPreference = 'Stop'

    function Get-ReleasePackages {
        $tags = @(git -C $script:CompzeRoot tag --list '*/v*')
        foreach ($folder in Get-ChildItem -Path $script:CompzeSrcRoot -Directory) {
            $projectFile = Join-Path $folder.FullName "$($folder.Name).csproj"
            $changelog = Join-Path $folder.FullName 'CHANGELOG.md'
            if (-not (Test-Path -LiteralPath $projectFile) -or -not (Test-Path -LiteralPath $changelog)) { continue }
            $version = [regex]::Match([System.IO.File]::ReadAllText($projectFile), '<Version>([^<]+)</Version>')
            if (-not $version.Success -or $version.Groups[1].Value -eq '0.0.0-not-published-to-nuget') { continue }
            [PSCustomObject]@{
                PackageId   = $folder.Name
                Version     = $version.Groups[1].Value
                ProjectFile = $projectFile
                Changelog   = $changelog
                IsReleased  = $tags -contains "$($folder.Name)/v$($version.Groups[1].Value)"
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

    $packages = @(Get-ReleasePackages)
    $toPrepare = @(foreach ($package in $packages) {
        if (-not $package.IsReleased -or ($PackageId -and $PackageId -notcontains $package.PackageId)) { continue }
        $gainedLines = @(Get-ChangelogLinesGainedSinceTheRelease $package)
        if ($gainedLines | Where-Object { $_.Trim() }) { [PSCustomObject]@{ Package = $package; GainedLines = $gainedLines } }
    })
    if ($toPrepare.Count -eq 0) {
        Write-Host "Nothing to prepare: no released package's changelog has gained entries since its release."
        return
    }

    $notPrepared = @($PatchPackageId | Where-Object { @($toPrepare | ForEach-Object { $_.Package.PackageId }) -notcontains $_ })
    if ($notPrepared.Count -gt 0) { throw "C-Prepare-Release refuses, and prepared nothing: -PatchPackageId names packages it doesn't prepare in this run: $($notPrepared -join ', ')." }

    foreach ($preparation in $toPrepare) {
        $newVersion = Get-BumpedVersion $preparation.Package.Version -Patch:($Patch -or $PatchPackageId -contains $preparation.Package.PackageId)
        Split-ReleasedChangelogSection $preparation.Package $newVersion $preparation.GainedLines
        Set-ProjectVersion $preparation.Package $newVersion
        [PSCustomObject]@{ PackageId = $preparation.Package.PackageId; From = $preparation.Package.Version; To = $newVersion }
    }
}
