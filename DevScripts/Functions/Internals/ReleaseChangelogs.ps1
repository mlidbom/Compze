# A package's changelog, src/<PackageId>/CHANGELOG.md, as the release preparation and its checks read and write it: its
# preamble, the title and the text above the first section, and the section of each version released, or prepared for
# release, newest first. A version's section is what its release says it changed: the text of its GitHub release and its
# package's release notes (.github/scripts/lib/Changelogs.ps1).
#
# The entries that await the next release are files of their own, src/<PackageId>/changelog-entries/<any name>.md, each
# with one entry or more: two branches never change the same file, so their entries merge without conflicts, and none
# lands in a released section. Preparing a release moves them into its section, in the order of their file names
# (Magnus, 2026-12-18, topic b347eb9ea84144e3996b65b4944bce72).

$script:ChangelogEntriesFolder = 'changelog-entries'

# The entry of a package with no changes of its own in a release: every release publishes all of Compze's packages.
$script:NoChangesOfItsOwnEntry = "- No changes of its own: every release publishes all of Compze's packages."

function Read-ReleaseChangelog([string]$Path) {
    # The changelog, as ConvertFrom-ReleaseChangelogLines reads it, with its File (Read-ReleaseTextFile) to write it back to.
    $file = Read-ReleaseTextFile $Path
    $changelog = ConvertFrom-ReleaseChangelogLines $file.Lines $Path
    $changelog | Add-Member -NotePropertyName File -NotePropertyValue $file -PassThru
}

function ConvertFrom-ReleaseChangelogLines([string[]]$Lines, [string]$Source) {
    # The changelog of the lines: its Preamble lines, and its versions' Sections, each with its Version, its Heading and its
    # Entries, its lines without the blank lines at either end. Rejects a section whose heading names no version: the
    # entries that await a release are files of their own. $Source names the changelog in a rejection.
    $headingIndexes = @(for ($index = 0; $index -lt $Lines.Count; $index++) { if ($Lines[$index] -match '^## ') { $index } })
    $preambleEnd = if ($headingIndexes.Count -gt 0) { $headingIndexes[0] } else { $Lines.Count }
    $sections = @(for ($position = 0; $position -lt $headingIndexes.Count; $position++) {
        $headingIndex = $headingIndexes[$position]
        $endIndex = if ($position + 1 -lt $headingIndexes.Count) { $headingIndexes[$position + 1] } else { $Lines.Count }
        $heading = $Lines[$headingIndex].TrimEnd()
        $version = ($heading.Substring(3).Trim() -split '\s+')[0].Trim('[', ']')
        if (-not (ConvertTo-ChangelogVersion $version)) { throw "$Source has a section '$heading', which names no version. A section is a release's: the entries that await the next release are files of their own, under the package's $script:ChangelogEntriesFolder folder." }
        [PSCustomObject]@{
            Version = $version
            Heading = $heading
            Entries = @(Get-ChangelogEntries @(if ($endIndex - 1 -gt $headingIndex) { $Lines[($headingIndex + 1)..($endIndex - 1)] }))
        }
    })
    [PSCustomObject]@{
        Preamble = @(Get-ChangelogEntries @(if ($preambleEnd -gt 0) { $Lines[0..($preambleEnd - 1)] }))
        Sections = $sections
    }
}

function Write-ReleaseChangelog($Changelog) {
    # Writes the changelog as Read-ReleaseChangelog read it: a blank line after each heading and after each section.
    $lines = @($Changelog.Preamble) + @('') + @($Changelog.Sections | ForEach-Object { $_.Heading; ''; if (@($_.Entries).Count -gt 0) { $_.Entries; '' } })
    Write-ReleaseTextFile $Changelog.File $lines
}

function Get-ChangelogEntryFiles([string]$PackageFolder) {
    # The files of the entries that await the package's next release, in the order of their names.
    $folder = Join-Path $PackageFolder $script:ChangelogEntriesFolder
    if (-not (Test-Path -LiteralPath $folder)) { return }
    Get-ChildItem -LiteralPath $folder -File -Filter '*.md' | Sort-Object Name
}

function Read-ChangelogEntryFile($File) {
    # The entries of a file under a package's changelog-entries folder: its lines, without the blank lines at either end.
    Get-ChangelogEntries @((Read-ReleaseTextFile $File.FullName).Lines)
}

function ConvertTo-ChangelogVersion([string]$Version) {
    # The version a changelog's heading names, as a semantic version; $null when it names none.
    $semanticVersion = $null
    if ([System.Management.Automation.SemanticVersion]::TryParse($Version, [ref]$semanticVersion)) { return $semanticVersion }
    return $null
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
