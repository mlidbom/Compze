# NOTE: Scripts that make changes should NOT log everything they do. They should only write output if something goes wrong.
function C-Ensure-CsprojfilesExcludeCsFilesFromProjectsInSubfoldersAndDocsFolders {
    <#
    .SYNOPSIS
    Ensures .csproj files exclude .cs files from projects in subfolders and properly handle _docs folders

    .DESCRIPTION
    For each project under src/ and test/, maintains the two sections of its .csproj that this command writes, each a
    comment saying so followed by an ItemGroup:
    - a project with other projects in its subfolders removes their files from its own (Compile, EmbeddedResource,
      None, Content);
    - a project with _docs folders compiles none of their .cs files, while keeping them visible in Solution Explorer.

    A section is rewritten where it stands, added when it is new, and removed when nothing calls for it any more. It
    stands before the project's flex references, where it agrees with C-FlexRef-Sync, which writes the flex references
    last: a new section goes before them, or before </Project> in a project with none, and one that stands after them
    moves before them. Nothing else in a .csproj is touched, a file keeps its line endings and its indentation, and a
    file whose sections are already right is not written. Its indentation is that of its first indented element, as
    FlexRef's sync takes it, so that neither rewrites the other's lines.

    Which projects and _docs folders there are is what git sees: the files it tracks, and the new ones it doesn't
    ignore. Build output, such as the website's _site, and folders that link to others, such as its Compze junctions,
    are ignored, so their copies of _docs folders and projects count for nothing.
    #>
    [Diagnostics.CodeAnalysis.SuppressMessageAttribute('PSUseApprovedVerbs', '')]
    param()

    $maintainedBy = 'This section is automatically maintained by DevScripts\C-Ensure-CsprojfilesExcludeCsFilesFromProjectsInSubfoldersAndDocsFolders.ps1'
    # The sections are found, and written, in the .csproj's text with LF line endings.
    $docsSectionPattern = '(?s)\n[ \t]*<!-- Exclude _docs files from compilation but keep them visible\.[^>]*?-->\s*<ItemGroup>.*?</ItemGroup>'
    $subdirectoriesSectionPattern = '(?s)\n[ \t]*<!-- Exclude subdirectories that have their own \.csproj files[^>]*?-->\s*<ItemGroup>.*?</ItemGroup>'
    # The first flex reference: an ItemGroup whose Condition names a FlexRef property, UsePackageReference_<package>, with
    # the comment FlexRef writes before it. FlexRef removes each such ItemGroup at a sync, and writes them again last.
    $firstFlexReferencePattern = '(?s)\n[ \t]*(?:<!--(?:(?!-->).)*-->\s*)?<ItemGroup Condition="[^"]*\$\(UsePackageReference_'

    function Get-SourceFiles {
        # The repository-relative paths, with forward slashes, of the files under src/ and test/ that git tracks and
        # still exist, and of the new ones it doesn't ignore.
        # --deduplicate lists a file in a merge conflict once, rather than once for each side
        $listed = git -C $script:CompzeRoot ls-files --cached --others --exclude-standard --deduplicate -- src test
        if ($LASTEXITCODE -ne 0) { throw "git ls-files failed in $($script:CompzeRoot)" }
        $deleted = [System.Collections.Generic.HashSet[string]]::new([string[]]@(git -C $script:CompzeRoot ls-files --deleted -- src test))
        return @($listed | Where-Object { -not $deleted.Contains($_) })
    }

    function Build-DocsSection {
        param([string[]]$docsFolders, [string]$indentation)

        $lines = foreach ($folder in $docsFolders | Sort-Object) {
            "$indentation$indentation<Compile Remove=`"$folder\**\*.cs`" />"
            "$indentation$indentation<None Include=`"$folder\**\*.cs`" />"
        }

        return @"
$indentation<!-- Exclude _docs files from compilation but keep them visible.
$indentation     $maintainedBy -->
$indentation<ItemGroup>
$($lines -join "`n")
$indentation</ItemGroup>
"@
    }

    function Build-SubdirectoriesSection {
        param([string[]]$subdirectories, [string]$indentation)

        $lines = foreach ($subdirectory in $subdirectories | Sort-Object) {
            foreach ($itemType in 'Compile', 'EmbeddedResource', 'None', 'Content') {
                "$indentation$indentation<$itemType Remove=`"$subdirectory\**`" />"
            }
        }

        return @"
$indentation<!-- Exclude subdirectories that have their own .csproj files to prevent compilation errors.
$indentation     $maintainedBy -->
$indentation<ItemGroup>
$($lines -join "`n")
$indentation</ItemGroup>
"@
    }

    function Get-Indentation {
        # The project file's indentation: that of its first indented element. Three spaces, as Compze's .editorconfig says,
        # for one that shows none.
        param([string]$content)

        if ($content -match '\n([ \t]+)<') { return $Matches[1] }
        return '   '
    }

    function Set-MaintainedSection {
        # The content with the sections that the pattern finds removed, duplicates included, and the new one, unless it is
        # empty, where the first of them stood. Before the first flex reference when none stood before it, or before
        # </Project> in a project with no flex reference.
        param([string]$content, [string]$sectionPattern, [string]$section)

        $found = [regex]::Matches($content, $sectionPattern)
        $place = if ($found.Count -gt 0) { $found[0].Index } else { -1 }
        for ($index = $found.Count - 1; $index -ge 0; $index--) {
            $content = $content.Remove($found[$index].Index, $found[$index].Length)
        }
        if (-not $section) { return $content }

        # This script's here-strings have the line endings of its own checkout
        $section = $section.Replace("`r`n", "`n")
        $firstFlexReference = [regex]::Match($content, $firstFlexReferencePattern)
        if ($firstFlexReference.Success -and ($place -lt 0 -or $place -gt $firstFlexReference.Index)) { $place = $firstFlexReference.Index }
        if ($place -lt 0) { return $content -replace '\s*</Project>(\s*)$', "`n$section`n</Project>`$1" }
        return $content.Insert($place, "`n$section")
    }

    function Get-ChildProjectDirectories {
        # The directories, relative to the project's and with backslashes, of the other projects below the project's directory
        param([string]$projectFile, [string]$prefix, [string[]]$projectFiles)

        $directories = [System.Collections.Generic.List[string]]::new()
        foreach ($otherProjectFile in $projectFiles) {
            if (-not $otherProjectFile.StartsWith($prefix, [StringComparison]::Ordinal) -or $otherProjectFile -eq $projectFile) { continue }
            $directory = (Split-Path $otherProjectFile.Substring($prefix.Length) -Parent) -replace '/', '\'
            if ($directory -and -not $directories.Contains($directory)) { $directories.Add($directory) }
        }
        return , $directories.ToArray()
    }

    function Get-DocsFolders {
        # The _docs folders, relative to the project's directory and with backslashes, that hold files of the project's own:
        # files in a child project's directory are that project's.
        param([string]$prefix, [string[]]$childProjectDirectories, [string[]]$docsFiles)

        $folders = [System.Collections.Generic.List[string]]::new()
        foreach ($docsFile in $docsFiles) {
            if (-not $docsFile.StartsWith($prefix, [StringComparison]::Ordinal)) { continue }
            $file = $docsFile.Substring($prefix.Length) -replace '/', '\'
            if ($childProjectDirectories.Where({ $file.StartsWith("$_\", [StringComparison]::Ordinal) }, 'First').Count -gt 0) { continue }
            if ($file -match '^(.*?(?:^|\\)_docs)\\' -and -not $folders.Contains($Matches[1])) { $folders.Add($Matches[1]) }
        }
        return , $folders.ToArray()
    }

    $sourceFiles = Get-SourceFiles
    $projectFiles = @($sourceFiles | Where-Object { $_ -like '*.csproj' })
    # Only a file with a _docs folder in its path can be in a project's _docs folder: each project looks through these alone
    $docsFiles = @($sourceFiles | Where-Object { $_ -match '(^|/)_docs/' })

    foreach ($projectFile in $projectFiles) {
        $projectDirectory = Split-Path $projectFile -Parent
        $prefix = "$($projectDirectory -replace '\\', '/')/"

        $childProjectDirectories = Get-ChildProjectDirectories -projectFile $projectFile -prefix $prefix -projectFiles $projectFiles
        $docsFolders = Get-DocsFolders -prefix $prefix -childProjectDirectories $childProjectDirectories -docsFiles $docsFiles

        $projectPath = Join-Path $script:CompzeRoot $projectFile
        $content = Get-Content $projectPath -Raw
        $indentation = Get-Indentation -content $content

        $docsSection = if ($docsFolders.Count -gt 0) { Build-DocsSection -docsFolders $docsFolders -indentation $indentation } else { '' }
        $subdirectoriesSection = if ($childProjectDirectories.Count -gt 0) { Build-SubdirectoriesSection -subdirectories $childProjectDirectories -indentation $indentation } else { '' }
        $newline = if ($content.Contains("`r`n")) { "`r`n" } else { "`n" }
        $updated = Set-MaintainedSection -content $content.Replace("`r`n", "`n") -sectionPattern $docsSectionPattern -section $docsSection
        $updated = Set-MaintainedSection -content $updated -sectionPattern $subdirectoriesSectionPattern -section $subdirectoriesSection
        $updated = $updated.Replace("`n", $newline)

        if ($updated -cne $content) {
            Set-Content -Path $projectPath -Value $updated -NoNewline
        }
    }
}
