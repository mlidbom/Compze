# NOTE: Scripts that make changes should NOT log everything they do. They should only write output if something goes wrong.

function Add-ProjectBesideNeighbor {
    <#
    .SYNOPSIS
    Adds a project to every solution that holds its neighbor, in the neighbor's solution folder

    .DESCRIPTION
    The neighbor is the project in Compze.AllProjects.slnx whose name shares the most leading dot-separated segments
    with the project's name, at least two: Compze.Teventive.MemoryImageStateStore.MemoryPack's is Compze.Teventive.MemoryImageStateStore.
    Among equals, a project of the same kind, test or library, wins, then the first in the solution.

    The project is written on the line after its neighbor's, in each .slnx at the repository root that holds the
    neighbor. So it lands in the neighbor's solution folder, in every solution a developer works in the neighbor
    from, and each file preserves its formatting. A project that no solution holds is restored as a NuGet package
    wherever another project references it, and a new project has no package yet.

    A project with no neighbor goes at the root of Compze.AllProjects.slnx, with a warning to arrange it.

    .PARAMETER ProjectName
    The name of the project, such as Compze.Teventive.MemoryImageStateStore.MemoryPack

    .PARAMETER ProjectPath
    The project file's path relative to the repository root, such as src/Compze.X/Compze.X.csproj
    #>
    [CmdletBinding()]
    param(
        [Parameter(Mandatory = $true)]
        [string]$ProjectName,

        [Parameter(Mandatory = $true)]
        [string]$ProjectPath
    )

    $ProjectPath = $ProjectPath -replace '\\', '/'
    $neighbor = Find-NeighborProject -ProjectName $ProjectName -ProjectPath $ProjectPath

    if (-not $neighbor) {
        Ensure-SolutionProject -ProjectName $ProjectName -SolutionPath $script:CompzeSolutionPath
        Write-Warning "No project shares more than the first part of $ProjectName's name, so it was added at the root of Compze.AllProjects.slnx. Move it into its solution folder, and into the other solutions it belongs in."
        return
    }

    foreach ($solution in Get-ChildItem -Path $script:CompzeRoot -Filter "*.slnx" -File) {
        Add-ProjectAfterSolutionNeighbor -SolutionPath $solution.FullName -ProjectPath $ProjectPath -NeighborPath $neighbor
    }
}

function Find-NeighborProject {
    <#
    .SYNOPSIS
    The path, as Compze.AllProjects.slnx writes it, of the project that shares the most leading name segments with ProjectName
    #>
    [CmdletBinding()]
    param(
        [Parameter(Mandatory = $true)]
        [string]$ProjectName,

        [Parameter(Mandatory = $true)]
        [string]$ProjectPath
    )

    $nameSegments = $ProjectName.Split('.')
    $isTest = Test-IsTestProjectName $ProjectName

    $candidates = [regex]::Matches((Get-Content -Raw $script:CompzeSolutionPath), '<Project Path="([^"]+)"') |
        ForEach-Object { $_.Groups[1].Value } |
        Where-Object { $_ -ne $ProjectPath } |
        ForEach-Object {
            $candidateSegments = [System.IO.Path]::GetFileNameWithoutExtension($_).Split('.')
            $shared = 0
            while ($shared -lt $nameSegments.Length -and $shared -lt $candidateSegments.Length -and $nameSegments[$shared] -eq $candidateSegments[$shared]) { $shared++ }
            [pscustomobject]@{
                Path = $_
                SharedSegments = $shared
                SameKind = ((Test-IsTestProjectName ($candidateSegments -join '.')) -eq $isTest)
            }
        } |
        Where-Object { $_.SharedSegments -ge 2 }

    $best = $candidates | Sort-Object -Property @{ Expression = 'SharedSegments'; Descending = $true }, @{ Expression = 'SameKind'; Descending = $true } -Stable | Select-Object -First 1
    if ($best) { return $best.Path }
    return $null
}

function Test-IsTestProjectName {
    param([string]$ProjectName)
    return ($ProjectName -match '\.Tests\.' -or $ProjectName -match '\.Tests$' -or $ProjectName -match 'Specifications$')
}

function Add-ProjectAfterSolutionNeighbor {
    <#
    .SYNOPSIS
    Writes the project's line after the neighbor's in one solution, if the solution holds the neighbor and not yet the project
    #>
    [CmdletBinding()]
    param(
        [Parameter(Mandatory = $true)]
        [string]$SolutionPath,

        [Parameter(Mandatory = $true)]
        [string]$ProjectPath,

        [Parameter(Mandatory = $true)]
        [string]$NeighborPath
    )

    $text = [System.IO.File]::ReadAllText($SolutionPath)
    if ($text.Contains("Path=""$ProjectPath""")) { return }

    $lineEnding = if ($text.Contains("`r`n")) { "`r`n" } else { "`n" }
    $lines = [System.Collections.Generic.List[string]]::new([string[]]$text.Split($lineEnding))
    $neighborLine = $lines.FindIndex([Predicate[string]] { param($line) $line.Contains("Path=""$NeighborPath""") })
    if ($neighborLine -lt 0) { return }

    $indentation = [regex]::Match($lines[$neighborLine], '^\s*').Value
    # A neighbor with elements of its own inside it is followed by them: the new line then goes before it, still in its folder.
    $insertAt = if ($lines[$neighborLine].TrimEnd().EndsWith('/>')) { $neighborLine + 1 } else { $neighborLine }
    $lines.Insert($insertAt, "$indentation<Project Path=""$ProjectPath"" />")

    [System.IO.File]::WriteAllText($SolutionPath, ($lines -join $lineEnding), [System.Text.UTF8Encoding]::new($false))
}
