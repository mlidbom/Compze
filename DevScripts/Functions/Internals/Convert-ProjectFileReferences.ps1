# NOTE: Scripts that make changes should NOT log everything they do. They should only write output if something goes wrong.

function Convert-ProjectFileReferences {
    <#
    .SYNOPSIS
    Rewrites a .csproj's references when projects move between repositories: to those in another repository as packages, to those that have arrived in its own as projects

    .DESCRIPTION
    - A ProjectReference to a project that -PackageVersion names becomes a PackageReference at the version given there. These
      go into one ItemGroup, before the one that held the first of them, and an ItemGroup left empty is removed.
    - A PackageReference to a package whose project -RepositoryProjects names becomes a ProjectReference to it, as when that
      project has just arrived.

    Every other reference is left alone. The file's line endings and byte order mark are preserved. Returns whether the file
    changed.

    Fails when a ProjectReference it is to convert has metadata, such as ReferenceOutputAssembly, which says how to use a
    project's output: what it should become as a package is for you to decide.

    .PARAMETER ProjectFile
    The .csproj to rewrite.

    .PARAMETER PackageVersion
    Package id to version, or to an MSBuild property such as '$(CompzeThreadingVersion)' that sets it.

    .PARAMETER RepositoryProjects
    Package id to project file, of the projects the .csproj's repository holds.
    #>
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)][string]$ProjectFile,
        [hashtable]$PackageVersion = @{},
        [hashtable]$RepositoryProjects = @{}
    )

    $ErrorActionPreference = 'Stop'

    $bytes = [IO.File]::ReadAllBytes($ProjectFile)
    $hasByteOrderMark = $bytes.Length -ge 3 -and $bytes[0] -eq 0xEF -and $bytes[1] -eq 0xBB -and $bytes[2] -eq 0xBF
    $textStart = if ($hasByteOrderMark) { 3 } else { 0 }
    $original = [Text.UTF8Encoding]::new($false).GetString($bytes, $textStart, $bytes.Length - $textStart)
    $newline = if ($original.Contains("`r`n")) { "`r`n" } else { "`n" }
    $text = $original

    $packageReferences = [Collections.Generic.List[string]]::new()
    $insertionOffset = -1
    $indentation = ''
    foreach ($projectPath in @(Get-ProjectReferences -CsprojPath $ProjectFile)) {
        $projectName = [IO.Path]::GetFileNameWithoutExtension($projectPath.Replace('\', '/'))
        if (-not $PackageVersion.ContainsKey($projectName)) { continue }

        $reference = [regex]::Match($text, "(?m)^(?<indentation>[ \t]*)<ProjectReference Include=""$([regex]::Escape($projectPath))"" />[ \t]*\r?\n")
        if (-not $reference.Success) { throw "$ProjectFile's reference to $projectName has metadata, or shares its line: turn it into a package reference by hand." }
        if ($insertionOffset -lt 0) {
            $insertionOffset = $text.LastIndexOf("`n", $text.LastIndexOf('<ItemGroup', $reference.Index)) + 1
            $indentation = $reference.Groups['indentation'].Value
        }
        $text = $text.Remove($reference.Index, $reference.Length)
        $packageReferences.Add("$indentation<PackageReference Include=""$projectName"" Version=""$($PackageVersion[$projectName])"" />$newline")
    }
    if ($packageReferences.Count -gt 0) {
        $itemGroupIndentation = [regex]::Match($text.Substring($insertionOffset), '^[ \t]*').Value
        $text = $text.Insert($insertionOffset, "$itemGroupIndentation<ItemGroup>$newline$(($packageReferences | Sort-Object) -join '')$itemGroupIndentation</ItemGroup>$newline")
        $text = [regex]::Replace($text, '(?m)^[ \t]*<ItemGroup>\s*</ItemGroup>[ \t]*\r?\n', '')
    }

    foreach ($packageId in $RepositoryProjects.Keys) {
        $packageReference = [regex]::new("<PackageReference Include=""$([regex]::Escape($packageId))"" Version=""[^""]*"" />")
        $relativePath = [IO.Path]::GetRelativePath((Split-Path -Parent $ProjectFile), $RepositoryProjects[$packageId]).Replace('/', '\')
        $text = $packageReference.Replace($text, "<ProjectReference Include=""$relativePath"" />")
    }

    if ($text -ceq $original) { return $false }
    [IO.File]::WriteAllText($ProjectFile, $text, [Text.UTF8Encoding]::new($hasByteOrderMark))
    return $true
}
