# The PackageReference or PackageVersion items of one file. Keep its XML in memory until every read for the upgrade
# has succeeded. Preserve whitespace, the byte order mark and line endings, and write only files with an actual edit.
function Read-UpgradePackageFile([string]$Path, [string]$Name, [string]$ItemType) {
    $file = Read-ReleaseTextFile $Path
    $xml = [System.Xml.XmlDocument]::new()
    $xml.PreserveWhitespace = $true
    if ($file.Text -match "<$ItemType\b") { $xml.LoadXml($file.Text) }
    $items = @(foreach ($element in $xml.SelectNodes("//*[local-name()='ItemGroup']/*[local-name()='$ItemType' and @Include]")) {
        $packageId = $element.GetAttribute('Include')
        if ($packageId -notlike 'Compze.*') { continue }
        $group = $element.ParentNode
        $version = $element.GetAttributeNode('Version') ?? $element.SelectSingleNode("*[local-name()='Version']")
        [PSCustomObject]@{
            Element = $element
            FileName = $Name
            PackageId = $packageId
            Version = ${version}?.get_InnerText()
            VersionNode = $version
            # A Choose branch or a Target has execution conditions of its own. Only direct ItemGroups can be compared.
            KnownConditions = $group.ParentNode -eq $xml.DocumentElement
            Conditions = [string[]]@($group.GetAttribute('Condition').Trim(), $element.GetAttribute('Condition').Trim() | Where-Object { $_ })
        }
    })
    [PSCustomObject]@{ Name = $Name; TextFile = $file; Xml = $xml; Items = $items; Changed = $false }
}

function Test-SuccessorCoversItem($Successor, $Item) {
    return $Successor.KnownConditions -and ($Successor.Conditions.Count -eq 0 -or
        ($Item.KnownConditions -and [Linq.Enumerable]::SequenceEqual[string]($Successor.Conditions, $Item.Conditions)))
}

# Decide from the declarations in the original file. Renaming one of two mutually exclusive declarations of the
# same retired id must not turn it into an obstacle to renaming the other. Account for other retirements already
# planned in this file too: two retired ids can have a common successor.
function Get-RetiredPackageReplacements($File, $Successors, $LeaveInPlace = @()) {
    $renames = @{}
    foreach ($item in $File.Items) {
        $successorId = $Successors[$item.PackageId]
        if (-not $successorId -or $item.PackageId -in $LeaveInPlace) { continue }
        $existing = @($File.Items | Where-Object PackageId -eq $successorId) +
                    @($renames[$successorId] | Where-Object { $_ -and $_.PackageId -ne $item.PackageId })
        $action = if (-not $existing.Count) { 'Rename' }
                  elseif ($existing | Where-Object { Test-SuccessorCoversItem $_ $item }) { 'Remove' }
                  else { 'Keep' }
        if ($action -eq 'Rename') { $renames[$successorId] = @($renames[$successorId] | Where-Object { $_ }) + $item }
        [PSCustomObject]@{ File = $File; Item = $item; SuccessorId = $successorId; Action = $action }
    }
}

# A central version may still supply a reference the command leaves alone. Keep it, adding the successor beside it
# only if another reference needs the successor. All edits are in memory until every file is ready to write.
function Set-RetiredPackageReplacement($Replacement, $CentralVersionsStillUsed, $NewestVersions, $Replaced, $LeftInPlace) {
    $item = $Replacement.Item
    $element = $item.Element
    $successorId = $Replacement.SuccessorId
    if ($Replacement.Action -eq 'Keep') {
        $LeftInPlace.Add("  $($item.PackageId) in $($item.FileName): $successorId is present under a different or unknown condition.")
        return
    }

    $keepVersion = $CentralVersionsStillUsed -and $CentralVersionsStillUsed.Contains($item.PackageId)
    if ($Replacement.Action -eq 'Remove') {
        if ($keepVersion) { return }
        if ($element.PreviousSibling -is [System.Xml.XmlWhitespace]) { $null = $element.ParentNode.RemoveChild($element.PreviousSibling) }
        $null = $element.ParentNode.RemoveChild($element)
    } else {
        if ($keepVersion) {
            $copy = $element.CloneNode($true)
            if ($element.PreviousSibling -is [System.Xml.XmlWhitespace]) {
                $null = $element.ParentNode.InsertBefore($element.PreviousSibling.CloneNode($true), $element)
            }
            $null = $element.ParentNode.InsertBefore($copy, $element)
            $element = $copy
        }
        $element.SetAttribute('Include', $successorId)
        if ($item.VersionNode) {
            $version = $element.GetAttributeNode('Version') ?? $element.SelectSingleNode("*[local-name()='Version']")
            $version.set_InnerText($NewestVersions[$successorId])
        }
    }
    $Replacement.File.Changed = $true
    $null = $Replaced.Add($item.PackageId)
}
