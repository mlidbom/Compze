function GetPublishablePackages($Packages) {
    # Convention: packages with version 0.0.0-not-published-to-nuget are packable for local consumption only — never publish to NuGet
    return @($Packages | Where-Object { $_.Version -ne '0.0.0-not-published-to-nuget' })
}

function GetPackagesToRelease($PublishablePackages) {
    # The packages a release publishes: the versions with no release tag yet, each with its changelog section.
    # The release workflow and C-Publish-ToPendingReleaseFeed both select through here, so a version published to the
    # pending-release feed ahead of the public feeds is exactly one the release will publish.
    # Exits 1 when an earlier release hasn't finished publishing (see GetEarlierReleasesNotFinishedPublishing), when one of
    # them has no changelog entry for its version (see GetAllReleaseDetails), and when the packages' exact-version
    # dependencies refuse the release (see GetExactVersionDependencyFailures).
    $earlierReleasesNotFinishedPublishing = @(GetEarlierReleasesNotFinishedPublishing $PublishablePackages)
    if ($earlierReleasesNotFinishedPublishing.Count -gt 0) {
        Write-Host "`n::error::An earlier release hasn't finished publishing:" -ForegroundColor Red
        foreach ($package in $earlierReleasesNotFinishedPublishing) { Write-Host "  - $package" -ForegroundColor Red }
        exit 1
    }
    $packagesToRelease = @(GetAllReleaseDetails @(PackagesWithNoMatchingReleaseTag $PublishablePackages))
    $exactVersionDependencyFailures = @(GetExactVersionDependencyFailures $PublishablePackages @($packagesToRelease | ForEach-Object { $_.PackageName }))
    if ($exactVersionDependencyFailures.Count -gt 0) {
        Write-Host "`n::error::Exact-version dependency validation failed:" -ForegroundColor Red
        foreach ($failure in $exactVersionDependencyFailures) { Write-Host "  - $failure" -ForegroundColor Red }
        exit 1
    }
    return $packagesToRelease
}

function GetEarlierReleasesNotFinishedPublishing($PublishablePackages) {
    # Why the packages show an earlier release that hasn't finished publishing, one message per package; none when every
    # version with a release tag is published, and no version without one is.
    #
    # Create Releases publishes a release to the shared feed in its shared-feed job, and then tags each version, creating
    # its GitHub release, in its github-releases job (GitHubReleases.ps1). The next release can start once both are done:
    # nothing waits for its nuget-org job, which pushes the versions to nuget.org meanwhile, since the shared feed serves
    # them until nuget.org does (PublicFeeds.ps1). Before then, the next release would go wrong:
    # - a version published with no release tag yet, it would publish again, built from its own commit;
    # - a version tagged and not yet published, it would check against the version before it, and compare with it. The
    #   workflow tags a version only once the shared feed serves it, so only a tag made otherwise leaves this.
    # A release whose jobs failed part way leaves the first, until a rerun of its failed jobs finishes it. Before the earlier
    # release has published anything, neither shows it: then Create Releases' pack job, C-Prepare-Release and
    # C-SimulateRelease refuse by what the earlier release's run shows (ReleaseRunsStillPublishing.ps1).
    #
    # A tagged version that neither feed's list of versions has is asked for by its own file on nuget.org before it is
    # reported (GetVersionsNuGetOrgServes): just after prune removes a version from the shared feed, nuget.org's CDN may
    # serve a list that lacks it. Test-EarlierReleaseCheckAgainstStaleNuGetOrgLists.ps1 checks this against nuget.org.
    $publishedVersions = GetPublishedVersionsMap @($PublishablePackages | ForEach-Object { $_.PackageName })
    $taggedButInNoVersionList = @()
    foreach ($package in $PublishablePackages) {
        $isTagged = TestTagExists $package.Tag
        $isInAVersionList = @($publishedVersions[$package.PackageName]) -contains $package.Version.ToLowerInvariant()
        if ($isInAVersionList -and -not $isTagged) {
            "$($package.PackageName) $($package.Version) is published, but has no release tag $($package.Tag): wait for the github-releases job of the release that published it, which tags it, or rerun the job if it failed. If that release is done, fetch its tags: git fetch --tags."
        }
        if ($isTagged -and -not $isInAVersionList) { $taggedButInNoVersionList += $package }
    }
    if ($taggedButInNoVersionList.Count -eq 0) { return }
    $tagsOfVersionsNuGetOrgServes = @(GetVersionsNuGetOrgServes $taggedButInNoVersionList | ForEach-Object Tag)
    foreach ($package in @($taggedButInNoVersionList | Where-Object { $tagsOfVersionsNuGetOrgServes -notcontains $_.Tag })) {
        "$($package.PackageName) $($package.Version) has its release tag, but neither public feed has it. Create Releases tags a version only once the shared feed serves it, and removes it from the shared feed only once nuget.org serves it: find out what made the tag, or removed the version, before releasing."
    }
}
