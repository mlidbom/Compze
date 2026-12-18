function GetPublishablePackages($Packages) {
    # Convention: packages with version 0.0.0-not-published-to-nuget are packable for local consumption only — never publish to NuGet
    return @($Packages | Where-Object { $_.Version -ne '0.0.0-not-published-to-nuget' })
}

function GetPackagesToRelease($PublishablePackages) {
    # The packages a release publishes: the versions with no release tag yet, each with its changelog section. Exits 1 when
    # one of them has no changelog entry for its version (see GetAllReleaseDetails).
    return @(GetAllReleaseDetails @(PackagesWithNoMatchingReleaseTag $PublishablePackages))
}
