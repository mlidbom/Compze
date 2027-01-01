# NOTE: Scripts that make changes should NOT log everything they do. They should only write output if something goes wrong.
function C-Unlist-RetiredNuGetPackages {
    <#
    .SYNOPSIS
    Unlists from nuget.org every still-listed version of every package id recorded as retired

    .DESCRIPTION
    Unlisting hides a package version from nuget.org search and from version resolution. It is not a
    delete: nuget.org does not support deleting, and anyone already depending on an exact version can
    still restore it. What it stops is new adoption of an identity we have abandoned.

    Prints the plan and stops. Pass -Execute to carry it out, as the workflow unlist-retired-nuget-packages.yml does
    with a key that it gets through nuget.org Trusted Publishing:

        gh workflow run unlist-retired-nuget-packages.yml --repo mlidbom/Compze -f execute=true

    Unlists at most 250 versions, the number of requests to unlist that nuget.org accepts for one key in an hour. If
    there are more, it says how many are left: run it again with a new key.

    Rejects the request while any recorded id belongs to a project in the solution, because that means the
    record is stale and running it would hide a live package.

    .PARAMETER Execute
    Carry out the plan instead of only printing it

    .PARAMETER ApiKey
    A nuget.org API key with the scope Unlist, defaulting to the NUGET_UNLIST_API_KEY environment variable, which the
    workflow sets. A release's key can only push: a key that could both push and unlist would let a broken release hide
    packages.

    .EXAMPLE
    C-Unlist-RetiredNuGetPackages
    Prints what would be unlisted and changes nothing.

    .EXAMPLE
    C-Unlist-RetiredNuGetPackages -Execute
    Unlists every still-listed version of every recorded retired package id.
    #>
    [CmdletBinding()]
    [Diagnostics.CodeAnalysis.SuppressMessageAttribute('PSUseApprovedVerbs', '')]
    param(
        [switch]$Execute,
        [string]$ApiKey = $env:NUGET_UNLIST_API_KEY
    )

    $retired = @(Get-RetiredNuGetPackageIds)
    if ($retired.Count -eq 0) { return }

    $solutionPackageIds = @(Get-PackableProjectPackageIds | ForEach-Object { $_.PackageId })
    $reclaimed = @($retired | Where-Object { $solutionPackageIds -contains $_.PackageId } | ForEach-Object { $_.PackageId })
    if ($reclaimed.Count -gt 0) {
        Write-Error "RetiredNuGetPackageIds.txt records ids that projects in the solution publish: $($reclaimed -join ', '). Remove them from the record before unlisting anything."
        return
    }

    $maxVersionsPerKey = 250 # https://learn.microsoft.com/en-us/nuget/api/rate-limits
    $listings = @(Get-NuGetPackageVersionListings -PackageId @($retired | ForEach-Object { $_.PackageId }))
    $toUnlist = @($listings | Where-Object { @($_.ListedVersions).Count -gt 0 } | Sort-Object PackageId)
    if ($toUnlist.Count -eq 0) {
        Write-Host "Every retired package id is already unlisted."
        return
    }

    $versionCount = ($toUnlist | ForEach-Object { @($_.ListedVersions).Count } | Measure-Object -Sum).Sum
    Write-Host "Unlist $versionCount version(s) across $($toUnlist.Count) retired package id(s) from nuget.org:"
    foreach ($listing in $toUnlist) {
        Write-Host "  $($listing.PackageId)  ->  $(($retired | Where-Object { $_.PackageId -eq $listing.PackageId }).ReplacedBy)"
        foreach ($version in @($listing.ListedVersions)) { Write-Host "      $version" }
    }
    Write-Host ""

    if (-not $Execute) {
        Write-Host "Nothing was changed. To unlist the versions above, run: gh workflow run unlist-retired-nuget-packages.yml --repo mlidbom/Compze -f execute=true"
        Write-Host "nuget.org offers no API to re-list: undoing this means one checkbox per version on the website."
        return
    }

    if (-not $ApiKey) {
        Write-Error "No API key. The workflow unlist-retired-nuget-packages.yml gets one. To run this here, set NUGET_UNLIST_API_KEY, or pass -ApiKey, with a nuget.org key with the scope Unlist for the glob pattern Compze.*"
        return
    }

    $versionsToUnlist = @($toUnlist | ForEach-Object { $packageId = $_.PackageId; $_.ListedVersions | ForEach-Object { @{ PackageId = $packageId; Version = $_ } } })
    $versionsThisTime = @($versionsToUnlist | Select-Object -First $maxVersionsPerKey)
    $failures = @()
    foreach ($package in $versionsThisTime) {
        dotnet nuget delete $package.PackageId $package.Version `
            --source "https://api.nuget.org/v3/index.json" `
            --api-key $ApiKey `
            --non-interactive
        if ($LASTEXITCODE -ne 0) { $failures += "$($package.PackageId) $($package.Version)" }
    }

    if ($failures.Count -gt 0) {
        Write-Error "Failed to unlist $($failures.Count) of $($versionsThisTime.Count) version(s): $($failures -join ', ')"
        return
    }

    $remaining = $versionCount - $versionsThisTime.Count
    Write-Host "Unlisted $($versionsThisTime.Count) version(s). nuget.org takes a few minutes to show it, so run C-Get-RetiredNuGetPackageStatus after that to confirm."
    if ($remaining -gt 0) { Write-Host "$remaining version(s) are left, more than nuget.org accepts for one key in an hour. Once nuget.org shows what is unlisted, unlist the rest in the same way." }
}
