# Sleet's package index lists the entire shared feed in one small response, even when it is empty.
function Read-SharedReleaseFeed([uri]$BaseUri = 'https://nuget.deskmancer.com/') {
    # Pages caches each URL at its edge. An earlier empty inventory cannot answer an upgrade check at merge time.
    $inventory = [uri]::new($BaseUri, "sleet.packageindex.json?as-of=$([DateTimeOffset]::UtcNow.ToUnixTimeMilliseconds())")
    $index = Invoke-WebRequest $inventory -TimeoutSec 30
    $packages = ($index.Content | ConvertFrom-Json -AsHashtable).packages
    $versions = @{} # NuGet IDs are case-insensitive.
    foreach ($id in $packages.Keys) { $versions[$id] = $packages[$id] }
    return [PSCustomObject]@{ BaseUri = $BaseUri; Versions = $versions }
}

function Read-SharedReleaseFeedPackageManifest($Feed, [string]$PackageId, [string]$Version) {
    $id = $PackageId.ToLowerInvariant()
    $uri = [uri]::new($Feed.BaseUri, "flatcontainer/$id/$($Version.ToLowerInvariant())/$id.nuspec")
    $response = Invoke-WebRequest $uri -SkipHttpErrorCheck -TimeoutSec 30
    # Pruning between our index and manifest requests moves responsibility to nuget.org.
    if ($response.StatusCode -eq 404) { return Read-NuGetOrgPackageManifest -PackageId $PackageId -Version $Version }
    if ($response.StatusCode -ne 200) { throw "$uri returned $($response.StatusCode)" }
    $manifest = [xml]::new()
    $manifest.Load($response.RawContentStream)
    . (Join-Path $script:CompzeRoot '.github/scripts/lib/PackageManifests.ps1')
    return ConvertFromPackageManifestXml $manifest.OuterXml
}
