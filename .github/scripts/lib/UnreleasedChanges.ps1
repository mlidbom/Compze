# Unreleased changes: changes to what a package ships since the release of the version it is at: to its shipped files, and
# to its shipped dependencies. A release that doesn't release the package leaves them behind: consumers keep the released
# version, and a package released beside it that needs what changed fails against it. So C-Prepare-Release,
# C-SimulateRelease and the Create Releases workflow (Invoke-ReleaseChecks.ps1) refuse while a package has unreleased
# changes, unless the changes are acknowledged: recorded in AcknowledgedUnreleasedChanges.txt as shipping nothing a
# consumer sees, such as comments only, which C-Acknowledge-UnreleasedChanges does. C-Get-PackagesChangedSinceTheirRelease
# lists them by the same functions.
#
# A package's shipped files are those of its shipped folders, but for its CHANGELOG.md and the _docs and dev_docs folders,
# which its package doesn't ship. Its shipped folders are its project folder, src/<PackageId>, and the folder of each project
# that its project file references with all its assets private: such a project is no dependency of its package, as pack
# leaves it out of the nuspec, so what it builds is in the package itself, as the analyzers Compze.Teventive packs are. Its shipped dependencies are what its nuspec says it depends on, as
# MSBuild evaluates its project with the repository's build-wide files (ShippedDependencies.ps1): a version that
# CompzePackagesFromOtherRepositories.props sets changes no file of the package's own.
#
# The functions read the clone of the repository that this file is in. DevScripts dot-sources this file into an
# interactive PowerShell session, so nothing in it may call exit.

$RepositoryRoot = git -C $PSScriptRoot rev-parse --show-toplevel
$AcknowledgedUnreleasedChangesFile = '.github/scripts/AcknowledgedUnreleasedChanges.txt'

. "$PSScriptRoot/ShippedDependencies.ps1"

function GetPublishablePackagesUnderSrc {
    # Each packable project under src whose <Version> releases publish: its PackageId, its Version, its ProjectFolder,
    # src/<PackageId>, and its ShippedFolders (ShippedFoldersOf).
    foreach ($project in Get-ChildItem -Path (Join-Path $RepositoryRoot 'src') -Directory) {
        $projectFile = Join-Path $project.FullName "$($project.Name).csproj"
        if (-not (Test-Path -LiteralPath $projectFile)) { continue }
        $versionMatch = [regex]::Match([System.IO.File]::ReadAllText($projectFile), '<Version>([^<]+)</Version>')
        if (-not $versionMatch.Success) { continue }
        if ($versionMatch.Groups[1].Value -eq '0.0.0-not-published-to-nuget') { continue }
        $projectFolder = "src/$($project.Name)"
        [PSCustomObject]@{ PackageId = $project.Name; Version = $versionMatch.Groups[1].Value; ProjectFolder = $projectFolder; ShippedFolders = @(ShippedFoldersOf $projectFile $projectFolder) }
    }
}

function ShippedFoldersOf([string]$ProjectFile, [string]$ProjectFolder) {
    # The folders, paths from the repository root, whose files the package of $ProjectFile ships: its project folder, and the
    # folder of each project that its project file references with all its assets private, written as an attribute or as an
    # element. A path that MSBuild properties give is refused: which folder it names would take MSBuild's evaluation.
    $ProjectFolder
    foreach ($reference in ([xml][System.IO.File]::ReadAllText($ProjectFile)).SelectNodes('//ProjectReference')) {
        $privateAssets = if ($reference.HasAttribute('PrivateAssets')) { $reference.GetAttribute('PrivateAssets') } elseif ($reference['PrivateAssets']) { $reference['PrivateAssets'].InnerText } else { '' }
        if ($privateAssets.Trim() -ne 'all') { continue }
        $include = $reference.GetAttribute('Include')
        if ($include.Contains('$(')) { throw "Can't tell which folder's files the package of $ProjectFolder ships: its project file references privately $include, a path that MSBuild properties give." }
        $referencedProjectFile = [System.IO.Path]::GetFullPath((Join-Path (Split-Path -Parent $ProjectFile) $include.Replace('\', '/')))
        [System.IO.Path]::GetRelativePath($RepositoryRoot, (Split-Path -Parent $referencedProjectFile)).Replace('\', '/')
    }
}

function SelectShippedFiles($Package, [string[]]$Files) {
    # The files, paths from the repository root, that the package ships.
    return @($Files | Where-Object { $_ -ne "$($Package.ProjectFolder)/CHANGELOG.md" -and $_ -notmatch '(^|/)(_docs|dev_docs)/' })
}

function GetShippedFilesChangedSince($Package, [string]$Revision) {
    # The package's shipped files that differ between $Revision and HEAD.
    return SelectShippedFiles $Package @(git -C $RepositoryRoot -c core.quotePath=false diff --name-only $Revision HEAD -- @($Package.ShippedFolders))
}

function GetUnreleasedChangesOfEachPackage($ReleasedPackages) {
    # What each package ships that changed since its release. $ReleasedPackages: each with a Package, as
    # GetPublishablePackagesUnderSrc returns it, its ReleaseTag, and ChangedSince, the revision its unreleased changes count
    # from (GetUnreleasedChangesStart). A hashtable from the id of each package that has such changes to its ChangedFiles,
    # the paths of its shipped files that changed since ChangedSince, and its ChangedDependencies, each change to its shipped
    # dependencies since its release tag, as a line for a person to read. An acknowledgement covers changed files only: a
    # changed dependency changes what the package's consumers restore, which is never nothing a consumer sees.
    $releaseTagOfEachPackage = @{}
    foreach ($released in $ReleasedPackages) { $releaseTagOfEachPackage[$released.Package.PackageId] = $released.ReleaseTag }
    $dependencyChanges = GetShippedDependencyChangesSince $releaseTagOfEachPackage
    $changes = @{}
    foreach ($released in $ReleasedPackages) {
        $packageId = $released.Package.PackageId
        $changedFiles = @(GetShippedFilesChangedSince $released.Package $released.ChangedSince)
        $changedDependencies = @(if ($dependencyChanges.ContainsKey($packageId)) { $dependencyChanges[$packageId] | ForEach-Object { FormatShippedDependencyChange $_ } })
        if ($changedFiles.Count -eq 0 -and $changedDependencies.Count -eq 0) { continue }
        $changes[$packageId] = [PSCustomObject]@{ ChangedFiles = $changedFiles; ChangedDependencies = $changedDependencies }
    }
    return $changes
}

function GetUnreleasedChangesStart([string]$ReleaseTag, $Acknowledgement) {
    # The revision a package's unreleased changes count from: its release tag, or the commit its changes are acknowledged
    # up to when that commit comes after the tag. When the tag comes after it, the package was released since, and the
    # acknowledgement no longer counts.
    if (-not $Acknowledgement) { return $ReleaseTag }
    git -C $RepositoryRoot merge-base --is-ancestor $Acknowledgement.Commit HEAD 2>$null
    if ($LASTEXITCODE -ne 0) {
        throw "$AcknowledgedUnreleasedChangesFile acknowledges the changes to $($Acknowledgement.PackageId) up to the commit $($Acknowledgement.Commit), which isn't in HEAD's history. Acknowledge them again: C-Acknowledge-UnreleasedChanges $($Acknowledgement.PackageId) -Reason '<why>'."
    }
    git -C $RepositoryRoot merge-base --is-ancestor $ReleaseTag $Acknowledgement.Commit
    if ($LASTEXITCODE -eq 0) { return $Acknowledgement.Commit }
    return $ReleaseTag
}

function GetUnacknowledgedUnreleasedChanges([string[]]$PackagesBeingPrepared) {
    # The packages that the release would leave behind with unacknowledged changes: each package whose version has a
    # release tag, so that the release doesn't release it, and whose shipped files changed since the later of that tag and
    # the commit its changes are acknowledged up to, or whose shipped dependencies changed since the tag.
    # $PackagesBeingPrepared are released all the same: C-Prepare-Release is about to bump their versions. Each with its
    # PackageId, Version, ReleaseTag, ChangedSince (the tag or the commit), ChangedFiles and ChangedDependencies
    # (GetUnreleasedChangesOfEachPackage).
    $releaseTags = @(git -C $RepositoryRoot tag --list '*/v*')
    $acknowledgements = ReadUnreleasedChangeAcknowledgements
    $releasedPackages = @(foreach ($package in GetPublishablePackagesUnderSrc) {
        if ($PackagesBeingPrepared -contains $package.PackageId) { continue }
        $releaseTag = "$($package.PackageId)/v$($package.Version)"
        if ($releaseTags -notcontains $releaseTag) { continue }
        [PSCustomObject]@{ Package = $package; ReleaseTag = $releaseTag; ChangedSince = GetUnreleasedChangesStart $releaseTag $acknowledgements[$package.PackageId] }
    })
    $changes = GetUnreleasedChangesOfEachPackage $releasedPackages
    foreach ($released in $releasedPackages) {
        if (-not $changes.ContainsKey($released.Package.PackageId)) { continue }
        [PSCustomObject]@{
            PackageId           = $released.Package.PackageId
            Version             = $released.Package.Version
            ReleaseTag          = $released.ReleaseTag
            ChangedSince        = $released.ChangedSince
            ChangedFiles        = $changes[$released.Package.PackageId].ChangedFiles
            ChangedDependencies = $changes[$released.Package.PackageId].ChangedDependencies
        }
    }
}

function FormatUnreleasedChangesRefusal($UnreleasedChanges) {
    # Why the release is refused, naming each package with its changed files and dependencies, and the two ways out.
    $lines = @("What these packages ship changed since their release, and the release would leave them at their released version:")
    foreach ($change in $UnreleasedChanges) {
        $lines += "  $($change.PackageId) $($change.Version), released as $($change.ReleaseTag):"
        if ($change.ChangedFiles.Count -gt 0) {
            $since = if ($change.ChangedSince -eq $change.ReleaseTag) { 'the release' } else { "$($change.ChangedSince.Substring(0, 12)), up to which its changes are acknowledged" }
            $lines += "    files changed since $($since):"
            $lines += @($change.ChangedFiles | ForEach-Object { "      $_" })
        }
        if ($change.ChangedDependencies.Count -gt 0) {
            $lines += "    dependencies changed since the release:"
            $lines += @($change.ChangedDependencies | ForEach-Object { "      $_" })
        }
    }
    $lines += "For each package, either:"
    $lines += "  - release it: add an entry describing the change to its changelog, src/<PackageId>/CHANGELOG.md, and run C-Prepare-Release, which bumps its version. For a changed dependency, the entry names what the package now requires;"
    $lines += "  - or, when its changed files ship nothing a consumer sees, such as comments only, acknowledge them: C-Acknowledge-UnreleasedChanges <PackageId> -Reason '<why>'."
    $lines += "    That records it in $AcknowledgedUnreleasedChangesFile, to commit with the release. It doesn't cover changed dependencies: consumers restore what a package depends on, so only a release ships a change to it."
    return $lines -join "`n"
}

# ── The acknowledgements file ──

function ReadUnreleasedChangeAcknowledgements {
    # The acknowledgements in the file, by PackageId: each with its PackageId, Commit and Reason.
    $acknowledgements = @{}
    $lines = (ReadAcknowledgedUnreleasedChangesFile).Lines
    for ($index = 0; $index -lt $lines.Count; $index++) {
        if (IsAcknowledgementsFileCommentOrBlankLine $lines[$index]) { continue }
        $match = [regex]::Match($lines[$index], '^(\S+)\s+([0-9a-f]{40})\s+(\S.*)$')
        if (-not $match.Success) { throw "$AcknowledgedUnreleasedChangesFile, line $($index + 1), isn't '<PackageId> <full commit id> <reason>': $($lines[$index])" }
        $acknowledgements[$match.Groups[1].Value] = [PSCustomObject]@{ PackageId = $match.Groups[1].Value; Commit = $match.Groups[2].Value; Reason = $match.Groups[3].Value.Trim() }
    }
    return $acknowledgements
}

function AcknowledgeUnreleasedChanges([string[]]$PackageId, [string]$Reason) {
    # Records that the changes to these packages' shipped files, up to HEAD, ship nothing a consumer sees, for $Reason.
    if (-not $PackageId -or -not $Reason -or $Reason -match '[\r\n]') {
        throw "Acknowledging unreleased changes takes the packages and a reason, one line that says why their changes ship nothing a consumer sees."
    }
    $publishablePackageIds = @(GetPublishablePackagesUnderSrc | ForEach-Object { $_.PackageId })
    foreach ($id in $PackageId) {
        if ($publishablePackageIds -notcontains $id) { throw "Can't acknowledge unreleased changes to $($id): it isn't a package under src that releases publish." }
    }
    $head = git -C $RepositoryRoot rev-parse HEAD
    $acknowledgements = ReadUnreleasedChangeAcknowledgements
    foreach ($id in $PackageId) { $acknowledgements[$id] = [PSCustomObject]@{ PackageId = $id; Commit = $head; Reason = $Reason.Trim() } }
    WriteUnreleasedChangeAcknowledgements $acknowledgements
}

function RemoveUnreleasedChangeAcknowledgements([string[]]$PackageId) {
    # Removes the acknowledgements of packages whose release is being prepared: the release ships their changes.
    $acknowledgements = ReadUnreleasedChangeAcknowledgements
    $toRemove = @($PackageId | Where-Object { $acknowledgements.ContainsKey($_) })
    if ($toRemove.Count -eq 0) { return }
    foreach ($id in $toRemove) { $acknowledgements.Remove($id) }
    WriteUnreleasedChangeAcknowledgements $acknowledgements
}

function WriteUnreleasedChangeAcknowledgements($Acknowledgements) {
    # Writes the acknowledgements, sorted by PackageId, below the file's header, the lines above its first acknowledgement,
    # and says that the file must be committed with the release when it changed.
    $file = ReadAcknowledgedUnreleasedChangesFile
    $headerLineCount = 0
    while ($headerLineCount -lt $file.Lines.Count -and (IsAcknowledgementsFileCommentOrBlankLine $file.Lines[$headerLineCount])) { $headerLineCount++ }
    while ($headerLineCount -gt 0 -and -not $file.Lines[$headerLineCount - 1].Trim()) { $headerLineCount-- }
    $header = @($file.Lines | Select-Object -First $headerLineCount)
    $entries = @($Acknowledgements.Values | Sort-Object PackageId | ForEach-Object { "$($_.PackageId) $($_.Commit) $($_.Reason)" })
    $lines = $header + @(if ($entries.Count -gt 0) { '' }) + $entries
    $text = ($lines -join $file.LineEnding) + $file.LineEnding
    if ($text -eq $file.Text) { return }
    [System.IO.File]::WriteAllText($file.Path, $text, [System.Text.UTF8Encoding]::new($false))
    Write-Host "$AcknowledgedUnreleasedChangesFile changed: commit it with the release." -ForegroundColor Yellow
}

function ReadAcknowledgedUnreleasedChangesFile {
    # The file's text, its lines and its line ending, so that it is written back the way it was.
    $path = Join-Path $RepositoryRoot $AcknowledgedUnreleasedChangesFile
    $text = [System.IO.File]::ReadAllText($path, [System.Text.UTF8Encoding]::new($false))
    $lineEnding = if ($text.Contains("`r`n")) { "`r`n" } else { "`n" }
    return [PSCustomObject]@{ Path = $path; Text = $text; Lines = @($text.TrimEnd("`r", "`n") -split "`r?`n"); LineEnding = $lineEnding }
}

function IsAcknowledgementsFileCommentOrBlankLine([string]$Line) {
    return -not $Line.Trim() -or $Line.TrimStart().StartsWith('#')
}
