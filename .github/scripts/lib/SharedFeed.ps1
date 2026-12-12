# The shared feed at nuget.deskmancer.com, which Create Releases publishes every release to, and which consumers restore
# Compze's packages from (dev_docs/consumer-nuget-sources.md). A version on it is published: a consumer, its CI and this
# machine can restore it. It serves a version minutes after its release's merge to main.
#
# The daily prune workflow of mlidbom/nuget-feed deletes old versions from it, but keeps each package's newest 3, and every
# version that a kept version depends on: so it always has the versions the release preparation and the release's checks
# compare against, the newest published version of each package, and the one before a version being released.
#
# Used by the release scripts and by DevScripts. DevScripts dot-sources this file into an interactive PowerShell session,
# so nothing in it may call exit.

# The feed's package base address is where it serves each package's list of versions and each version's files, as NuGet's
# package content API lays them out.
#
# COMPZE_SHARED_FEED_STAND_IN, when set, is the address of a server that stands in for the shared feed, such as
# http://127.0.0.1:50123/. The release scripts' specifications serve one, so that their scenarios publish what they need to
# and never reach the real feed (ReleaseScripts.Specifications' SharedFeedStandIn).
$script:SharedFeedAddress = if ($env:COMPZE_SHARED_FEED_STAND_IN) { $env:COMPZE_SHARED_FEED_STAND_IN.TrimEnd('/') + '/' } else { 'https://nuget.deskmancer.com/' }
$script:SharedFeedPackageBaseAddress = "$($script:SharedFeedAddress)flatcontainer/"
# The index of the whole shared feed that Sleet, the tool that writes the feed, keeps beside it.
$script:SharedFeedPackageIndex = "$($script:SharedFeedAddress)sleet.packageindex.json"

. "$PSScriptRoot/HttpReads.ps1"

function GetPublishedVersionsMap($PackageNames) {
    # Returns a hashtable: package name -> its published versions, those on the shared feed, normalized, lowercase and in
    # ascending semver order; an empty array for a package the feed lacks.
    $onSharedFeed = ReadSharedFeedVersionsMap
    $published = @{}
    foreach ($name in $PackageNames) {
        $published[$name] = @(@($onSharedFeed[$name]) | Where-Object { $_ } | Sort-Object -Unique | Sort-Object { [semver]$_ })
    }
    return $published
}

function ReadSharedFeedVersionsMap {
    # Returns a hashtable: package name -> its versions on the shared feed, lowercase; every package the feed has.
    #
    # Reads the feed's package index, which lists the whole feed in one small response. GitHub Pages serves it, and
    # caches each URL at its edge for 10 minutes, so the query string makes the URL one no earlier request cached: an index
    # cached before a release would lack the release.
    $index = InvokeHttpRead -Uri "$($script:SharedFeedPackageIndex)?as-of=$([DateTimeOffset]::UtcNow.ToUnixTimeMilliseconds())" -TimeoutSec 30
    $packages = ($index.Content | ConvertFrom-Json -AsHashtable).packages
    $versionsByPackageName = @{} # Case-insensitive, as NuGet package ids are.
    foreach ($name in $packages.Keys) { $versionsByPackageName[$name] = @($packages[$name] | ForEach-Object { $_.ToLowerInvariant() }) }
    return $versionsByPackageName
}

function ReadPublishedPackageManifestXml([string]$PackageId, [string]$Version) {
    # The manifest of a version on the shared feed, as XML.
    $id = $PackageId.ToLowerInvariant()
    $uri = "$($script:SharedFeedPackageBaseAddress)$id/$($Version.ToLowerInvariant())/$id.nuspec"
    $response = InvokeHttpRead -Uri $uri -SkipHttpErrorCheck -TimeoutSec 30
    if ($response.StatusCode -eq 404) { throw "The shared feed doesn't have $PackageId $Version." }
    if ($response.StatusCode -ne 200) { throw "$uri returned $($response.StatusCode)" }
    # Read as XML from the bytes: the shared feed serves a .nuspec as binary content.
    $manifest = [xml]::new()
    $manifest.Load($response.RawContentStream)
    return $manifest.OuterXml
}
