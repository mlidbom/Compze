function Get-TopChangelogSection([string[]]$Lines) {
    $section = Get-ChangelogSectionsWithLines $Lines | Select-Object -First 1
    if (-not $section) { throw "C-Prepare-Release: a changelog has no '## <version>' section." }
    return $section
}

function Get-ChangelogSectionsWithLines([string[]]$Lines) {
    # Each "## <version>" section: its version, the index of its heading, the index of the line after it ends, and the
    # lines between them. The version is the heading's first word, as in the release scripts' Changelogs.ps1.
    $headingIndexes = @(for ($index = 0; $index -lt $Lines.Count; $index++) { if ($Lines[$index] -match '^## ') { $index } })
    for ($position = 0; $position -lt $headingIndexes.Count; $position++) {
        $headingIndex = $headingIndexes[$position]
        $endIndex = if ($position + 1 -lt $headingIndexes.Count) { $headingIndexes[$position + 1] } else { $Lines.Count }
        [PSCustomObject]@{
            Version      = ($Lines[$headingIndex].Substring(3).Trim() -split '\s+')[0]
            HeadingIndex = $headingIndex
            EndIndex     = $endIndex
            BodyLines    = @(if ($endIndex - 1 -gt $headingIndex) { $Lines[($headingIndex + 1)..($endIndex - 1)] })
        }
    }
}

function Read-ReleaseTextFile([string]$Path) {
    # The file's lines, its line ending and whether it starts with a byte order mark, so Write-ReleaseTextFile writes it back the way it was.
    $bytes = [System.IO.File]::ReadAllBytes($Path)
    $hasByteOrderMark = $bytes.Length -ge 3 -and $bytes[0] -eq 0xEF -and $bytes[1] -eq 0xBB -and $bytes[2] -eq 0xBF
    $text = [System.Text.UTF8Encoding]::new($false).GetString($bytes, $(if ($hasByteOrderMark) { 3 } else { 0 }), $bytes.Length - $(if ($hasByteOrderMark) { 3 } else { 0 }))
    $lineEnding = if ($text.Contains("`r`n")) { "`r`n" } else { "`n" }
    $normalized = $text.Replace("`r`n", "`n")
    return [PSCustomObject]@{ Path = $Path; Text = $normalized; Lines = @($normalized -split "`n"); LineEnding = $lineEnding; HasByteOrderMark = $hasByteOrderMark }
}

function Write-ReleaseTextFile($File, [string[]]$Lines) {
    [System.IO.File]::WriteAllText($File.Path, ($Lines -join $File.LineEnding), [System.Text.UTF8Encoding]::new($File.HasByteOrderMark))
}
