# NOTE: Scripts that make changes should NOT log everything they do. They should only write output if something goes wrong.

function Convert-ProjectFileReferences {
    <#
    .SYNOPSIS
    Rewrites a .csproj's references to Compze's projects: each flex reference, and each PackageReference whose project the repository holds, becomes the reference a decision gives it

    .DESCRIPTION
    Used when projects move between repositories, where FlexRef's sync can't help: the projects that arrive in a repository
    that doesn't use FlexRef need plain references, and the projects that stay behind reference the moved ones as packages
    at a version Compze chose, where FlexRef's sync would retain the flex reference's floating version.

    For each flex reference, the block of two ItemGroups that FlexRef writes, with its marking comment, Decide gets the
    package id and the full path of the ProjectReference's project, and returns:
    - 'Project': the ProjectReference, as the flex reference names it;
    - a version, or an MSBuild property such as '$(CompzeThreadingVersion)': a PackageReference at that version;
    - $null: the flex reference stays as it is.

    With -RepositoryProjects, a plain PackageReference to a package whose project the repository holds becomes a
    ProjectReference to it, as when that project has just arrived.

    The converted flex references go into one ItemGroup where the first of them was. The file's line endings and byte order
    mark are preserved. Returns whether the file changed.

    .PARAMETER ProjectFile
    The .csproj to rewrite.

    .PARAMETER Decide
    A script block given the package id and the full path of the flex reference's project file.

    .PARAMETER RepositoryProjects
    Package id to project file, of the projects the .csproj's repository holds.
    #>
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)][string]$ProjectFile,
        [Parameter(Mandatory)][scriptblock]$Decide,
        [hashtable]$RepositoryProjects = @{}
    )

    $ErrorActionPreference = 'Stop'

    $bytes = [IO.File]::ReadAllBytes($ProjectFile)
    $hasByteOrderMark = $bytes.Length -ge 3 -and $bytes[0] -eq 0xEF -and $bytes[1] -eq 0xBB -and $bytes[2] -eq 0xBF
    $textStart = if ($hasByteOrderMark) { 3 } else { 0 }
    $original = [Text.UTF8Encoding]::new($false).GetString($bytes, $textStart, $bytes.Length - $textStart)
    $newline = if ($original.Contains("`r`n")) { "`r`n" } else { "`n" }
    $projectFolder = Split-Path -Parent $ProjectFile

    $flexReference = [regex]::new(
        "[ \t]*<!-- (?<package>[\w.]+) \S+ flex reference -->\r?\n" +
        "[ \t]*<ItemGroup Condition=""'\`$\(UsePackageReference_\w+\)' == 'true'"">\r?\n" +
        "[ \t]*<PackageReference Include=""\k<package>"" Version=""[^""]*"" />\r?\n" +
        "[ \t]*</ItemGroup>\r?\n" +
        "[ \t]*<ItemGroup Condition=""'\`$\(UsePackageReference_\w+\)' != 'true'"">\r?\n" +
        "[ \t]*<ProjectReference Include=""(?<project>[^""]+)"" />\r?\n" +
        "[ \t]*</ItemGroup>\r?\n")

    $retainedText = [Text.StringBuilder]::new()
    $converted = [Collections.Generic.List[string]]::new()
    $insertionOffset = -1
    $position = 0
    foreach ($match in $flexReference.Matches($original)) {
        [void]$retainedText.Append($original, $position, $match.Index - $position)
        $position = $match.Index + $match.Length
        $packageId = $match.Groups['package'].Value
        $projectPath = $match.Groups['project'].Value
        $decision = & $Decide $packageId ([IO.Path]::GetFullPath((Join-Path $projectFolder $projectPath)))
        if ($null -eq $decision) {
            [void]$retainedText.Append($match.Value)
            continue
        }
        if ($insertionOffset -lt 0) { $insertionOffset = $retainedText.Length }
        $converted.Add($(if ($decision -eq 'Project') { "<ProjectReference Include=""$projectPath"" />" }
                         else { "<PackageReference Include=""$packageId"" Version=""$decision"" />" }))
    }
    [void]$retainedText.Append($original, $position, $original.Length - $position)
    $text = $retainedText.ToString()
    if ($converted.Count -gt 0) {
        $references = ($converted | Sort-Object | ForEach-Object { "    $_$newline" }) -join ''
        $text = $text.Insert($insertionOffset, "  <ItemGroup>$newline$references  </ItemGroup>$newline")
    }

    foreach ($packageId in $RepositoryProjects.Keys) {
        $packageReference = [regex]::new("<PackageReference Include=""$([regex]::Escape($packageId))"" Version=""[^""]*"" />")
        $relativePath = [IO.Path]::GetRelativePath($projectFolder, $RepositoryProjects[$packageId]).Replace('/', '\')
        $text = $packageReference.Replace($text, "<ProjectReference Include=""$relativePath"" />")
    }

    if ($text -ceq $original) { return $false }
    [IO.File]::WriteAllText($ProjectFile, $text, [Text.UTF8Encoding]::new($hasByteOrderMark))
    return $true
}
