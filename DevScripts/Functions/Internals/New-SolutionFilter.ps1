# NOTE: Scripts that make changes should NOT log everything they do. They should only write output if something goes wrong.
function New-SolutionFilter {
    <#
    .SYNOPSIS
    Writes a solution filter of the solution that holds these of its projects alone, and returns its path

    .DESCRIPTION
    A solution filter, an .slnf file, names a solution and the projects of it to load: dotnet test given one runs the tests
    of those projects alone, and starts no MSBuild node for the others. MSBuild reads each project in it as in the solution,
    with the solution's path as its SolutionPath, so FlexRef chooses project and package references as in the solution.

    It is written to the checkout's obj folder, under a name of its own: the caller deletes it once done with it.

    .PARAMETER Projects
    The projects' paths, as the solution gives them
    #>
    [CmdletBinding()]
    param(
        [Parameter(Mandatory = $true)]
        [string[]]$Projects
    )

    $objFolder = Join-Path $script:CompzeRoot 'obj'
    New-Item -ItemType Directory -Force -Path $objFolder | Out-Null
    $solutionFilterPath = Join-Path $objFolder "solution-filter-$([guid]::NewGuid()).slnf"
    @{ solution = @{ path = $script:CompzeSolutionPath; projects = @($Projects) } } | ConvertTo-Json -Depth 3 | Set-Content -LiteralPath $solutionFilterPath -Encoding utf8NoBOM
    return $solutionFilterPath
}
