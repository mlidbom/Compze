# The public feeds, which Create Releases publishes every release to: nuget.org, and the shared feed at
# nuget.deskmancer.com, which consumers add beside nuget.org (dev_docs/consumer-nuget-sources.md). A version on either is
# published: a consumer, its CI and this machine can restore it.
#
# The shared feed serves a version minutes after its release's merge to main. nuget.org serves it once it has validated
# and indexed it: typically 5 to 20 minutes after the push, at times an hour. A week after nuget.org lists it, the daily
# prune workflow of mlidbom/nuget-feed removes it from the shared feed. So the two together hold every published version,
# and the release preparation and the release's checks compare against what either has: against nuget.org alone, a
# release prepared while nuget.org indexes the one before compares against stale versions.
#
# Used by the release scripts and by DevScripts. DevScripts dot-sources this file into an interactive PowerShell session,
# so nothing in it may call exit.

# A feed's service index is what a NuGet.config names as its source. Its package base address is where it serves each
# package's list of versions and each version's files, as NuGet's package content API lays them out.
$script:NuGetOrgServiceIndex = 'https://api.nuget.org/v3/index.json'
$script:NuGetOrgPackageBaseAddress = 'https://api.nuget.org/v3-flatcontainer/'
$script:SharedFeedServiceIndex = 'https://nuget.deskmancer.com/index.json'
$script:SharedFeedPackageBaseAddress = 'https://nuget.deskmancer.com/flatcontainer/'
# The index of the whole shared feed that Sleet, the tool that writes the feed, keeps beside it.
$script:SharedFeedPackageIndex = 'https://nuget.deskmancer.com/sleet.packageindex.json'

function GetPublishedVersionsMap($PackageNames) {
    # Returns a hashtable: package name -> its published versions, those on either public feed, normalized, lowercase and
    # in ascending semver order; an empty array for a package neither has.
    #
    # Reads the shared feed first: a version pruned from it meanwhile is one nuget.org serves already, by the time
    # nuget.org is read.
    $onSharedFeed = ReadSharedFeedVersionsMap
    return MergePublishedVersions $PackageNames $onSharedFeed (GetNuGetOrgVersionsMap $PackageNames $onSharedFeed)
}

function GetNuGetOrgVersionsMap($PackageNames, $OnSharedFeed) {
    # Returns a hashtable: package name -> the versions nuget.org serves, normalized, lowercase and in ascending semver
    # order; an empty array for a package nuget.org lacks. Those nuget.org's list of the package's versions has
    # (GetNuGetOrgRestorableVersionsMap), and each version with a release tag that neither that list nor the shared feed's,
    # $OnSharedFeed as ReadSharedFeedVersionsMap returns it, has, but whose own file nuget.org serves
    # (GetVersionsNuGetOrgServes).
    #
    # nuget.org's CDN may serve a list that lacks a version nuget.org serves (GetVersionsNuGetOrgServes says why). When the
    # shared feed lacks it too, every check that compares against what is published would take the version before it for
    # the newest, or refuse. That happened while prune removed a version from the shared feed as soon as nuget.org listed
    # it. Since 2026-12-05 prune waits a week after nuget.org lists a version, which leaves the CDN time to catch up. The
    # release tags name the versions to ask about because every published version has one: Create Releases tags a version
    # once the shared feed serves it, before prune can remove it. So this reads git tags (ReadReleaseTaggedVersionsMap). A
    # tagged version that no feed has costs 20 seconds, and the release refuses while there is one (ReleaseSelection.ps1).
    # A version the shared feed has isn't asked about: nuget.org lacks it for minutes after every release.
    # Test-PublishedVersionsAgainstStaleNuGetOrgLists.ps1 checks this against nuget.org.
    $onNuGetOrg = GetNuGetOrgRestorableVersionsMap $PackageNames
    $taggedVersions = ReadReleaseTaggedVersionsMap $PackageNames
    $taggedButInNoList = @(foreach ($name in @($PackageNames | Sort-Object -Unique)) {
        foreach ($version in @($taggedVersions[$name] | Where-Object { @($OnSharedFeed[$name]) -notcontains $_ -and @($onNuGetOrg[$name]) -notcontains $_ })) {
            [PSCustomObject]@{ PackageName = $name; Version = $version }
        }
    })
    foreach ($served in @(GetVersionsNuGetOrgServes $taggedButInNoList)) {
        $onNuGetOrg[$served.PackageName] = @(@($onNuGetOrg[$served.PackageName]) + $served.Version | Sort-Object { [semver]$_ })
    }
    return $onNuGetOrg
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
    # nuget.org's CDN may serve a package's list without it for a while, as GetVersionsNuGetOrgServes says:
    # GetNuGetOrgVersionsMap adds the versions such a list lacks.
    #
    # Fails when nuget.org can't be reached or answers with an error, rather than reporting the package as unpublished.
    # Queries in parallel.
    $nuGetOrgPackageBaseAddress = $script:NuGetOrgPackageBaseAddress
    $results = $PackageNames | Sort-Object -Unique | ForEach-Object -Parallel {
        $ProgressPreference = 'SilentlyContinue'
        $name = $_
        # -SkipHttpErrorCheck: a never-published package answers 404, which is an answer, not a failure.
        $response = Invoke-WebRequest -Uri "$($using:nuGetOrgPackageBaseAddress)$($name.ToLowerInvariant())/index.json" -SkipHttpErrorCheck -TimeoutSec 30
        if ($response.StatusCode -eq 404) { return [PSCustomObject]@{ Name = $name; Versions = @() } }
        if ($response.StatusCode -ne 200) { throw "nuget.org returned $($response.StatusCode) for $name" }
        [PSCustomObject]@{ Name = $name; Versions = @(($response.Content | ConvertFrom-Json).versions) }
    } -ThrottleLimit 20

    $versionsByPackageName = @{}
    foreach ($result in $results) { $versionsByPackageName[$result.Name] = $result.Versions }
    return $versionsByPackageName
}

function GetVersionsNuGetOrgServes($Packages) {
    # Those of the versions, objects with PackageName and Version, whose nupkg nuget.org serves, which is what a restore
    # downloads.
    #
    # Asks for each version's own nupkg, which nuget.org's CDN never answers out of date: it caches no answer that a file is
    # missing, and a version's files never change. It can answer out of date with a package's list of versions, which
    # GetNuGetOrgRestorableVersionsMap reads: an edge server may serve the list without a version for a while after
    # nuget.org lists it, while others serve it fresh, and neither a query string nor a request header gets past that cache.
    # On 2026-12-05 C-SimulateRelease found a version on neither public feed just after prune removed it from the shared
    # feed, and the list read again seconds later had it.
    #
    # Asks twice more, 10 seconds apart, for the versions it didn't find, in case an edge server answers out of date
    # anyway: a version nuget.org lacks costs 20 seconds. Fails when nuget.org answers with an error.
    $nuGetOrgPackageBaseAddress = $script:NuGetOrgPackageBaseAddress
    $served = @()
    $notFound = @($Packages)
    foreach ($attempt in 1..3) {
        if ($notFound.Count -eq 0) { break }
        if ($attempt -gt 1) { Start-Sleep -Seconds 10 }
        $answers = @($notFound | ForEach-Object -Parallel {
            $ProgressPreference = 'SilentlyContinue'
            $id = $_.PackageName.ToLowerInvariant()
            $version = $_.Version.ToLowerInvariant()
            $uri = "$($using:nuGetOrgPackageBaseAddress)$id/$version/$id.$version.nupkg"
            $response = Invoke-WebRequest -Uri $uri -Method Head -SkipHttpErrorCheck -TimeoutSec 30
            if ($response.StatusCode -ne 200 -and $response.StatusCode -ne 404) { throw "$uri returned $($response.StatusCode)" }
            [PSCustomObject]@{ Package = $_; IsServed = $response.StatusCode -eq 200 }
        } -ThrottleLimit 20)
        $served += @($answers | Where-Object IsServed | ForEach-Object Package)
        $notFound = @($answers | Where-Object { -not $_.IsServed } | ForEach-Object Package)
    }
    return $served
}

function ReadReleaseTaggedVersionsMap($PackageNames) {
    # Returns a hashtable: package name -> its versions with a release tag, <PackageName>/v<Version> (GitTagging.ps1),
    # lowercase; an empty array for a package with none. Reads the tags of the clone of Compze that this file is in,
    # whatever the current directory: DevScripts runs in other repositories too.
    $versionsByPackageName = @{} # Case-insensitive, as NuGet package ids are.
    foreach ($name in $PackageNames) { $versionsByPackageName[$name] = @() }
    $tags = @(git -C $PSScriptRoot tag --list '*/v*')
    if ($LASTEXITCODE -ne 0) { throw "git couldn't list the release tags of the clone at $PSScriptRoot." }
    foreach ($tag in $tags) {
        $name, $version = $tag -split '/v', 2
        if ($versionsByPackageName.ContainsKey($name)) { $versionsByPackageName[$name] += $version.ToLowerInvariant() }
    }
    return $versionsByPackageName
}

function ReadSharedFeedVersionsMap {
    # Returns a hashtable: package name -> its versions on the shared feed, lowercase; every package the feed has, and none
    # when it is empty, as it is once nuget.org serves every release.
    #
    # Reads the feed's package index, which lists the whole feed in one small response. GitHub Pages serves it, and
    # caches each URL at its edge for 10 minutes, so the query string makes the URL one no earlier request cached: an index
    # cached before a release would lack the release.
    $index = Invoke-WebRequest -Uri "$($script:SharedFeedPackageIndex)?as-of=$([DateTimeOffset]::UtcNow.ToUnixTimeMilliseconds())" -TimeoutSec 30
    $packages = ($index.Content | ConvertFrom-Json -AsHashtable).packages
    $versionsByPackageName = @{} # Case-insensitive, as NuGet package ids are.
    foreach ($name in $packages.Keys) { $versionsByPackageName[$name] = @($packages[$name] | ForEach-Object { $_.ToLowerInvariant() }) }
    return $versionsByPackageName
}

function GetPublishedPackageFileUris([string]$PackageId, [string]$Version, [ValidateSet('nupkg', 'nuspec')][string]$File) {
    # Where the nupkg or the manifest (the .nuspec) of a published version is, in the order to try: the shared feed's, then
    # nuget.org's. When the shared feed lacks the version, nuget.org has it: either it was published before the shared feed
    # was, or prune removed it a week after nuget.org listed it. Both feeds lay their files out as NuGet's package content
    # API does.
    $id = $PackageId.ToLowerInvariant()
    $normalizedVersion = $Version.ToLowerInvariant()
    $fileName = if ($File -eq 'nupkg') { "$id.$normalizedVersion.nupkg" } else { "$id.nuspec" }
    $path = "$id/$normalizedVersion/$fileName"
    return @("$($script:SharedFeedPackageBaseAddress)$path", "$($script:NuGetOrgPackageBaseAddress)$path")
}

function ReadPublishedPackageManifestXml([string]$PackageId, [string]$Version) {
    # The text of the manifest (the .nuspec) of a published version, from the public feed that has it.
    foreach ($uri in GetPublishedPackageFileUris $PackageId $Version 'nuspec') {
        $response = Invoke-WebRequest -Uri $uri -SkipHttpErrorCheck -TimeoutSec 30
        if ($response.StatusCode -eq 404) { continue }
        if ($response.StatusCode -ne 200) { throw "$uri returned $($response.StatusCode)" }
        # Read as XML from the bytes: the shared feed serves a .nuspec as binary content, nuget.org as text.
        $manifest = [xml]::new()
        $manifest.Load($response.RawContentStream)
        return $manifest.OuterXml
    }
    throw "Neither public feed has $PackageId $Version."
}

function SavePublishedNupkgs($Packages, [string]$Directory) {
    # Downloads the nupkg of each published version, objects with PackageName and Version, into the directory, each from
    # the public feed that has it. Returns the paths. Downloads in parallel.
    $downloads = @($Packages | ForEach-Object {
        [PSCustomObject]@{
            Uris = GetPublishedPackageFileUris $_.PackageName $_.Version 'nupkg'
            Path = Join-Path $Directory "$($_.PackageName.ToLowerInvariant()).$($_.Version.ToLowerInvariant()).nupkg"
        }
    })
    $downloads | ForEach-Object -Parallel {
        $ErrorActionPreference = 'Stop'
        $ProgressPreference = 'SilentlyContinue'
        foreach ($uri in $_.Uris) {
            $response = Invoke-WebRequest -Uri $uri -OutFile $_.Path -PassThru -SkipHttpErrorCheck -TimeoutSec 60
            if ($response.StatusCode -eq 200) { return }
            if ($response.StatusCode -ne 404) { throw "$uri returned $($response.StatusCode)" }
        }
        throw "Neither public feed has $(Split-Path $_.Path -Leaf)."
    } -ThrottleLimit 20
    return @($downloads | ForEach-Object { $_.Path })
}
