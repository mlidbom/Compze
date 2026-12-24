# Which of the packed packages a release publishes. Needs CompzeVersion.ps1, GitTagging.ps1, Changelogs.ps1 and
# ReleaseDetails.ps1 dot-sourced too.

function Get-PackageVersionMismatches($PackedPackages, [string]$CompzeVersion) {
    # Why each package that isn't at Compze's one version can't be released, one message per package.
    foreach ($package in @($PackedPackages | Where-Object { $_.Version -ne $CompzeVersion })) {
        "$($package.PackageName) is packed at $($package.Version): every Compze package is released at Compze's one version, $CompzeVersion, which $script:CompzeVersionFile sets. Does its project file state a <Version> of its own?"
    }
}

function Get-ReleasePackages($PackedPackages, [string]$CompzeVersion) {
    # The packages a release publishes, each with its changelog section: all of them, unless Compze's version has its
    # release tag already, and so is released. Exits 1 when one has no changelog entry for its version (see
    # Get-PackageReleaseDetails).
    if (Test-ReleaseTag (Format-ReleaseTag $CompzeVersion)) { return @() }
    return @(Get-PackageReleaseDetails $PackedPackages)
}
