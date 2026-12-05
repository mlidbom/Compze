# The Compze packages a .NET tool carries, and the line a tool's changelog section must have that names those it carries in
# other versions than its previous version did.
#
# Why that line must be there: a .NET tool's package, such as Compze.DbPool.Service's, carries the builds of the Compze
# packages it was built with, and its manifest names no dependencies (PackageManifests.ps1). So neither of the lines a
# library's section has about its Compze dependencies (DependencyFloors.ps1, ExactVersionDependencies.ps1) is ever right for
# a tool, yet the builds it carries are what run when it runs. A tool released only because it uses the internals of a
# package the release releases changes nothing of its own: the new builds it carries are its whole change, and its section
# has to say which they are. Their changelogs say what changed in them.
#
# What a tool carries is read from the .deps.json in its package, which the .NET host reads to run the tool: it names each
# library the tool was built with, at its version.
#
# Used by the release scripts and by DevScripts. DevScripts dot-sources this file into an interactive PowerShell session,
# so nothing in it may call exit. Needs PublicFeeds.ps1 dot-sourced too.

$script:CarriedCompzePackagesLineLead = '- **Built with new versions of the Compze packages it carries:**'

function GetCarriedCompzePackagesLine([string]$NupkgPath, $Manifest, [string]$PreviousVersion) {
    # The line the changelog section of the packed version, the package file $NupkgPath whose manifest (PackageManifests.ps1)
    # is $Manifest, must have against its previous published version, $PreviousVersion: $null for a package that isn't a
    # .NET tool, for a tool's first version, and for a version that carries the same Compze packages as the previous one.
    if (-not $Manifest.IsDotnetTool -or -not $PreviousVersion) { return $null }
    $previouslyCarried = ReadCompzePackagesCarriedByPublishedTool $Manifest.PackageId $PreviousVersion
    return FormatCarriedCompzePackagesLine @(GetCarriedCompzePackagesChanged $previouslyCarried (ReadCompzePackagesCarriedByTool $NupkgPath))
}

function FindCarriedCompzePackagesLine([string]$ChangelogSection) {
    # The section's line naming the Compze packages the tool carries in other versions than before; $null when it has none.
    return @($ChangelogSection -split "`n" | Where-Object { $_.StartsWith($script:CarriedCompzePackagesLineLead) }) | Select-Object -First 1
}

function ReadCompzePackagesCarriedByTool([string]$NupkgPath) {
    # The Compze packages the tool's package file carries (see ReadCompzePackagesCarriedBy).
    $package = [System.IO.Compression.ZipFile]::OpenRead($NupkgPath)
    try { return ReadCompzePackagesCarriedBy $package $NupkgPath } finally { $package.Dispose() }
}

function ReadCompzePackagesCarriedByPublishedTool([string]$PackageId, [string]$Version) {
    # The Compze packages a published version of the tool carries (see ReadCompzePackagesCarriedBy), read from the public
    # feed that has it.
    $package = [System.IO.Compression.ZipArchive]::new((OpenPublishedPackageFile $PackageId $Version 'nupkg'))
    try { return ReadCompzePackagesCarriedBy $package "$PackageId $Version" } finally { $package.Dispose() }
}

function ReadCompzePackagesCarriedBy([System.IO.Compression.ZipArchive]$ToolPackage, [string]$Source) {
    # The Compze packages the tool's package carries, but the tool itself: an ordered dictionary, package id -> version,
    # ordered by package id. Read from the one .deps.json under the package's tools folder, which the .NET SDK names after
    # the tool's assembly, as it names the tool's own entry in it.
    $depsFiles = @($ToolPackage.Entries | Where-Object { $_.FullName -like 'tools/*' -and $_.Name -like '*.deps.json' })
    if ($depsFiles.Count -ne 1) { throw "$Source holds $($depsFiles.Count) .deps.json files under tools/, where a .NET tool's package holds one." }
    $reader = [System.IO.StreamReader]::new($depsFiles[0].Open())
    try { $deps = $reader.ReadToEnd() | ConvertFrom-Json -AsHashtable } finally { $reader.Dispose() }
    $tool = $depsFiles[0].Name -replace '\.deps\.json$', ''
    # Each library is keyed <id>/<version>.
    $libraries = @($deps['libraries'].Keys | ForEach-Object { $id, $version = $_ -split '/', 2; [PSCustomObject]@{ PackageId = $id; Version = $version } })
    $carried = [ordered]@{}
    foreach ($library in @($libraries | Where-Object { $_.PackageId -like 'Compze.*' -and $_.PackageId -ne $tool } | Sort-Object PackageId)) {
        $carried[$library.PackageId] = $library.Version
    }
    return $carried
}

function GetCarriedCompzePackagesChanged($PreviouslyCarried, $Carried) {
    # The carried Compze packages that the previous version carried in another version, or not at all. Each as an object
    # with PackageId, Version and PreviousVersion ($null when the previous version didn't carry it), ordered by package id.
    foreach ($packageId in $Carried.Keys) {
        $previousVersion = if ($PreviouslyCarried.Contains($packageId)) { $PreviouslyCarried[$packageId] } else { $null }
        if ($previousVersion -eq $Carried[$packageId]) { continue }
        [PSCustomObject]@{ PackageId = $packageId; Version = $Carried[$packageId]; PreviousVersion = $previousVersion }
    }
}

function FormatCarriedCompzePackagesLine($ChangedCarriedPackages) {
    # The changelog line naming the Compze packages the tool carries in other versions than before; $null when there are none.
    if (@($ChangedCarriedPackages).Count -eq 0) { return $null }
    $packages = (@($ChangedCarriedPackages) | ForEach-Object {
        $previously = if ($_.PreviousVersion) { "was $($_.PreviousVersion)" } else { 'not carried before' }
        "$($_.PackageId) $($_.Version) ($previously)"
    }) -join ', '
    return "$script:CarriedCompzePackagesLineLead $packages. The tool runs these builds of them, so their changelogs apply to this upgrade as well."
}
