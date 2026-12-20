# NOTE: Scripts that make changes should NOT log everything they do. They should only write output if something goes wrong.

function Assert-UnchangedReleasedChangelogSections([string]$Command) {
    # Rejects the release for $Command if a package's changelog has a section, for a version that has the package's release tag,
    # whose entries differ from those that release published: an entry under a released version is in no release's notes.
    #
    # It happened on merging main, while entries were written into the changelog's top section: main then released, and git
    # merged the branch's entry into the released section, seeing no conflict (topic c51a3462ba9746eca6de8deae231842c).
    # Entries are files of their own now, which no release changes, but a branch written before then, or an edit by hand,
    # can still put one there.
    #
    # Compared with the changelog at the package's newest release tag, which holds every earlier released section as it was
    # released, since preparing a release changes no released section: one read for each package, where the tag of each
    # section would be one for each version ever released.

    # The helpers come first: PowerShell knows a function only once its definition has run.
    function Get-ChangelogEntriesAtVersionTag([string]$packageId, [string]$path, [string]$version) {
        $lines = Read-CompzeFileAtRevision -Revision "$packageId/v$version" -Path $path
        $section = @((ConvertFrom-ReleaseChangelogLines @($lines) "$path at $packageId/v$version").Sections | Where-Object Version -eq $version) | Select-Object -First 1
        if ($section) { $section.Entries }
    }

    function Format-ChangelogSectionChanges($package, $section, [string[]]$releasedEntries) {
        "  $($package.Path), its $($section.Version) section, released as $($package.PackageId)/v$($section.Version):"
        foreach ($entry in @($section.Entries | Where-Object { $releasedEntries -cnotcontains $_ })) { "    not released: $entry" }
        foreach ($entry in @($releasedEntries | Where-Object { @($section.Entries) -cnotcontains $_ })) { "    released, and no longer there: $entry" }
    }

    . (Join-Path $script:CompzeRoot ".github/scripts/lib/CompzeVersion.ps1")
    $packages = @(Get-CompzePackages $script:CompzeRoot | Where-Object { Test-Path -LiteralPath (Join-Path $script:CompzeRoot $_.Changelog) })
    $versionsByPackage = @{}
    $commitsByTag = @{}
    foreach ($line in @(git -C $script:CompzeRoot for-each-ref 'refs/tags/*/v*' --format='%(refname:short) %(objectname) %(*objectname)')) {
        $tag, $object, $dereferenced = $line -split ' '
        $packageId, $version = $tag -split '/v', 2
        if (-not $versionsByPackage.ContainsKey($packageId)) { $versionsByPackage[$packageId] = @() }
        $versionsByPackage[$packageId] += $version
        $commitsByTag[$tag] = if ($dereferenced) { $dereferenced } else { $object }
    }

    $released = @(foreach ($package in $packages) {
        $versions = @($versionsByPackage[$package.PackageId] | Where-Object { $_ })
        if ($versions.Count -eq 0) { continue }
        $path = $package.Changelog
        $changelog = Read-ReleaseChangelog (Join-Path $script:CompzeRoot $path)
        $sections = @($changelog.Sections | Where-Object { $versions -contains $_.Version })
        if ($sections.Count -eq 0) { continue }
        $newestTag = "$($package.PackageId)/v$(@($versions | Sort-Object { [semver]$_ }) | Select-Object -Last 1)"
        [PSCustomObject]@{ Path = $path; PackageId = $package.PackageId; Sections = $sections; NewestTag = $newestTag; Commit = $commitsByTag[$newestTag] }
    })

    # The packages released together share the commit of their newest tags: one git process reads all their changelogs.
    $changed = @(foreach ($group in @($released | Group-Object Commit)) {
        $changelogsByPath = Read-CompzeFilesAtRevision -Revision $group.Name -Path @($group.Group | ForEach-Object Path)
        foreach ($package in $group.Group) {
            $taggedChangelog = ConvertFrom-ReleaseChangelogLines @($changelogsByPath[$package.Path]) "$($package.Path) at $($package.NewestTag)"
            foreach ($section in $package.Sections) {
                $releasedSection = @($taggedChangelog.Sections | Where-Object Version -eq $section.Version) | Select-Object -First 1
                $releasedEntries = if ($releasedSection) { @($releasedSection.Entries) } else { @(Get-ChangelogEntriesAtVersionTag $package.PackageId $package.Path $section.Version) }
                if ((@($section.Entries) -join "`n") -ceq ($releasedEntries -join "`n")) { continue }
                Format-ChangelogSectionChanges $package $section $releasedEntries
            }
        }
    })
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
