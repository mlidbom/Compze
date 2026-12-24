# NOTE: Scripts that make changes should NOT log everything they do. They should only write output if something goes wrong.

function C-Replace-ProjectsWithPackages {
    <#
    .SYNOPSIS
    Deletes projects that moved to a repository of their own, and has every project that referenced them take their packages instead

    .DESCRIPTION
    The second half of moving projects out of Compze, once the destination repository has released their packages: the
    first half is C-Export-ProjectsWithHistory.

    1. Replaces each ProjectReference to one of them, in every project file of the repository, with a PackageReference at
       the version -PackageVersion gives its package: a version, or an MSBuild property such as
       '$(CompzeThreadingVersion)' that sets it in one place for all. A reference to one that isn't packable, such as a
       moved test project, which no package replaces, is removed.
    2. Removes each project from every .slnx file, and deletes its folder.

    Fails, changing nothing, when a project that stays references a packable one that -PackageVersion gives no version,
    and names both.

    .PARAMETER Project
    The projects that moved, by name.

    .PARAMETER PackageVersion
    Package id to the version its PackageReferences get, for each of the moved projects that another project references.

    .EXAMPLE
    C-Replace-ProjectsWithPackages -Project Compze.Unit, Compze.Unit.Specifications -PackageVersion @{ 'Compze.Unit' = '$(CompzeUnitVersion)' }
    #>
    [CmdletBinding()]
    [Diagnostics.CodeAnalysis.SuppressMessageAttribute('PSUseApprovedVerbs', '')]
    param(
        [Parameter(Mandatory)][string[]]$Project,
        [hashtable]$PackageVersion = @{}
    )

    $ErrorActionPreference = 'Stop'
    Set-StrictMode -Version Latest

    $projectFiles = @($Project | ForEach-Object {
        $found = @(Get-CsprojFiles -Path $script:CompzeRoot -Filter "$_.csproj")
        if ($found.Count -ne 1) { throw "Found $($found.Count) project files named $_.csproj: give the name of exactly one project." }
        $found[0]
    })
    $remainingProjectFiles = @(Get-CsprojFiles -Path $script:CompzeRoot |
                                   Where-Object { $Project -notcontains $_.BaseName -and $_.FullName -notmatch '[\\/](\.claude-shared|node_modules|bin|obj)[\\/]' })

    $missingVersions = @(Get-ReferencesWithoutTarget -PackageVersion $PackageVersion `
                                                     -ProjectFile @($remainingProjectFiles | ForEach-Object FullName) `
                                                     -LocalProject @($remainingProjectFiles | ForEach-Object BaseName) | Where-Object IsPackable)
    if ($missingVersions.Count -gt 0) { throw "Give -PackageVersion a version for each of these packages, which projects that stay reference:`n  $(@($missingVersions | ForEach-Object Description) -join "`n  ")" }

    $movedPackageVersion = @{}
    foreach ($name in $Project) { if ($PackageVersion.ContainsKey($name)) { $movedPackageVersion[$name] = $PackageVersion[$name] } }
    foreach ($projectFile in $remainingProjectFiles) {
        [void](Convert-ProjectFileReferences -ProjectFile $projectFile.FullName -PackageVersion $movedPackageVersion)
        foreach ($name in $Project) {
            if ((Get-Content -LiteralPath $projectFile.FullName -Raw).Contains("\$name.csproj")) {
                Remove-ProjectReference -CsprojPath $projectFile.FullName -ReferencePath "$name.csproj"
            }
        }
    }

    foreach ($solution in @(Get-ChildItem -Path $script:CompzeRoot -Filter '*.slnx')) {
        foreach ($name in $Project) { Remove-ProjectFromSolution -ProjectName $name -SolutionPath $solution.FullName }
    }
    foreach ($projectFile in $projectFiles) { Remove-Item -LiteralPath $projectFile.DirectoryName -Recurse -Force }
}
