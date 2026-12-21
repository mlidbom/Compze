# A package's changelog (src/<PackageName>/CHANGELOG.md) and its sections, one per version. A version's section is what
# its release says it changed: its package's release notes, and its part of the GitHub release's notes. Used by the
# release scripts and by DevScripts. DevScripts dot-sources this file into an interactive PowerShell session, so nothing
# in it may call exit.

# The section of a package with no changes of its own in a release: every release publishes all of Compze's packages.
$script:UnchangedPackageEntry = "- No changes of its own: every release publishes all of Compze's packages."

function Find-ProjectChangelogPath([string]$PackageName) {
    # The package's CHANGELOG.md; $null when it has none. Relative to the current directory, which must be the
    # repository root.
    $projectDir = Get-ChildItem -Path "src" -Directory -Filter $PackageName | Select-Object -First 1
    if (-not $projectDir) { return $null }
    $path = Join-Path $projectDir.FullName "CHANGELOG.md"
    if (-not (Test-Path $path)) { return $null }
    return $path
}

function Get-ChangelogSections([string[]]$ChangelogLines) {
    # The changelog's sections, in the changelog's order, newest first: for each "## <version>" heading, the version and
    # the text up to the next "## " heading, trimmed ($null when there is none). A heading may say more after its
    # version, as "## 0.2.0-alpha.1 *(as Compze.Utilities.Testing.Must)*" does: the version is its first word. The
    # destination repositories follow the Keep a Changelog format, "## [0.15.0-alpha] - 2026-12-05", with
    # "## [Unreleased]" on top: the version is the first word without its brackets, and Unreleased is no version.
    $sections = @()
    $heading = $null
    $bodyLines = @()
    foreach ($line in $ChangelogLines) {
        if ($line -match '^## ') {
            if ($heading) { $sections += New-ChangelogSection $heading $bodyLines }
            $heading = $line
            $bodyLines = @()
        } elseif ($heading) {
            $bodyLines += $line
        }
    }
    if ($heading) { $sections += New-ChangelogSection $heading $bodyLines }
    return $sections
}

function Get-VersionChangelogSection([string]$ChangelogPath, [string]$Version) {
    # The text of the version's section in the changelog file; $null when it has no such section, or an empty one.
    $section = @(Get-ChangelogSections (Get-Content $ChangelogPath)) | Where-Object { $_.Version -eq $Version } | Select-Object -First 1
    if (-not $section) { return $null }
    return $section.Content
}

function New-ChangelogSection([string]$Heading, [string[]]$BodyLines) {
    $content = ($BodyLines -join "`n").Trim()
    return [PSCustomObject]@{
        Version = ($Heading.Substring(3).Trim() -split '\s+')[0].Trim('[', ']')
        Content = if ($content) { $content } else { $null }
    }
}
