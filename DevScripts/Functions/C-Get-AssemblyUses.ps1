# NOTE: Scripts that make changes should NOT log everything they do. They should only write output if something goes wrong.
function C-Get-AssemblyUses {
    <#
    .SYNOPSIS
    Lists every type and member one Compze sproj's compiled assembly uses of others, and whether each is internal to the assembly that declares it

    .DESCRIPTION
    For the questions a split of Compze asks: what crosses an InternalsVisibleTo grant, and so what a grant could be
    removed for; what a package would have to copy, or another make public, before it can move to another repository;
    and whether a step of such work left behind any use it set out to remove.

    For each assembly of the Consumer sprojs, it lists each type and member the assembly references in the assemblies of
    the Provider sprojs, with the member's signature, and whether the declaration is visible outside its assembly:
    public, or protected in a public type, which needs no InternalsVisibleTo grant. A type referenced with none of its
    members gets one line of its own.

    Where the answer comes from: the metadata of the compiled assemblies, exact: an overload is matched by its signature,
    and a member referenced through a derived type is looked up in its base types in the same assembly. It reads the
    assemblies of the latest Debug build, and builds the solution first, unless NoBuild. Properties show as their get_
    and set_ methods, events as their add_ and remove_ methods, and extension blocks as the static methods the compiler
    makes of them.

    The work is done by Internals/AssemblyUses.cs, run with dotnet run --file.

    .PARAMETER Consumer
    The sprojs whose assemblies' uses to list, by sproj name, wildcards allowed: Compze libraries, tests and samples.

    .PARAMETER Provider
    The sprojs whose types and members the uses are of, by sproj name, wildcards allowed. Defaults to every library under
    src other than the consumers.

    .PARAMETER InternalOnly
    List only the uses of what isn't visible outside its assembly: what needs an InternalsVisibleTo grant, and what a
    move to another repository would break.

    .PARAMETER NoBuild
    Use the assemblies as last built.

    .OUTPUTS
    One object per use: Consumer, Provider, Type, Member, Signature and Visibility: public, internal, or unknown for a
    declaration the provider's metadata doesn't hold, such as a member inherited from a type in a third assembly.

    .EXAMPLE
    C-Get-AssemblyUses Compze.Internals.Sql.Common -Provider Compze.Internals.SystemBX -InternalOnly | Format-Table Type, Member, Signature

    What Compze.Internals.Sql.Common uses of Compze.Internals.SystemBX's internals, which SystemBX's InternalsVisibleTo grant to it lets it use.

    .EXAMPLE
    C-Get-AssemblyUses Compze.Tessaging, Compze.Teventive -Provider Compze.Internals.SystemBX -NoBuild | Group-Object Consumer, Type | Format-Table Count, Name

    Which of SystemBX's types each of two packages uses, and how much of each.
    #>
    [CmdletBinding()]
    param(
        [Parameter(Mandatory, Position = 0)]
        [string[]]$Consumer,
        [string[]]$Provider,
        [switch]$InternalOnly,
        [switch]$NoBuild
    )

    $ErrorActionPreference = 'Stop'

    function SelectProjectsByName($ProjectFiles, [string[]]$Patterns, [string]$ParameterName) {
        foreach ($pattern in $Patterns) {
            $matching = @($ProjectFiles | Where-Object { $_.BaseName -like $pattern })
            if ($matching.Count -eq 0) { throw "No sproj matches $ParameterName '$pattern'." }
            $matching
        }
    }

    function BuiltAssemblyOf($ProjectFile, [switch]$Required) {
        # The assembly of the project's latest Debug build. A provider not built, such as one the solution leaves out, is
        # passed over; a consumer not built is an error.
        $outputFolder = Get-BuiltOutputFolder -ProjectFile $ProjectFile.FullName
        if ($outputFolder) { return Join-Path $outputFolder "$($ProjectFile.BaseName).dll" }
        if ($Required) { throw "$($ProjectFile.BaseName) is not built: run C-Build, or leave out -NoBuild." }
    }

    $projectFiles = @(Get-AllProjectFiles -SolutionPath $script:CompzeSolutionPath)
    $consumerProjects = @(SelectProjectsByName $projectFiles $Consumer 'Consumer')
    $providerProjects = if ($Provider) {
        @(SelectProjectsByName $projectFiles $Provider 'Provider')
    } else {
        $sourceFolder = [IO.Path]::GetFullPath($script:CompzeSrcRoot) + [IO.Path]::DirectorySeparatorChar
        @($projectFiles | Where-Object { $_.FullName.StartsWith($sourceFolder, [StringComparison]::OrdinalIgnoreCase) -and $consumerProjects.FullName -notcontains $_.FullName })
    }

    if (-not $NoBuild -and -not (Invoke-BuildWithValidation)) {
        Write-Error "The build failed, so the assemblies can't be read."
        return
    }

    $arguments = @()
    foreach ($project in $consumerProjects) { $arguments += @('--consumer', (BuiltAssemblyOf $project -Required)) }
    foreach ($project in $providerProjects) {
        $assembly = BuiltAssemblyOf $project
        if ($assembly) { $arguments += @('--provider', $assembly) }
    }

    $lines = dotnet run --file (Join-Path $PSScriptRoot 'Internals/AssemblyUses.cs') -- @arguments
    if ($LASTEXITCODE -ne 0) {
        $lines | Out-Host
        Write-Error "Reading the assemblies' uses failed."
        return
    }

    foreach ($line in $lines) {
        $fields = $line -split "`t"
        if ($InternalOnly -and $fields[5] -eq 'public') { continue }
        [PSCustomObject]@{
            Consumer   = $fields[0]
            Provider   = $fields[1]
            Type       = $fields[2]
            Member     = $fields[3]
            Signature  = $fields[4]
            Visibility = $fields[5]
        }
    }
}
