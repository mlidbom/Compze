# NOTE: Scripts that make changes should NOT log everything they do. They should only write output if something goes wrong.

function Add-ProjectReference {
    <#
    .SYNOPSIS
    Adds a ProjectReference to a .csproj file
    
    .DESCRIPTION
    Adds a ProjectReference element to a .csproj file if it doesn't already exist. It writes the path with backslashes on
    every operating system, as Compze's .csproj files have them: MSBuild reads them on each.
    
    .PARAMETER CsprojPath
    Path to the .csproj file
    
    .PARAMETER ReferencePath
    Relative path to the referenced project (e.g., "..\Other\Project.csproj")
    #>
    [CmdletBinding()]
    [Diagnostics.CodeAnalysis.SuppressMessageAttribute('PSUseApprovedVerbs', '')]
    param(
        [Parameter(Mandatory = $true)]
        [string]$CsprojPath,
        
        [Parameter(Mandatory = $true)]
        [string]$ReferencePath
    )
    
    if (-not (Test-Path $CsprojPath)) {
        Write-Error "Project file not found: $CsprojPath"
        return
    }
    
    [xml]$xml = Get-Content $CsprojPath
    
    # Check if reference already exists
    $existingRef = $xml.SelectNodes("//ProjectReference[@Include]") | 
        Where-Object { $_.GetAttribute("Include").Replace('\', '/') -eq $ReferencePath.Replace('\', '/') } |
        Select-Object -First 1
    
    if ($existingRef) {
        return # Already exists
    }
    
    # Find or create an unconditional ItemGroup for ProjectReferences: a conditional one's condition would apply to this
    # reference too
    $itemGroup = $xml.SelectSingleNode("//ItemGroup[not(@Condition) and ProjectReference]")
    
    if (-not $itemGroup) {
        # Create a new ItemGroup
        $itemGroup = $xml.CreateElement("ItemGroup")
        $xml.DocumentElement.AppendChild($itemGroup) | Out-Null
    }
    
    # Create and add the ProjectReference element
    $projectRef = $xml.CreateElement("ProjectReference")
    $projectRef.SetAttribute("Include", $ReferencePath.Replace('/', '\'))
    $itemGroup.AppendChild($projectRef) | Out-Null
    
    Save-XmlWithThreeSpacesIndentation -Xml $xml -Path $CsprojPath
}
