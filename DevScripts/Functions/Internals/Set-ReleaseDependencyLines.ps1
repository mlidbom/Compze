function Set-ReleaseDependencyLines($AwaitingRelease) {
    function Set-DependencyLine($Package, [string]$LineLead, [string]$ExpectedLine) {
        # Makes the top section's line that starts with $LineLead, which states something about the version's Compze
        # dependencies, the expected one, the section's last line: removes the line when none is expected. In a section
        # with no other line, it goes below the blank line under the heading.
        $file = Read-ReleaseTextFile $Package.Changelog
        $top = Get-TopChangelogSection $file.Lines
        $body = @($top.BodyLines | Where-Object { -not $_.StartsWith($LineLead) })
        $lastContentIndex = $body.Count - 1
        while ($lastContentIndex -ge 0 -and -not $body[$lastContentIndex].Trim()) { $lastContentIndex-- }
        if ($lastContentIndex -lt 0 -and $body.Count -gt 0) { $lastContentIndex = 0 }
        $newBody = @(if ($lastContentIndex -ge 0) { $body[0..$lastContentIndex] }) + @(if ($ExpectedLine) { $ExpectedLine }) +
                   @(if ($lastContentIndex + 1 -lt $body.Count) { $body[($lastContentIndex + 1)..($body.Count - 1)] })
        if (($newBody -join "`n") -eq ($top.BodyLines -join "`n")) { return }
        $lines = @($file.Lines[0..$top.HeadingIndex]) + $newBody + @(if ($top.EndIndex -lt $file.Lines.Count) { $file.Lines[$top.EndIndex..($file.Lines.Count - 1)] })
        Write-ReleaseTextFile $file $lines
    }

    . (Join-Path $script:CompzeRoot ".github/scripts/lib/DependencyFloors.ps1")
    . (Join-Path $script:CompzeRoot ".github/scripts/lib/ExactVersionDependencies.ps1")
    . (Join-Path $script:CompzeRoot ".github/scripts/lib/PublicFeeds.ps1")
    . (Join-Path $script:CompzeRoot ".github/scripts/lib/PackageManifests.ps1")
    $publishedVersions = Get-PublishedVersions -PackageId @($AwaitingRelease | ForEach-Object { $_.PackageId })
    foreach ($package in $AwaitingRelease) {
        $previousVersion = @($publishedVersions[$package.PackageId] | Where-Object { [semver]$_ -lt [semver]$package.Version }) | Select-Object -Last 1
        if (-not $previousVersion) { continue }
        $previousManifest = ReadPublishedPackageManifest $package.PackageId $previousVersion
        $manifest = ReadNupkgManifest (Join-Path $script:CompzeRoot "nupkgs/$($package.PackageId).$($package.Version).nupkg")
        #bug: a .NET tool's package, such as Compze.DbPool.Service, lists no dependencies, as it carries what it uses, so
        #   neither line below is ever written for it. A tool bumped only because it uses the internals of a package the
        #   release releases gets an empty section, which the release's changelog check refuses. It needs a line of its own
        #   saying what it is built with, as Compze.DbPool.Service 0.5.2-alpha's was written by hand (2026-12-05).
        Set-DependencyLine $package $script:RaisedDependencyFloorsLineLead (FormatRaisedDependencyFloorsLine @(GetDependencyFloorsRaisedAcrossAMinorVersion $previousManifest $manifest))
        Set-DependencyLine $package $script:ExactVersionDependenciesLineLead (FormatExactVersionDependenciesLine @(GetExactVersionDependenciesChanged $previousManifest $manifest))
    }

}
