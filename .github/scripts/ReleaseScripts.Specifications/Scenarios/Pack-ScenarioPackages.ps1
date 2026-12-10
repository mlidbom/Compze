# Packs a scenario repository's packages as C-Pack -CI packs Compze's: a nupkg for each package under src whose version
# releases publish, at the version its project file states, named <PackageId>.<Version>.nupkg. Each holds what the release
# scripts read of a package: its manifest, with its id, its version, the repository and the commit it was built from, and
# its dependencies.
# It compiles nothing, so a nupkg holds no assembly, and the post-release binding check finds nothing to fail.
#
# Each dependency is what packing Compze's projects gives it:
#   - a ProjectReference: the version the referenced project states; exactly that version, [x.y.z], when the referenced
#     project grants the package InternalsVisibleTo, as Compze's Directory.Build.targets writes it;
#   - a PackageReference: its version, stated in the project file or by a property that a .props file at the repository
#     root sets; left out when its PrivateAssets are all, as pack leaves it out.
#
# The release scripts' specifications run it in place of C-Pack (ScenarioRepository).

param(
    [Parameter(Mandatory)][string]$RepositoryRoot,
    [Parameter(Mandatory)][string]$OutputDirectory,
    # The repository the manifests name, as the .NET SDK writes it: Compze's, unless the scenario's repository stands in
    # for another of Compze's release repositories, such as Compze.Utilities.
    [string]$RepositoryUrl = 'https://github.com/mlidbom/Compze.git',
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

function ResolvedVersion([string]$Version, [string]$Package, [string]$Dependency) {
    $property = [regex]::Match($Version, '^\$\((\w+)\)$')
    if (-not $property.Success) { return $Version }
    if (-not $propertiesOfTheRootPropsFiles.ContainsKey($property.Groups[1].Value)) {
        throw "Can't pack $($Package): its dependency on $Dependency has the version $Version, which no .props file at the repository root sets."
    }
    return $propertiesOfTheRootPropsFiles[$property.Groups[1].Value]
}

function DependenciesOf([string]$Package) {
    $project = $projects[$Package]
    foreach ($reference in @($project.SelectNodes('//ProjectReference[@Include]'))) {
        $referenced = ($reference.GetAttribute('Include') -split '[\\/]')[-1] -replace '\.csproj$', ''
        $grantees = @($projects[$referenced].SelectNodes('//InternalsVisibleTo[@Include]') | ForEach-Object { $_.GetAttribute('Include') })
        $version = StatedVersion $projects[$referenced]
        [PSCustomObject]@{ Id = $referenced; Range = $(if ($grantees -contains $Package) { "[$version]" } else { $version }) }
    }
    foreach ($reference in @($project.SelectNodes('//PackageReference[@Include]'))) {
        if ($reference.GetAttribute('PrivateAssets') -eq 'all') { continue }
        $dependency = $reference.GetAttribute('Include')
        [PSCustomObject]@{ Id = $dependency; Range = ResolvedVersion $reference.GetAttribute('Version') $Package $dependency }
    }
}

function ManifestOf([string]$Package, [string]$Version, [string]$Commit) {
    $targetFramework = $projects[$Package].SelectSingleNode('//TargetFramework').InnerText.Trim()
    $dependencies = @(DependenciesOf $Package | ForEach-Object {
        "        <dependency id=`"$([System.Security.SecurityElement]::Escape($_.Id))`" version=`"$([System.Security.SecurityElement]::Escape($_.Range))`" />"
    })
    return @(
        '<?xml version="1.0" encoding="utf-8"?>'
        '<package xmlns="http://schemas.microsoft.com/packaging/2013/05/nuspec.xsd">'
        '  <metadata>'
        "    <id>$Package</id>"
        "    <version>$Version</version>"
        '    <authors>A release scripts scenario</authors>'
        "    <description>$Package, packed by a release scripts scenario.</description>"
        "    <repository type=`"git`" url=`"$RepositoryUrl`" commit=`"$Commit`" />"
        '    <dependencies>'
        "      <group targetFramework=`"$targetFramework`">"
        $dependencies
        '      </group>'
        '    </dependencies>'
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

$projects = @{}
foreach ($folder in Get-ChildItem -LiteralPath (Join-Path $RepositoryRoot 'src') -Directory) {
    $projectFile = Join-Path $folder.FullName "$($folder.Name).csproj"
    if (Test-Path -LiteralPath $projectFile) { $projects[$folder.Name] = [xml][System.IO.File]::ReadAllText($projectFile) }
}
$propertiesOfTheRootPropsFiles = @{}
foreach ($propsFile in Get-ChildItem -LiteralPath $RepositoryRoot -Filter '*.props' -File) {
    $props = [xml][System.IO.File]::ReadAllText($propsFile.FullName)
    foreach ($property in @($props.SelectNodes('/Project/PropertyGroup/*'))) { $propertiesOfTheRootPropsFiles[$property.LocalName] = $property.InnerText.Trim() }
}
$commit = (git -C $RepositoryRoot rev-parse HEAD).Trim()

New-Item -ItemType Directory -Force -Path $OutputDirectory | Out-Null
Get-ChildItem -LiteralPath $OutputDirectory -Filter '*.nupkg' | Remove-Item
foreach ($package in $projects.Keys) {
    if ($packagesToPack.Count -gt 0 -and $packagesToPack -notcontains $package) { continue }
    $version = StatedVersion $projects[$package]
    if (-not $version -or $version -eq '0.0.0-not-published-to-nuget') { continue }
    WriteNupkg (Join-Path $OutputDirectory "$package.$version.nupkg") $package (ManifestOf $package $version $commit)
}
