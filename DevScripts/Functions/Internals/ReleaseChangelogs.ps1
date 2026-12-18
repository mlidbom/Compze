# A package's changelog, src/<PackageId>/CHANGELOG.md, as the release preparation and its checks read and write it: its
# preamble, the title and the text above the first section; its ## Unreleased section, which gains an entry with each
# change during development; and the section of each version released, or prepared for release, newest first. A version's
# section is what its release says it changed: the text of its GitHub release and its package's release notes
# (.github/scripts/lib/Changelogs.ps1).

$script:UnreleasedHeading = '## Unreleased'

# The entry of a package with no changes of its own in a release: every release publishes all of Compze's packages.
$script:NoChangesOfItsOwnEntry = "- No changes of its own: every release publishes all of Compze's packages."

function Read-ReleaseChangelog([string]$Path) {
    # The changelog, as ConvertFrom-ReleaseChangelogLines reads it, with its File (Read-ReleaseTextFile) to write it back to.
    $file = Read-ReleaseTextFile $Path
    $changelog = ConvertFrom-ReleaseChangelogLines $file.Lines $Path
    $changelog | Add-Member -NotePropertyName File -NotePropertyValue $file -PassThru
}

function ConvertFrom-ReleaseChangelogLines([string[]]$Lines, [string]$Source) {
    # The changelog of the lines: its Preamble lines, its Unreleased entries, and its versions' Sections, each with its
    # Version, its Heading and its Entries. An entry is a line of a section, its blank lines at either end left out. A
    # changelog with no ## Unreleased section has no Unreleased entries. $Source names the changelog in a refusal.
    $headingIndexes = @(for ($index = 0; $index -lt $Lines.Count; $index++) { if ($Lines[$index] -match '^## ') { $index } })
    $preambleEnd = if ($headingIndexes.Count -gt 0) { $headingIndexes[0] } else { $Lines.Count }
    $sections = @(for ($position = 0; $position -lt $headingIndexes.Count; $position++) {
        $headingIndex = $headingIndexes[$position]
        $endIndex = if ($position + 1 -lt $headingIndexes.Count) { $headingIndexes[$position + 1] } else { $Lines.Count }
        $heading = $Lines[$headingIndex].TrimEnd()
        [PSCustomObject]@{
            Version = ($heading.Substring(3).Trim() -split '\s+')[0]
            Heading = $heading
            Entries = @(Get-ChangelogEntries @(if ($endIndex - 1 -gt $headingIndex) { $Lines[($headingIndex + 1)..($endIndex - 1)] }))
        }
    })
    $unreleased = @($sections | Where-Object { $_.Heading -eq $script:UnreleasedHeading })
    if ($unreleased.Count -gt 1) { throw "$Source has more than one '$script:UnreleasedHeading' section." }
    if ($unreleased.Count -eq 1 -and $sections[0].Heading -ne $script:UnreleasedHeading) { throw "$Source has its '$script:UnreleasedHeading' section below a version's: it goes at the top." }
    [PSCustomObject]@{
        Preamble   = @(Get-ChangelogEntries @(if ($preambleEnd -gt 0) { $Lines[0..($preambleEnd - 1)] }))
        Unreleased = @(if ($unreleased.Count -eq 1) { $unreleased[0].Entries })
        Sections   = @($sections | Where-Object { $_.Heading -ne $script:UnreleasedHeading })
    }
}

function Write-ReleaseChangelog($Changelog) {
    # Writes the changelog as Read-ReleaseChangelog read it, with its ## Unreleased section at the top: a blank line after
    # each heading and after each section.
    $lines = @($Changelog.Preamble) + @('') + @(Format-ChangelogSection $script:UnreleasedHeading $Changelog.Unreleased) +
             @($Changelog.Sections | ForEach-Object { Format-ChangelogSection $_.Heading $_.Entries })
    Write-ReleaseTextFile $Changelog.File $lines
}

function Format-ChangelogSection([string]$Heading, [string[]]$Entries) {
    $Heading
    ''
    if (@($Entries).Count -gt 0) {
        $Entries
        ''
    }
}

function Get-ChangelogEntries([string[]]$Lines) {
    # The lines, their blank lines at either end left out.
    $first = 0
    while ($first -lt $Lines.Count -and -not $Lines[$first].Trim()) { $first++ }
    $last = $Lines.Count - 1
    while ($last -ge $first -and -not $Lines[$last].Trim()) { $last-- }
    if ($last -ge $first) { $Lines[$first..$last] }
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
