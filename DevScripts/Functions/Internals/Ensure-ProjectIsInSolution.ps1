# NOTE: Scripts that make changes should NOT log everything they do. They should only write output if something goes wrong.
function Ensure-ProjectIsInSolution {
    <#
    .SYNOPSIS
    Ensures a project exists in the solution file

    .DESCRIPTION
    Adds a project to the solution file if it doesn't already exist.
    The project will be added to the root Solution element, as its last line, indented as the solution's other elements are.
    The file is edited as text, so it keeps its own formatting: its line endings, its indentation and its final line break.

    .PARAMETER ProjectName
    The name of the project to ensure exists in the solution

    .PARAMETER SolutionPath
    Path to the solution file
    #>
    [CmdletBinding()]
    [Diagnostics.CodeAnalysis.SuppressMessageAttribute('PSUseApprovedVerbs', '')]
    param(
        [Parameter(Mandatory = $true)]
        [string]$ProjectName,

        [Parameter(Mandatory = $true)]
        [string]$SolutionPath
    )

    $solutionDir = Split-Path -Parent $SolutionPath

    # Find the actual project file on disk to determine the correct path.
    # The solution lives at the repository root, so $solutionDir is the repo root to search under.
    $projectFile = Get-CsprojFiles -Path $solutionDir -Filter "$ProjectName.csproj" | Select-Object -First 1

    if ($projectFile) {
        # Use the actual location on disk
        $solutionProjectPath = [System.IO.Path]::GetRelativePath($solutionDir, $projectFile.FullName) -replace '\\', '/'
    } else {
        # Project doesn't exist yet — use flat convention: src/ProjectName/ProjectName.csproj
        $solutionProjectPath = "src/$ProjectName/$ProjectName.csproj"
    }

    $text = [System.IO.File]::ReadAllText($SolutionPath)
    if ($text.Contains("Path=""$solutionProjectPath""")) { return }

    $lineEnding = if ($text.Contains("`r`n")) { "`r`n" } else { "`n" }
    $lines = [System.Collections.Generic.List[string]]::new([string[]]$text.Split($lineEnding))
    $endOfTheSolution = $lines.FindLastIndex([Predicate[string]] { param($line) $line -match '^\s*</Solution>' })
    if ($endOfTheSolution -lt 0) { throw "$SolutionPath has no line of its own that closes the solution, </Solution>, to add $ProjectName before." }
    $firstElementInTheSolution = $lines.FindIndex([Predicate[string]] { param($line) $line -match '^\s+<(Folder|Project)\b' })
    $indentation = if ($firstElementInTheSolution -ge 0) { [regex]::Match($lines[$firstElementInTheSolution], '^\s*').Value } else { '  ' }
    $lines.Insert($endOfTheSolution, "$indentation<Project Path=""$solutionProjectPath"" />")

    [System.IO.File]::WriteAllText($SolutionPath, ($lines -join $lineEnding), [System.Text.UTF8Encoding]::new($false))
}
