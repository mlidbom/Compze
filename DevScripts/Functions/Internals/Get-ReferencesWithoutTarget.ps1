# NOTE: Scripts that make changes should NOT log everything they do. They should only write output if something goes wrong.

function Get-ReferencesWithoutTarget {
    <#
    .SYNOPSIS
    Lists the projects that project files reference, that a move between repositories takes out of their reach, and that have no package version given

    .DESCRIPTION
    Once projects have moved between repositories, a ProjectReference to one in the other repository has to become a
    PackageReference, at a version the caller gives. This finds those for which the caller gave none.

    .PARAMETER ProjectFile
    The .csproj files whose references to check.

    .PARAMETER LocalProject
    The names of the projects that are in the same repository as the project files after the move.

    .PARAMETER PackageVersion
    Package id to version, as the caller gave them.

    .OUTPUTS
    An object for each such project:
    - Description: its name and those that reference it, such as "Compze.Unit, referenced by Compze.Must"
    - IsPackable: whether it has a package that could replace it, which a test project or an analyzer's hasn't
    #>
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)][AllowEmptyCollection()][string[]]$ProjectFile,
        [Parameter(Mandatory)][AllowEmptyCollection()][string[]]$LocalProject,
        [Parameter(Mandatory)][hashtable]$PackageVersion
    )

    $ErrorActionPreference = 'Stop'

    $references = @(foreach ($referencingFile in $ProjectFile) {
        foreach ($reference in @(Get-ProjectReferences -CsprojPath $referencingFile)) {
            $referencedFile = [IO.Path]::GetFullPath($reference.Replace('\', '/'), (Split-Path -Parent $referencingFile))
            [PSCustomObject]@{
                ReferencedFile    = $referencedFile
                ReferencedProject = [IO.Path]::GetFileNameWithoutExtension($referencedFile)
                ReferencedBy      = [IO.Path]::GetFileNameWithoutExtension($referencingFile)
            }
        }
    })

    $withoutTarget = @($references | Where-Object { $LocalProject -notcontains $_.ReferencedProject -and -not $PackageVersion.ContainsKey($_.ReferencedProject) })
    foreach ($referencesToOneProject in @($withoutTarget | Group-Object ReferencedProject | Sort-Object Name)) {
        [PSCustomObject]@{
            Description = "$($referencesToOneProject.Name), referenced by $(@($referencesToOneProject.Group.ReferencedBy | Sort-Object -Unique) -join ', ')"
            IsPackable  = Test-IsPackableProject -ProjectFile $referencesToOneProject.Group[0].ReferencedFile
        }
    }
}

function Test-IsPackableProject {
    # Whether dotnet pack makes a package of the project, as MSBuild evaluates its IsPackable.
    param([Parameter(Mandatory)][string]$ProjectFile)

    $isPackable = dotnet msbuild $ProjectFile -getProperty:IsPackable
    if ($LASTEXITCODE -ne 0) { throw "Evaluating IsPackable of $ProjectFile failed (exit $LASTEXITCODE): $isPackable" }
    return "$isPackable".Trim() -eq 'true'
}
