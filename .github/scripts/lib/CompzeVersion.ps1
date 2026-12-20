# Compze's one version: every package Compze publishes is at the version CompzeVersion.props sets, at the repository's
# root, and every release publishes all of them at it (Magnus, 2026-12-18, topic b31487ed146f4a018724239fe21d2bc7).
# Compze's packages are the projects src/<PackageId>/<PackageId>.csproj that are packable. Before that, each project file
# stated a version of its own, as the commits of earlier releases still do, and such a version counts where it is stated.
#
# Used by the release scripts and by DevScripts. DevScripts dot-sources this file into an interactive PowerShell session,
# so nothing in it may call exit.

$script:CompzeVersionFile = 'CompzeVersion.props'

# The version of a package that is packable for local use only, such as test/Compze.Tests.Infrastructure: no release
# publishes it.
$script:LocalOnlyPackageVersion = '0.0.0-not-published-to-nuget'

function Read-CompzeVersion([string]$CompzeVersionFileText) {
    # The version that the text of CompzeVersion.props sets; $null for no text, as at a commit that has no such file.
    if (-not $CompzeVersionFileText) { return $null }
    $version = [regex]::Match($CompzeVersionFileText, '<Version>([^<]+)</Version>')
    if (-not $version.Success) { throw "$script:CompzeVersionFile sets no <Version>." }
    return $version.Groups[1].Value.Trim()
}

function Get-PublishedPackageVersion([string]$ProjectFileText, [string]$CompzeVersion) {
    # The version at which releases publish the package of a project src/<PackageId>/<PackageId>.csproj, from the text of
    # its project file and the version CompzeVersion.props sets at the same commit: the version the project file states,
    # if it states one, and Compze's version otherwise. $null for a project no release publishes: one that isn't packable,
    # or is packable for local use only.
    $statedVersion = [regex]::Match($ProjectFileText, '<Version>([^<]+)</Version>')
    if ($statedVersion.Success) {
        if ($statedVersion.Groups[1].Value.Trim() -eq $script:LocalOnlyPackageVersion) { return $null }
        return $statedVersion.Groups[1].Value.Trim()
    }
    if ($ProjectFileText -match '<IsPackable>\s*false\s*</IsPackable>') { return $null }
    return $CompzeVersion
}

function Get-CompzePackages([string]$RepositoryRoot) {
    # Each package that releases publish, of the repository at $RepositoryRoot: its PackageId, its Version, and its
    # Changelog, src/<PackageId>/CHANGELOG.md, from the repository's root. Ordered by package id.
    $compzeVersion = Read-CompzeVersion ([System.IO.File]::ReadAllText((Join-Path $RepositoryRoot $script:CompzeVersionFile)))
    foreach ($folder in @(Get-ChildItem -LiteralPath (Join-Path $RepositoryRoot 'src') -Directory | Sort-Object Name)) {
        $projectFile = Join-Path $folder.FullName "$($folder.Name).csproj"
        if (-not (Test-Path -LiteralPath $projectFile)) { continue }
        $version = Get-PublishedPackageVersion ([System.IO.File]::ReadAllText($projectFile)) $compzeVersion
        if ($version) { [PSCustomObject]@{ PackageId = $folder.Name; Version = $version; Changelog = "src/$($folder.Name)/CHANGELOG.md" } }
    }
}
