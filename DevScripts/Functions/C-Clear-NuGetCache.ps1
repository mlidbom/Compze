# NOTE: Scripts that make changes should NOT log everything they do. They should only write output if something goes wrong.
function C-Clear-NuGetCache {
    <#
    .SYNOPSIS
    Clears the NuGet cache for Compze packages

    .DESCRIPTION
    Removes cached Compze packages from this checkout's restore packages folder so that
    subset solutions pick up freshly packed versions from the local nupkgs/ feed.

    Leaves the packages this repository does not publish — see Get-PackageIdsPublishedFromOtherRepositories.

    .EXAMPLE
    C-Clear-NuGetCache
    Clears all cached Compze library packages
    #>
    [CmdletBinding()]
    [Diagnostics.CodeAnalysis.SuppressMessageAttribute('PSUseApprovedVerbs', '')]
    param()

    $pkgDir = & dotnet msbuild -maxCpuCount:8 (Join-Path $script:CompzeRoot 'Directory.Build.props') -getProperty:RestorePackagesPath
    if ($LASTEXITCODE -ne 0 -or -not [IO.Path]::IsPathFullyQualified($pkgDir)) {
        throw "Could not read the checkout's RestorePackagesPath: $pkgDir"
    }
    if (-not (Test-Path -LiteralPath $pkgDir -PathType Container)) { return }

    # Packages this repository never packs come from the shared feed, so clearing them would only force a re-download
    $keepPatterns = @(Get-PackageIdsPublishedFromOtherRepositories | ForEach-Object { $_.ToLowerInvariant() })

    $cleared = 0
    Get-ChildItem $pkgDir -Directory -Filter "compze.*" | ForEach-Object {
        $name = $_.Name.ToLowerInvariant()
        $keep = $false
        foreach ($pattern in $keepPatterns) {
            if ($name -eq $pattern) { $keep = $true; break }
        }
        if (-not $keep) {
            Remove-Item -LiteralPath $_.FullName -Recurse -Force -ErrorAction Stop
            $cleared++
        }
    }

    Write-Host "$cleared Compze packages cleared from NuGet cache"
}
