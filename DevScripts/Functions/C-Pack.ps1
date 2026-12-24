# NOTE: Scripts that make changes should NOT log everything they do. They should only write output if something goes wrong.
function C-Pack {
    <#
    .SYNOPSIS
    Packs all Compze NuGet packages, at versions for a consumer to try, or at the release version

    .DESCRIPTION
    Packs all packable projects into nupkgs/, with unique timestamped versions, for a consumer to try a build before its
    release: name that folder as a package source of the consumer's, and take the version this prints the suffix of.
    A new version for each pack, so that no NuGet cache serves an earlier one in its place.

    CI/publish builds use the real version from each .csproj, and get their changelog section for
    that version as their release notes (Write-ChangelogSectionsIntoPackages). Local dev packs append
    a '.dev.YYYYMMDDHHMMSS' suffix (e.g., 0.1.0-alpha.3.dev.20260223143052).

    Builds the whole solution, Compze.AllProjects.slnx, in Release, unless given -NoBuild, and packs every packable project.
    With -NoBuild, dotnet pack still runs MSBuild on every project, without compiling.

    Packs with the MSBuild nodes C-Build builds with, 8, or one for each logical processor on a machine with fewer, unless
    given -MaxCpuCount, and below normal priority, as C-Build does.

    .PARAMETER CI
    Packs at the real version from each .csproj, with each package's changelog section for that version as its release notes.

    .PARAMETER NoBuild
    Packs what the last Release build built, without building.

    .PARAMETER MaxCpuCount
    How many MSBuild nodes dotnet pack uses, as C-Build's -MaxCpuCount: by default 8, or one for each logical processor on a
    machine with fewer. MSBuild retains them for later builds unless the environment variable MSBUILDDISABLENODEREUSE is 1.

    .EXAMPLE
    C-Pack
    Packs all projects with timestamped dev versions, for a consumer to try.

    .EXAMPLE
    C-Pack -CI
    Packs using the real version from each .csproj (for publishing).

    .EXAMPLE
    C-Pack -CI -NoBuild
    Packs using the real version, skipping build (assumes already built).
    #>
    [CmdletBinding()]
    [Diagnostics.CodeAnalysis.SuppressMessageAttribute('PSUseApprovedVerbs', '')]
    [Diagnostics.CodeAnalysis.SuppressMessageAttribute('PSAvoidGlobalVars', '')]
    param(
        [switch]$CI,
        [switch]$NoBuild,
        [ValidateRange(1, [int]::MaxValue)][int]$MaxCpuCount = $script:DefaultMaxCpuCount
    )

    $nupkgsPath = Join-Path $script:CompzeRoot "nupkgs"

    if (Test-Path $nupkgsPath) {
        Get-ChildItem $nupkgsPath -Filter "*.nupkg" -ErrorAction SilentlyContinue | Remove-Item -Force
        Get-ChildItem $nupkgsPath -Filter "*.snupkg" -ErrorAction SilentlyContinue | Remove-Item -Force
    } else {
        New-Item -ItemType Directory -Path $nupkgsPath | Out-Null
    }

    # Build version suffix for local dev packs
    $versionArgs = @()
    if (-not $CI) {
        $timestamp = Get-Date -Format "yyyyMMddHHmmss"
        $suffix = "dev.$timestamp"
        $versionArgs = @("/p:CompzeLocalPackSuffix=$suffix")
    }

    # Ensure pluggable component configuration files exist before building
    C-Set-PluggableComponents -EnsureValid

    # Pack main solution
    $noBuildArg = @()
    if ($NoBuild) { $noBuildArg = @("--no-build") }
    dotnet pack $script:CompzeSolutionPath --configuration Release --output $nupkgsPath (Get-MSBuildNodeCountAndPriorityArguments -MaxCpuCount $MaxCpuCount) @versionArgs @noBuildArg
    if ($LASTEXITCODE -ne 0) {
        Write-Error "C-Pack: Solution pack failed!"
        return
    }

    if ($CI) { Write-ChangelogSectionsIntoPackages -NupkgsDirectory $nupkgsPath }

    # Summary
    $packages = Get-ChildItem $nupkgsPath -Filter "*.nupkg"
    Write-Host "$($packages.Count) packages created in nupkgs/"
    if (-not $CI) {
        Write-Host "Local dev version suffix: $suffix"
    }

    $global:LASTEXITCODE = 0
}
