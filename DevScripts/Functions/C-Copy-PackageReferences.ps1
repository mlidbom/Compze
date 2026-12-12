# NOTE: Scripts that make changes should NOT log everything they do. They should only write output if something goes wrong.

function C-Copy-PackageReferences {
    <#
    .SYNOPSIS
    Copies all PackageReference entries from one .csproj to another

    .DESCRIPTION
    Reads all PackageReference elements from the source .csproj file and adds them
    to the target .csproj file, preserving child elements (e.g., PrivateAssets, IncludeAssets).
    Copies both conditional ItemGroups of a FlexRef pair, with the ProjectReference relative to the target.
    Skips any package references that already exist in the target.

    .PARAMETER SourceCsprojPath
    Path to the .csproj file to copy package references from

    .PARAMETER TargetCsprojPath
    Path to the .csproj file to copy package references to
    #>
    [CmdletBinding()]
    [Diagnostics.CodeAnalysis.SuppressMessageAttribute('PSUseApprovedVerbs', '')]
    param(
        [Parameter(Mandatory = $true)]
        [string]$SourceCsprojPath,

        [Parameter(Mandatory = $true)]
        [string]$TargetCsprojPath
    )

    if (-not (Test-Path $SourceCsprojPath)) {
        Write-Error "Source project file not found: $SourceCsprojPath"
        return
    }

    if (-not (Test-Path $TargetCsprojPath)) {
        Write-Error "Target project file not found: $TargetCsprojPath"
        return
    }

    [xml]$sourceXml = Get-Content $SourceCsprojPath
    $packageReferences = $sourceXml.SelectNodes("//PackageReference[@Include]")

    if (-not $packageReferences -or $packageReferences.Count -eq 0) {
        return
    }

    [xml]$targetXml = Get-Content $TargetCsprojPath

    $itemGroup = $targetXml.SelectSingleNode("/Project/ItemGroup[not(@Condition) and PackageReference]")
    $changed = $false

    foreach ($pkgRef in $packageReferences) {
        $pkgName = $pkgRef.GetAttribute("Include")

        # Skip if already exists
        $existing = $targetXml.SelectNodes("//PackageReference[@Include]") |
            Where-Object { $_.GetAttribute("Include") -eq $pkgName } |
            Select-Object -First 1
        if ($existing) { continue }

        $packageHalf = $pkgRef.ParentNode
        if ($packageHalf.GetAttribute("Condition") -match "^'\`$\((UsePackageReference_\w+)\)' == 'true'$") {
            $projectCondition = "'`$($($Matches[1]))' != 'true'"
            $projectHalf = $packageHalf.NextSibling
            if ($projectHalf -isnot [System.Xml.XmlElement] -or $projectHalf.GetAttribute("Condition") -ne $projectCondition -or
                -not $projectHalf.SelectSingleNode("ProjectReference[@Include]")) {
                throw "Cannot copy the FlexRef pair for $pkgName in $SourceCsprojPath. Its ProjectReference group is missing."
            }
            $comment = $packageHalf.PreviousSibling
            if ($comment -is [System.Xml.XmlComment] -and $comment.Value -like '*flex reference*') {
                $null = $targetXml.DocumentElement.AppendChild($targetXml.ImportNode($comment, $true))
            }
            $null = $targetXml.DocumentElement.AppendChild($targetXml.ImportNode($packageHalf, $true))
            $projectGroup = $targetXml.ImportNode($projectHalf, $true)
            $projectRef = $projectGroup.SelectSingleNode("ProjectReference[@Include]")
            $sourceFolder = Split-Path -Parent (Resolve-Path -LiteralPath $SourceCsprojPath).Path
            $targetFolder = Split-Path -Parent (Resolve-Path -LiteralPath $TargetCsprojPath).Path
            $projectPath = [IO.Path]::GetFullPath($projectRef.GetAttribute("Include").Replace('\', '/'), $sourceFolder)
            $projectRef.SetAttribute("Include", [IO.Path]::GetRelativePath($targetFolder, $projectPath).Replace('/', '\'))
            $null = $targetXml.DocumentElement.AppendChild($projectGroup)
        } else {
            if (-not $itemGroup) {
                $itemGroup = $targetXml.DocumentElement.AppendChild($targetXml.CreateElement("ItemGroup"))
            }
            $null = $itemGroup.AppendChild($targetXml.ImportNode($pkgRef, $true))
        }
        $changed = $true
    }

    if ($changed) {
        Save-XmlWithThreeSpacesIndentation -Xml $targetXml -Path $TargetCsprojPath
    }
}
