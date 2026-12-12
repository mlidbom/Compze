# Produces an end-of-run summary table showing every package whose local version
# differs from either its latest git tag or its newest version on the shared feed.
#
# Status values:
#   NEW           — never released; no tag and not on the shared feed.
#   UPDATED       — previously released; local version is ahead of both tag and the shared feed.
#   TAG MISSING   — local matches the shared feed's newest but no tag exists; the github-releases job of the release that
#                   published it failed, or the tags aren't fetched.
#   NOT PUBLISHED — local matches tag but the shared feed doesn't serve it; tagged release whose push never landed.
#   DRIFT         — some other mismatch (e.g. tag and the shared feed disagree with each other).
#
# Packages where local == latest tag == newest on the shared feed are omitted (already released cleanly). Needs
# SharedFeed.ps1 dot-sourced too.

function AsSemVerForSort([string]$Version) {
    if (-not $Version) { return $null }
    try {
        return [System.Management.Automation.SemanticVersion]::Parse($Version)
    } catch {
        return $null
    }
}

function GetLatestTagVersion([string]$PackageName) {
    $tagPrefix = "$PackageName/v"
    $tags = @(git tag --list "$tagPrefix*" 2>$null)
    if ($tags.Count -eq 0) { return $null }

    $versions = $tags | ForEach-Object { $_.Substring($tagPrefix.Length) } | Where-Object { $_ }
    if (-not $versions) { return $null }

    return $versions |
        Sort-Object -Property { AsSemVerForSort $_ } -Descending |
        Select-Object -First 1
}

function GetNewestPublishedVersionMap($PackageNames) {
    # Returns a hashtable: PackageName -> newest version on the shared feed (or $null if the feed lacks the package).
    $versionsByPackageName = GetPublishedVersionsMap $PackageNames
    $map = @{}
    foreach ($name in $PackageNames) {
        $versions = @($versionsByPackageName[$name])
        # GetPublishedVersionsMap returns versions in ascending semver order, so the last is the highest.
        $map[$name] = if ($versions.Count -gt 0) { $versions[-1] } else { $null }
    }
    return $map
}

function GetChangelogSummary([string]$Content) {
    # Returns the full changelog section, trimmed. Format-Table -Wrap renders each line on its own row.
    if (-not $Content) { return "" }
    return $Content.Trim()
}

function GetReleaseStatus([string]$Local, [string]$Tag, [string]$Published) {
    $hasTag = [bool]$Tag
    $isPublished = [bool]$Published
    $tagMatches = $hasTag -and ($Tag -eq $Local)
    $publishedMatches = $isPublished -and ($Published -eq $Local)

    if ($tagMatches -and $publishedMatches) { return "" }

    $localSv = AsSemVerForSort $Local
    $tagSv = AsSemVerForSort $Tag
    $publishedSv = AsSemVerForSort $Published

    $localAheadOfTag = ($null -eq $tagSv) -or ($localSv -gt $tagSv)
    $localAheadOfPublished = ($null -eq $publishedSv) -or ($localSv -gt $publishedSv)

    if ($localAheadOfTag -and $localAheadOfPublished) {
        if (-not $hasTag -and -not $isPublished) { return "NEW" }
        return "UPDATED"
    }
    if ($publishedMatches -and -not $tagMatches) { return "TAG MISSING" }
    if ($tagMatches -and -not $publishedMatches) { return "NOT PUBLISHED" }
    return "DRIFT"
}

function WriteSummaryReport($AllPackages, $ChangelogMap) {
    Write-Host ""
    Write-Host "── Summary ──"
    Write-Host "Looking up tags and the shared feed for $($AllPackages.Count) package(s)..."

    if (-not $ChangelogMap) { $ChangelogMap = @{} }

    $names = @($AllPackages | ForEach-Object { $_.PackageName })
    $publishedMap = GetNewestPublishedVersionMap $names

    $rows = @()
    foreach ($pkg in $AllPackages) {
        $tagVersion = GetLatestTagVersion $pkg.PackageName
        $publishedVersion = $publishedMap[$pkg.PackageName]
        $status = GetReleaseStatus $pkg.Version $tagVersion $publishedVersion
        if (-not $status) { continue }

        $rows += [PSCustomObject]@{
            Package   = $pkg.PackageName
            Local     = $pkg.Version
            Tag       = if ($tagVersion) { $tagVersion } else { "—" }
            Published = if ($publishedVersion) { $publishedVersion } else { "—" }
            Status    = $status
            Changelog = GetChangelogSummary $ChangelogMap[$pkg.PackageName]
        }
    }

    if ($rows.Count -eq 0) {
        Write-Host "Everything in sync. No drift detected."
        return
    }

    # Sort: problems first (DRIFT / TAG MISSING / NOT PUBLISHED), then UPDATED and NEW. Alphabetical within each.
    $statusPriority = @{ 'DRIFT' = 1; 'TAG MISSING' = 2; 'NOT PUBLISHED' = 3; 'UPDATED' = 4; 'NEW' = 5 }
    $rows |
        Sort-Object @{Expression={$statusPriority[$_.Status]}}, @{Expression='Package'} |
        Format-Table -AutoSize -Wrap |
        Out-Host

    $new = @($rows | Where-Object { $_.Status -eq 'NEW' }).Count
    $updated = @($rows | Where-Object { $_.Status -eq 'UPDATED' }).Count
    $drift = $rows.Count - $new - $updated
    Write-Host ("{0} new, {1} updated, {2} drift" -f $new, $updated, $drift)
}
