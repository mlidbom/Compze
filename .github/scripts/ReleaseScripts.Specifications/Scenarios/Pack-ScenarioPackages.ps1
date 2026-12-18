# Packs a scenario repository's packages as C-Pack -CI packs Compze's: a nupkg for each package under src whose version
# releases publish, at the version its project file states, named <PackageId>.<Version>.nupkg. Each holds what the release
# scripts read of a package: its manifest, with its id and its version.
#
# The release scripts' specifications run it in place of C-Pack (ScenarioRepository).

param(
    [Parameter(Mandatory)][string]$RepositoryRoot,
    [Parameter(Mandatory)][string]$OutputDirectory,
    # Pack only these packages, separated by commas. All of them when left out.
    [string]$PackageId
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$packagesToPack = @(if ($PackageId) { $PackageId -split ',' })

function StatedVersion([xml]$Project) {
    $version = $Project.SelectSingleNode('//Version')
    if ($version) { return $version.InnerText.Trim() }
    return $null
}

function ManifestOf([string]$Package, [string]$Version) {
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

function WriteNupkg([string]$Path, [string]$Package, [string]$Manifest) {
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
foreach ($folder in Get-ChildItem -LiteralPath (Join-Path $RepositoryRoot 'src') -Directory) {
    $projectFile = Join-Path $folder.FullName "$($folder.Name).csproj"
    if (-not (Test-Path -LiteralPath $projectFile)) { continue }
    if ($packagesToPack.Count -gt 0 -and $packagesToPack -notcontains $folder.Name) { continue }
    $version = StatedVersion ([xml][System.IO.File]::ReadAllText($projectFile))
    if (-not $version -or $version -eq '0.0.0-not-published-to-nuget') { continue }
    WriteNupkg (Join-Path $OutputDirectory "$($folder.Name).$version.nupkg") $folder.Name (ManifestOf $folder.Name $version)
}
