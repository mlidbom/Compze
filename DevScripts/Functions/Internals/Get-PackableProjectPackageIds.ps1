# NOTE: Scripts that make changes should NOT log everything they do. They should only write output if something goes wrong.

function Get-PackableProjectPackageIds {
    <#
    .SYNOPSIS
    Gets the NuGet package id of every project in the solution that publishes a package

    .DESCRIPTION
    The solution is the authoritative list of projects — a stray .csproj left on disk outside it
    publishes nothing, and must not be mistaken for a live package id.

    A project publishes a package when it is a project src/<PackageId>/<PackageId>.csproj that releases
    publish (.github/scripts/lib/CompzeVersion.ps1): packable, and at Compze's one version.

    .OUTPUTS
    Array of objects with PackageId, Version and ProjectPath
    #>
    [CmdletBinding()]
    param()

    . (Join-Path $script:CompzeRoot ".github/scripts/lib/CompzeVersion.ps1")
    [xml]$solution = Get-Content $script:CompzeSolutionPath
    $solutionRoot = Split-Path -Parent $script:CompzeSolutionPath
    $compzeVersion = Read-CompzeVersion ([System.IO.File]::ReadAllText((Join-Path $script:CompzeRoot $script:CompzeVersionFile)))

    $packages = @()
    foreach ($projectPathAttribute in $solution.SelectNodes('//Project/@Path')) {
        $projectPath = Join-Path $solutionRoot $projectPathAttribute.Value
        if (-not (Test-Path $projectPath)) {
            Write-Error "Solution references a project that does not exist: $($projectPathAttribute.Value)"
            return @()
        }

        if ($projectPathAttribute.Value.Replace('\', '/') -notmatch '^src/([^/]+)/\1\.csproj$') { continue }
        $version = Get-PublishedPackageVersion ([System.IO.File]::ReadAllText($projectPath)) $compzeVersion
        if (-not $version) { continue }

        $packages += [PSCustomObject]@{
            PackageId   = [IO.Path]::GetFileNameWithoutExtension($projectPath)
            Version     = $version
            ProjectPath = $projectPathAttribute.Value
        }
    }

    return $packages
}
