# Packs a scenario repository's packages as C-Pack -CI packs Compze's: a nupkg for each package under src that releases
# publish, at Compze's one version, or at the version its project file states (.github/scripts/lib/CompzeVersion.ps1),
# named <PackageId>.<Version>.nupkg. Each holds what the release scripts read of a package: its manifest, with its id and
# its version.
#
# The release scripts' specifications run it in place of C-Pack (ScenarioRepository).

param(
    [Parameter(Mandatory)][string]$RepositoryRoot,
    [Parameter(Mandatory)][string]$OutputDirectory
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
. (Join-Path $RepositoryRoot '.github/scripts/lib/CompzeVersion.ps1')

function New-PackageManifest([string]$Package, [string]$Version) {
    return @(
        '<?xml version="1.0" encoding="utf-8"?>'
        '<package xmlns="http://schemas.microsoft.com/packaging/2013/05/nuspec.xsd">'
        '  <metadata>'
        "    <id>$Package</id>"
        "    <version>$Version</version>"
        '    <authors>A release scripts scenario</authors>'
        "    <description>$Package, packed by a release scripts scenario.</description>"
        '  </metadata>'
        '</package>'
    ) -join "`n"
}

function Write-ScenarioPackage([string]$Path, [string]$Package, [string]$Manifest) {
    $nupkg = [System.IO.Compression.ZipFile]::Open($Path, [System.IO.Compression.ZipArchiveMode]::Create)
    try {
        $writer = [System.IO.StreamWriter]::new($nupkg.CreateEntry("$Package.nuspec").Open(), [System.Text.UTF8Encoding]::new($false))
        try { $writer.Write($Manifest) } finally { $writer.Dispose() }
    } finally {
        $nupkg.Dispose()
    }
}

New-Item -ItemType Directory -Force -Path $OutputDirectory | Out-Null
Get-ChildItem -LiteralPath $OutputDirectory -Filter '*.nupkg' | Remove-Item
foreach ($package in @(Get-CompzePackages $RepositoryRoot)) {
    Write-ScenarioPackage (Join-Path $OutputDirectory "$($package.PackageId).$($package.Version).nupkg") $package.PackageId (New-PackageManifest $package.PackageId $package.Version)
}
