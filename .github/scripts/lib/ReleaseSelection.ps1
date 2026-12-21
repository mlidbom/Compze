# Which of the packed packages a release publishes. Needs CompzeVersion.ps1, GitTagging.ps1, Changelogs.ps1 and
# ReleaseDetails.ps1 dot-sourced too.

function Get-PublishablePackages($Packages) {
    # The packages releases publish: all but those packable for local use only.
    return @($Packages | Where-Object { $_.Version -ne $script:LocalOnlyPackageVersion })
}

function Get-PackageVersionMismatches($PublishablePackages, [string]$CompzeVersion) {
    # Why each package that isn't at Compze's one version can't be released, one message per package.
    foreach ($package in @($PublishablePackages | Where-Object { $_.Version -ne $CompzeVersion })) {
        "$($package.PackageName) is packed at $($package.Version): every Compze package is released at Compze's one version, $CompzeVersion, which $script:CompzeVersionFile sets. Does its project file state a <Version> of its own?"
    }
}

function Get-ReleasePackages($PublishablePackages, [string]$CompzeVersion) {
    # The packages a release publishes, each with its changelog section: all of them, unless Compze's version has its
    # release tag already, and so is released. Exits 1 when one has no changelog entry for its version (see
    # Get-PackageReleaseDetails).
    if (Test-ReleaseTag (Format-ReleaseTag $CompzeVersion)) { return @() }
    return @(Get-PackageReleaseDetails $PublishablePackages)
}
