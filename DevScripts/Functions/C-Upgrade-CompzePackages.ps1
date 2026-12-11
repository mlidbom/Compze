# NOTE: Scripts that make changes should NOT log everything they do. They should only write output if something goes wrong.
function C-Upgrade-CompzePackages {
    <#
    .SYNOPSIS
    Upgrades every Compze package a repository uses to its newest version, and prints what changed in each

    .DESCRIPTION
    Run it in a repository that uses Compze, with Compze's DevScripts imported. Such a repository upgrades its Compze
    packages together, each to its newest version, which is safe by construction: every release, of Compze,
    Compze.Utilities and Compze.DbPool alike, checks its packages against the newest published version of every other
    Compze package, so whichever of two packages was released later checked the two together at their newest. NuGet
    refuses an inconsistent set (NU1107) or warns about it (NU1608), and the repository's build and tests are the final
    check.

    It:
    - Raises every Compze PackageVersion line, in every Directory.Packages.props of the repository, to the newest version
      published on the shared feed or nuget.org (.github/scripts/lib/PublicFeeds.ps1). The shared feed serves each
      release first. A line that names a version newer than every published one, as a trial build's is, stays as it is.
    - Replaces each retired package (RetiredNuGetPackageIds.txt) with the package that replaced it, following a
      successor that is retired too to its own record: in each Directory.Packages.props, its PackageVersion line becomes
      one for the successor, at its newest version, and in each sproj, its PackageReference one for the successor. Where
      the file names the successor already, the retired package's item goes. A retired package that no one package
      replaced stays as it is, and the command prints what its record says to use instead.
    - Restores the solution, when it has changed a file.

    It prints each package it raised, from the oldest version a line named to the newest, and the sections of its
    changelog in between, as released: read from the repository and the commit that built the newest version, which its
    package names. Those are what to read for anything that reaches the repository's users, such as a change to a
    serialized or wire format. Packages whose changelogs say the same, such as the DbPool family's, share one.

    It reads everything it needs before it changes a file, so a read that fails changes nothing.

    .PARAMETER Solution
    The solution to restore. Defaults to the only solution file in the current directory.

    .EXAMPLE
    C-Upgrade-CompzePackages
    #>
    [CmdletBinding()]
    param(
        [string]$Solution
    )

    # Stop at the first error, inherited by every function this calls: a failed read must never read as "no newer version".
    $ErrorActionPreference = 'Stop'

    . (Join-Path $script:CompzeRoot ".github/scripts/lib/Changelogs.ps1")
    . (Join-Path $script:CompzeRoot ".github/scripts/lib/PublicFeeds.ps1")
    . (Join-Path $script:CompzeRoot ".github/scripts/lib/PackageManifests.ps1")

    # The helpers come first: PowerShell knows a function only once its definition has run.

    function FindSolution {
        if ($Solution) { return (Resolve-Path -LiteralPath $Solution).Path }
        $solutionFiles = @(Get-ChildItem -LiteralPath (Get-Location).Path -File | Where-Object { $_.Extension -in '.slnx', '.sln' })
        if ($solutionFiles.Count -ne 1) {
            throw "C-Upgrade-CompzePackages: $(Get-Location) holds $($solutionFiles.Count) solution files, so name the one to restore with -Solution."
        }
        return $solutionFiles[0].FullName
    }

    function ReadRepositoryFiles([string]$NamePattern) {
        # The repository's files whose paths match the pattern, as git lists them: tracked, or untracked and not ignored, so
        # neither bin nor obj, nor a worktree nested in the repository. Each as Read-ReleaseTextFile reads it, with Name, its
        # path from the repository root, and NewText, its text as the upgrade changes it.
        $listing = git -c core.quotepath=off -C $repositoryRoot ls-files --cached --others --exclude-standard 2>&1
        if ($LASTEXITCODE -ne 0) { throw "C-Upgrade-CompzePackages: listing the files of the repository $repositoryRoot failed:`n$($listing -join "`n")" }
        foreach ($name in @($listing | Where-Object { $_ -match $NamePattern })) {
            $path = Join-Path $repositoryRoot $name
            # --cached lists a tracked file deleted from the working tree too.
            if (-not (Test-Path -LiteralPath $path -PathType Leaf)) { continue }
            $file = Read-ReleaseTextFile $path
            $file | Add-Member -NotePropertyName Name -NotePropertyValue $name
            $file | Add-Member -NotePropertyName NewText -NotePropertyValue $file.Text
            $file
        }
    }

    function ItemPattern([string]$ItemType) {
        # An item of the type, empty or with child elements, with the indentation before it and the line ending after it
        # when it is alone on its line, so that removing it removes its line.
        return "(?ms)(?<lineStart>^[ \t]*)?<$ItemType\b[^>]*?(?:/>|>.*?</$ItemType\s*>)(?<lineEnd>[ \t]*\n)?"
    }

    function GetAttribute([string]$Item, [string]$Name) {
        $attribute = [regex]::Match($Item, "\b$Name\s*=\s*([`"'])(?<value>.*?)\1")
        if ($attribute.Success) { return $attribute.Groups['value'].Value }
        return $null
    }

    function SetAttribute([string]$Item, [string]$Name, [string]$Value) {
        return [regex]::Replace($Item, "(?<before>\b$Name\s*=\s*(?<quote>[`"'])).*?(?<after>\k<quote>)", "`${before}$Value`${after}")
    }

    function GetItems($File, [string]$ItemType) {
        # The file's items of the type that name a Compze package: each with PackageId, and Version, as written.
        foreach ($match in [regex]::Matches($File.Text, (ItemPattern $ItemType))) {
            $packageId = GetAttribute $match.Value 'Include'
            if ($packageId -like 'Compze.*') { [PSCustomObject]@{ File = $File; PackageId = $packageId; Version = GetAttribute $match.Value 'Version' } }
        }
    }

    function ChangeItems($File, [string]$ItemType, [scriptblock]$Change) {
        # Each of the file's items of the type, as $Change gives it for the item: the item, changed or not, or $null to remove
        # it, with its line when it is alone on its line.
        $File.NewText = [regex]::Replace($File.NewText, (ItemPattern $ItemType), {
            param($match)
            $item = $match.Value.Substring($match.Groups['lineStart'].Length, $match.Value.Length - $match.Groups['lineStart'].Length - $match.Groups['lineEnd'].Length)
            $changed = & $Change $item
            if ($null -ne $changed) { return $match.Groups['lineStart'].Value + $changed + $match.Groups['lineEnd'].Value }
            if ($match.Groups['lineStart'].Success -and $match.Groups['lineEnd'].Success) { return '' }
            return $match.Groups['lineStart'].Value + $match.Groups['lineEnd'].Value
        })
    }

    function FindSuccessor([string]$RetiredPackageId) {
        # The record a retired package's successors end at: its own, or, while the package its record names is retired too,
        # that one's, as Compze.Internals.Serialization.Newtonsoft's ends at Compze.Serialization.Newtonsoft's, whose
        # successor is Compze.Serialization.SystemTextJson. Its SuccessorPackageId is $null when no one package replaced it,
        # and its ReplacedBy says what to use instead.
        $retirement = $retirements[$RetiredPackageId]
        $retiredOnTheWay = @($RetiredPackageId)
        while ($retirement.SuccessorPackageId -and $retirements.ContainsKey($retirement.SuccessorPackageId)) {
            if ($retiredOnTheWay -contains $retirement.SuccessorPackageId) {
                throw "C-Upgrade-CompzePackages: RetiredNuGetPackageIds.txt names successors in a circle: $($retiredOnTheWay -join ' -> ') -> $($retirement.SuccessorPackageId)."
            }
            $retiredOnTheWay += $retirement.SuccessorPackageId
            $retirement = $retirements[$retirement.SuccessorPackageId]
        }
        return $retirement
    }

    function NewestVersion([string]$PackageId) {
        $newest = $publishedVersions[$PackageId] | Select-Object -Last 1
        if (-not $newest) { throw "C-Upgrade-CompzePackages: neither the shared feed nor nuget.org has $PackageId." }
        return $newest
    }

    function TestIsVersion([string]$Text) {
        # Whether the text is a semantic version, as a changelog's "Unreleased" heading and an MSBuild property aren't.
        $version = $null
        return [System.Management.Automation.SemanticVersion]::TryParse($Text, [ref]$version)
    }

    function ReadFileOnGitHub([string]$RepositoryUrl, [string]$Commit, [string]$Path) {
        # The text of a file of a repository on GitHub, as a commit has it; $null when the commit has no such file. Read from
        # the server that stands in for GitHub when COMPZE_GITHUB_STAND_IN names one, as the release scripts' specifications
        # serve one.
        $gitHub = if ($env:COMPZE_GITHUB_STAND_IN) { $env:COMPZE_GITHUB_STAND_IN.TrimEnd('/') } else { 'https://github.com' }
        $uri = "$gitHub$(([uri]$RepositoryUrl).AbsolutePath.TrimEnd('/') -replace '\.git$', '')/raw/$Commit/$Path"
        if (-not $filesOnGitHub.ContainsKey($uri)) {
            $response = InvokeHttpRead -Uri $uri -SkipHttpErrorCheck -TimeoutSec 30
            if ($response.StatusCode -ne 200 -and $response.StatusCode -ne 404) { throw "C-Upgrade-CompzePackages: $uri answered $($response.StatusCode)." }
            $filesOnGitHub[$uri] = if ($response.StatusCode -eq 200) { $response.Content } else { $null }
        }
        return $filesOnGitHub[$uri]
    }

    function ReadChangelog([string]$PackageId, [string]$FromVersion, [string]$ToVersion) {
        # The sections of the package's changelogs after FromVersion up to ToVersion, newest first, as the commit that built
        # ToVersion has them, as text: its own, src/<PackageId>/CHANGELOG.md, and its repository's, CHANGELOG.md, which the
        # DbPool family keeps for its packages, beside each one's history from before it moved there.
        $manifest = ReadPublishedPackageManifest $PackageId $ToVersion
        if (-not $manifest.RepositoryUrl -or -not $manifest.RepositoryCommit) { return "Its package names no repository and commit that built it, so its changelog can't be read." }
        $sections = @(foreach ($path in @("src/$PackageId/CHANGELOG.md", 'CHANGELOG.md')) {
            $changelog = ReadFileOnGitHub $manifest.RepositoryUrl $manifest.RepositoryCommit $path
            if ($null -ne $changelog) { GetChangelogSections @($changelog -split '\r?\n') }
        })
        $sectionsInBetween = @($sections | Where-Object { (TestIsVersion $_.Version) -and [semver]$_.Version -gt [semver]$FromVersion -and [semver]$_.Version -le [semver]$ToVersion } |
                               Group-Object Version | ForEach-Object { $_.Group[0] } | Sort-Object { [semver]$_.Version } -Descending)
        if ($sectionsInBetween.Count -eq 0) { return "Its changelog has no section after $FromVersion, as released from $($manifest.RepositoryUrl)." }
        return (@(foreach ($section in $sectionsInBetween) {
            "## $($section.Version)"
            ""
            if ($section.Content) { $section.Content } else { "(no entry)" }
            ""
        }) -join "`n").TrimEnd()
    }

    function WriteTable($Rows) {
        # Rows of columns, each column as wide as its widest cell, indented.
        $widths = @(for ($column = 0; $column -lt $Rows[0].Count; $column++) { ($Rows | ForEach-Object { "$($_[$column])".Length } | Measure-Object -Maximum).Maximum })
        foreach ($row in $Rows) { "  " + (@(for ($column = 0; $column -lt $row.Count; $column++) { "$($row[$column])".PadRight($widths[$column]) }) -join "  ").TrimEnd() }
    }

    $solutionPath = FindSolution
    $repositoryRoot = git -C (Split-Path -Parent $solutionPath) rev-parse --show-toplevel 2>&1
    if ($LASTEXITCODE -ne 0) { throw "C-Upgrade-CompzePackages: finding the git repository that holds $solutionPath failed:`n$repositoryRoot" }
    $packagesPropsFiles = @(ReadRepositoryFiles '(^|/)Directory\.Packages\.props$')
    $sprojs = @(ReadRepositoryFiles '\.\w*proj$')
    $packageVersionLines = @($packagesPropsFiles | ForEach-Object { GetItems $_ 'PackageVersion' })
    foreach ($line in $packageVersionLines | Where-Object { -not (TestIsVersion $_.Version) }) {
        throw "C-Upgrade-CompzePackages: the PackageVersion line of $($line.PackageId) in $($line.File.Name) names '$($line.Version)', which is no version to raise."
    }

    $retirements = @{}
    foreach ($retirement in Get-RetiredNuGetPackageIds) { $retirements[$retirement.PackageId] = $retirement }
    $usedPackageIds = @(@($packageVersionLines | ForEach-Object PackageId) + @($sprojs | ForEach-Object { GetItems $_ 'PackageReference' } | ForEach-Object PackageId) | Sort-Object -Unique)
    $retiredPackageIds = @($usedPackageIds | Where-Object { $retirements.ContainsKey($_) })
    $successors = @{}
    foreach ($retiredPackageId in $retiredPackageIds) { $successors[$retiredPackageId] = (FindSuccessor $retiredPackageId).SuccessorPackageId }
    $packageIdsToRaise = @(@($packageVersionLines | ForEach-Object PackageId | Where-Object { $retiredPackageIds -notcontains $_ }) + @($successors.Values | Where-Object { $_ }) | Sort-Object -Unique)
    $publishedVersions = GetPublishedVersionsMap $packageIdsToRaise

    $raised = @(foreach ($packageId in $packageIdsToRaise) {
        $olderVersions = @($packageVersionLines | Where-Object { $_.PackageId -eq $packageId -and [semver]$_.Version -lt [semver](NewestVersion $packageId) } | ForEach-Object Version)
        if ($olderVersions.Count -gt 0) {
            $fromVersion = $olderVersions | Sort-Object { [semver]$_ } | Select-Object -First 1
            [PSCustomObject]@{ PackageId = $packageId; FromVersion = $fromVersion; ToVersion = NewestVersion $packageId }
        }
    })
    $filesOnGitHub = @{}
    foreach ($upgrade in $raised) { $upgrade | Add-Member -NotePropertyName Changelog -NotePropertyValue (ReadChangelog $upgrade.PackageId $upgrade.FromVersion $upgrade.ToVersion) }

    foreach ($file in $packagesPropsFiles) {
        $packageIdsNamed = @(GetItems $file 'PackageVersion' | ForEach-Object PackageId)
        ChangeItems $file 'PackageVersion' {
            param($item)
            $packageId = GetAttribute $item 'Include'
            if ($packageId -notlike 'Compze.*') { return $item }
            if ($successors.ContainsKey($packageId)) {
                $successorId = $successors[$packageId]
                if (-not $successorId) { return $item }
                if ($packageIdsNamed -contains $successorId) { return $null }
                return SetAttribute (SetAttribute $item 'Include' $successorId) 'Version' (NewestVersion $successorId)
            }
            if ([semver](GetAttribute $item 'Version') -lt [semver](NewestVersion $packageId)) { return SetAttribute $item 'Version' (NewestVersion $packageId) }
            return $item
        }
    }
    foreach ($sproj in $sprojs) {
        $packageIdsReferenced = @(GetItems $sproj 'PackageReference' | ForEach-Object PackageId)
        ChangeItems $sproj 'PackageReference' {
            param($item)
            $successorId = $successors[(GetAttribute $item 'Include')]
            if (-not $successorId) { return $item }
            if ($packageIdsReferenced -contains $successorId) { return $null }
            return SetAttribute $item 'Include' $successorId
        }
    }
    $changedFiles = @(@($packagesPropsFiles) + @($sprojs) | Where-Object { $_.NewText -ne $_.Text })
    foreach ($file in $changedFiles) { Write-ReleaseTextFile $file @($file.NewText -split "`n") }

    if ($raised.Count -gt 0) {
        "Raised to their newest versions:"
        WriteTable @($raised | ForEach-Object { , @($_.PackageId, $_.FromVersion, '->', $_.ToVersion) })
    }
    $replaced = @($retiredPackageIds | Where-Object { $successors[$_] })
    if ($replaced.Count -gt 0) {
        "Replaced, as retired:"
        WriteTable @($replaced | ForEach-Object { , @($_, '->', $successors[$_], (NewestVersion $successors[$_])) })
    }
    $notReplaced = @($retiredPackageIds | Where-Object { -not $successors[$_] })
    if ($notReplaced.Count -gt 0) {
        "Retired, and no one package replaced them, so they stay as they are: replace each as its record in RetiredNuGetPackageIds.txt says."
        foreach ($packageId in $notReplaced) { "  ${packageId}: $((FindSuccessor $packageId).ReplacedBy)" }
    }
    $newerThanPublished = @($packageVersionLines | Where-Object { $retiredPackageIds -notcontains $_.PackageId -and [semver]$_.Version -gt [semver](NewestVersion $_.PackageId) })
    if ($newerThanPublished.Count -gt 0) {
        "Newer than every published version, so they stay as they are:"
        WriteTable @($newerThanPublished | ForEach-Object { , @($_.PackageId, $_.Version, "in $($_.File.Name)") })
    }
    if ($changedFiles.Count -eq 0) {
        "Every Compze package is at its newest version."
        return
    }
    # Group-Object orders the groups by their keys, so they are put back in the order of the packages' ids.
    foreach ($sameChangelog in @($raised | Group-Object { "$($_.FromVersion) -> $($_.ToVersion)`n$($_.Changelog)" } | Sort-Object { $_.Group[0].PackageId })) {
        $upgrade = $sameChangelog.Group[0]
        ""
        "== $(@($sameChangelog.Group.PackageId) -join ', ') $($upgrade.FromVersion) -> $($upgrade.ToVersion) =="
        ""
        $upgrade.Changelog
    }

    ""
    dotnet restore $solutionPath --verbosity quiet --nologo
    if ($LASTEXITCODE -ne 0) { throw "C-Upgrade-CompzePackages: the restore of $(Split-Path -Leaf $solutionPath) failed, after the upgrade above. Its errors are above." }
}
