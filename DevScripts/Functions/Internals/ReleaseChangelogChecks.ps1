# NOTE: Scripts that make changes should NOT log everything they do. They should only write output if something goes wrong.

function Assert-UnchangedReleasedChangelogSections([string]$Command) {
    # Rejects the release for $Command if a package's changelog has a section, for a version already released, whose entries
    # differ from those that release published: an entry under a released version is in no release's notes.
    #
    # It happened on merging main, while entries were written into the changelog's top section: main then released, and git
    # merged the branch's entry into the released section, seeing no conflict (topic c51a3462ba9746eca6de8deae231842c).
    # Entries are files of their own now, which no release changes, but a branch written before then, or an edit by hand,
    # can still put one there.
    #
    # Compared with the changelogs at the newest release tag, which hold every earlier released section as it was released,
    # since preparing a release changes no released section. A package that release didn't have has no released section.

    # The helpers come first: PowerShell knows a function only once its definition has run.
    function Format-ChangelogSectionChanges([string]$path, $section, [string[]]$releasedEntries) {
        "  $path, its $($section.Version) section:"
        foreach ($entry in @($section.Entries | Where-Object { $releasedEntries -cnotcontains $_ })) { "    not released: $entry" }
        foreach ($entry in @($releasedEntries | Where-Object { @($section.Entries) -cnotcontains $_ })) { "    released, and no longer there: $entry" }
    }

    function Get-ReleasedSectionChanges([string]$path, [string[]]$releasedLines) {
        $releasedSections = @((ConvertFrom-ReleaseChangelogLines $releasedLines "$path at $releaseTag").Sections)
        foreach ($section in @((Read-ReleaseChangelog (Join-Path $script:CompzeRoot $path)).Sections | Where-Object { (ConvertTo-ChangelogVersion $_.Version) -le $newestReleased })) {
            $releasedEntries = @($releasedSections | Where-Object Version -eq $section.Version | Select-Object -First 1 | ForEach-Object Entries)
            if ((@($section.Entries) -join "`n") -cne ($releasedEntries -join "`n")) { Format-ChangelogSectionChanges $path $section $releasedEntries }
        }
    }

    . (Join-Path $script:CompzeRoot ".github/scripts/lib/CompzeVersion.ps1")
    $newestReleased = Get-NewestReleasedVersion
    if (-not $newestReleased) { return }
    $releaseTag = "v$newestReleased"
    $changelogs = @(Get-CompzePackages $script:CompzeRoot | ForEach-Object Changelog | Where-Object { Test-Path -LiteralPath (Join-Path $script:CompzeRoot $_) })
    $releasedChangelogs = Read-CompzeFilesAtRevision -Revision $releaseTag -Path $changelogs

    $changed = @(foreach ($path in @($changelogs | Where-Object { $releasedChangelogs[$_] })) { Get-ReleasedSectionChanges $path $releasedChangelogs[$path] })
    if ($changed.Count -eq 0) { return }
    throw "$Command rejected the release and changed no files. These sections of the changelogs differ from what their release published. An entry under a released version is in no release's notes: move each entry the release didn't publish to a file of its own, src/<PackageId>/$script:ChangelogEntriesFolder/<any name>.md, and restore the rest.`n$($changed -join "`n")"
}

function Assert-NoPendingChangelogEntries([string]$Command) {
    # Rejects the release for $Command if a package has changelog entries in files of their own, under its changelog-entries folder:
    # they describe changes the release publishes, and a release publishes only its version's sections as its release
    # notes. C-Prepare-Release moves them there; entries that main brought in after the preparation stay behind until it
    # runs again.
    . (Join-Path $script:CompzeRoot ".github/scripts/lib/CompzeVersion.ps1")
    $waiting = @(foreach ($package in @(Get-CompzePackages $script:CompzeRoot)) {
        foreach ($file in @(Get-ChangelogEntryFiles (Join-Path $script:CompzeRoot "src/$($package.PackageId)"))) {
            "  src/$($package.PackageId)/$script:ChangelogEntriesFolder/$($file.Name):"
            Read-ChangelogEntryFile $file | ForEach-Object { "    $_" }
        }
    })
    if ($waiting.Count -eq 0) { return }
    throw "$Command rejected the release. These changelog entries await a release, and would be in no release's notes. Run C-Prepare-Release, which moves them into the section of the version being released.`n$($waiting -join "`n")"
}
