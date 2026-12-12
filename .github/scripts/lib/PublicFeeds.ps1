# The public feeds, which Create Releases publishes every release to: nuget.org, and the shared feed at
# nuget.deskmancer.com, which consumers add beside nuget.org (dev_docs/consumer-nuget-sources.md). A version on either is
# published: a consumer, its CI and this machine can restore it.
#
# The shared feed serves a version minutes after its release's merge to main. nuget.org serves it once it has validated
# and indexed it: typically 5 to 20 minutes after the push, at times an hour, and not since 2026-12-10, while nuget.org
# has locked the account. The daily prune workflow of mlidbom/nuget-feed keeps every version of the last 7 days, each
# package's newest 3 and what those depend on, whether nuget.org has them or not, and deletes the rest. So the shared
# feed always has each package's newest version and the one before, and the release preparation and the release's checks
# compare against what either feed has: against nuget.org alone, a release prepared while nuget.org indexes the one
# before compares against stale versions.
#
# Used by the release scripts and by DevScripts. DevScripts dot-sources this file into an interactive PowerShell session,
# so nothing in it may call exit.

# A feed's service index is what a NuGet.config names as its source. Its package base address is where it serves each
# package's list of versions and each version's files, as NuGet's package content API lays them out.
#
# COMPZE_PUBLIC_FEEDS_STAND_IN, when set, is the address of a server that stands in for both feeds, such as
# http://127.0.0.1:50123/, which serves each at a path of its own. The release scripts' specifications serve one, so that
# their scenarios publish what they need to and never reach the real feeds (ReleaseScripts.Specifications'
# PublicFeedsStandIn).
$script:PublicFeedsStandIn = $env:COMPZE_PUBLIC_FEEDS_STAND_IN
$script:NuGetOrgAddress = if ($script:PublicFeedsStandIn) { "$($script:PublicFeedsStandIn.TrimEnd('/'))/nuget.org/" } else { 'https://api.nuget.org/' }
$script:SharedFeedAddress = if ($script:PublicFeedsStandIn) { "$($script:PublicFeedsStandIn.TrimEnd('/'))/shared-feed/" } else { 'https://nuget.deskmancer.com/' }
$script:NuGetOrgServiceIndex = "$($script:NuGetOrgAddress)v3/index.json"
$script:NuGetOrgPackageBaseAddress = "$($script:NuGetOrgAddress)v3-flatcontainer/"
$script:SharedFeedServiceIndex = "$($script:SharedFeedAddress)index.json"
$script:SharedFeedPackageBaseAddress = "$($script:SharedFeedAddress)flatcontainer/"
# The index of the whole shared feed that Sleet, the tool that writes the feed, keeps beside it.
$script:SharedFeedPackageIndex = "$($script:SharedFeedAddress)sleet.packageindex.json"

. "$PSScriptRoot/HttpReads.ps1"

function GetPublishedVersionsMap($PackageNames) {
    # Returns a hashtable: package name -> its published versions, those on either public feed, normalized, lowercase and
    # in ascending semver order; an empty array for a package neither has.
    #
    # Reads the shared feed first: a version pruned from it meanwhile is still found if nuget.org has it. The prune never
    # deletes a package's newest 3 versions.
    $onSharedFeed = ReadSharedFeedVersionsMap
    return MergePublishedVersions $PackageNames $onSharedFeed (GetNuGetOrgRestorableVersionsMap $PackageNames)
}

function MergePublishedVersions($PackageNames, $OnSharedFeed, $OnNuGetOrg) {
    # The published versions of each package, as GetPublishedVersionsMap returns them, from the versions on each public
    # feed, as ReadSharedFeedVersionsMap and GetNuGetOrgRestorableVersionsMap return them, read in that order.
    $published = @{}
    foreach ($name in $PackageNames) {
        $published[$name] = @(@($OnSharedFeed[$name]) + @($OnNuGetOrg[$name]) | Where-Object { $_ } | Sort-Object -Unique | Sort-Object { [semver]$_ })
    }
    return $published
}

function GetNuGetOrgRestorableVersionsMap($PackageNames) {
    # Returns a hashtable: package name -> the versions a restore can download from nuget.org right now, normalized,
    # lowercase and in ascending semver order (as nuget.org returns them); an empty array for a package nuget.org lacks.
    #
    # Reads nuget.org's package content index (the v3 flat container), which is where restore itself downloads from.
    # A freshly pushed version appears there only once nuget.org has validated and indexed it. Even then, an edge server of
    # nuget.org's CDN may serve a package's list without it for a while: on 2026-12-05 one did, for this machine, while
    # GitHub's runner read it fresh. The shared feed keeps each version for a week, and each package's newest 3 however
    # old, which covers that.
    #
    # Fails when nuget.org can't be reached or answers with an error, rather than reporting the package as unpublished.
    # Queries in parallel.
    $nuGetOrgPackageBaseAddress = $script:NuGetOrgPackageBaseAddress
    $invokeHttpRead = ${function:InvokeHttpRead}.ToString()
    $results = $PackageNames | Sort-Object -Unique | ForEach-Object -Parallel {
        $ProgressPreference = 'SilentlyContinue'
        ${function:InvokeHttpRead} = $using:invokeHttpRead
        $name = $_
        # -SkipHttpErrorCheck: a never-published package answers 404, which is an answer, not a failure.
        $response = InvokeHttpRead -Uri "$($using:nuGetOrgPackageBaseAddress)$($name.ToLowerInvariant())/index.json" -SkipHttpErrorCheck -TimeoutSec 30
        if ($response.StatusCode -eq 404) { return [PSCustomObject]@{ Name = $name; Versions = @() } }
        if ($response.StatusCode -ne 200) { throw "nuget.org returned $($response.StatusCode) for $name" }
        [PSCustomObject]@{ Name = $name; Versions = @(($response.Content | ConvertFrom-Json).versions) }
    } -ThrottleLimit 20

    $versionsByPackageName = @{}
    foreach ($result in $results) { $versionsByPackageName[$result.Name] = $result.Versions }
    return $versionsByPackageName
}

function ReadSharedFeedVersionsMap {
    # Returns a hashtable: package name -> its versions on the shared feed, lowercase; every package the feed has, and none
    # when it is empty.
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
    # Try the shared feed first. After a version is pruned there, nuget.org serves its manifest, if it has the version.
    $id = $PackageId.ToLowerInvariant()
    $path = "$id/$($Version.ToLowerInvariant())/$id.nuspec"
    foreach ($uri in "$($script:SharedFeedPackageBaseAddress)$path", "$($script:NuGetOrgPackageBaseAddress)$path") {
        $response = InvokeHttpRead -Uri $uri -SkipHttpErrorCheck -TimeoutSec 30
        if ($response.StatusCode -eq 404) { continue }
        if ($response.StatusCode -ne 200) { throw "$uri returned $($response.StatusCode)" }
        # Read as XML from the bytes: the shared feed serves a .nuspec as binary content, nuget.org as text.
        $manifest = [xml]::new()
        $manifest.Load($response.RawContentStream)
        return $manifest.OuterXml
    }
    throw "Neither public feed has $PackageId $Version."
}
