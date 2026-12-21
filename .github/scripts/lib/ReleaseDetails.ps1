# What the release says: of each package it publishes, the package's changelog section for its version (see
# Changelogs.ps1), its release notes; and of them all, the notes of the GitHub release. Needs Changelogs.ps1 dot-sourced too.

function Find-PackageReleaseDetails($Package) {
    # Finds the CHANGELOG.md for a package and extracts the section for its version.
    # Returns an object with ChangelogContent added, or $null if changelog is missing/empty.
    $changelogPath = Find-ProjectChangelogPath $Package.PackageName
    if (-not $changelogPath) { return $null }

    $changelogContent = Get-VersionChangelogSection $changelogPath $Package.Version
    if (-not $changelogContent) { return $null }

    return [PSCustomObject]@{
        PackageName      = $Package.PackageName
        Version          = $Package.Version
        ChangelogContent = $changelogContent
    }
}

function Get-PackageReleaseDetails($Packages) {
    # Resolves changelogs for all packages. Fails if any are missing.
    $errors = @()
    $result = @()

    foreach ($pkg in $Packages) {
        $resolved = Find-PackageReleaseDetails $pkg
        if ($resolved) {
            $result += $resolved
        } else {
            $changelogPath = Find-ProjectChangelogPath $pkg.PackageName
            if (-not $changelogPath) {
                $errors += "Missing CHANGELOG.md for $($pkg.PackageName)"
            } else {
                $errors += "No changelog entry for version $($pkg.Version) in $changelogPath"
            }
        }
    }

    if ($errors.Count -gt 0) {
        Write-Host "`n::error::Changelog validation failed:" -ForegroundColor Red
        foreach ($err in $errors) { Write-Host "  - $err" -ForegroundColor Red }
        exit 1
    }

    return $result
}

function Format-GitHubReleaseNotes($Packages) {
    # The notes of the one GitHub release of a Compze version: the changelog section of each package with changes of its own.
    $changed = @($Packages | Where-Object { $_.ChangelogContent -cne $script:UnchangedPackageEntry })
    $sections = @($changed | ForEach-Object { "## $($_.PackageName)`n`n$($_.ChangelogContent)" })
    return (@($sections) + "---`n`nEvery Compze package is released at this version. Those not named above have no changes of their own.") -join "`n`n"
}
