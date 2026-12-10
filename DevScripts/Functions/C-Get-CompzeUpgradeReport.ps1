# NOTE: Scripts that make changes should NOT log everything they do. They should only write output if something goes wrong.
function C-Get-CompzeUpgradeReport {
    <#
    .SYNOPSIS
    Reports, for a solution that uses Compze, which of its Compze package references have newer versions, what each upgrade changes, brings along and leaves behind, and where its projects run different versions of a package

    .DESCRIPTION
    Run it in a repository that uses Compze, before upgrading its Compze packages. It restores the solution and reads
    each project's restore graph (Read-SolutionRestoreGraphs), and reads every Directory.Packages.props and sproj of the
    repository (Read-RepositoryPackageVersionFiles). Then it reports:
    - Each Compze package the solution uses, at the versions it references directly (or, for a package it gets only
      through other packages, the versions it resolves), and the newest version on nuget.org, the shared release feed,
      or this machine's pending-release feed. (shared feed) identifies a release available to CI before nuget.org
      lists it. (pending) identifies a local-only trial or migration build.
    - Whether the public feeds have every version the solution names or resolves, naming each one CI cannot restore.
    - How the solution sets its versions: with central package management, and with transitive pinning or without it.
      Without pinning, a project that gets a package only through other packages gets the lowest version they allow, not
      the one its Directory.Packages.props names, so the report recommends turning it on, and names the Compze packages no
      PackageVersion line covers. Where its projects take their versions from several Directory.Packages.props, as
      Deskmancer's MachineLoad has one of its own, which projects take them from each.
    - The packages its projects resolve at different versions: for each older version, the chain that holds it there,
      as dotnet nuget why shows one, how to raise it, and whether a release has checked the package that holds it,
      which was built against the older version, beside the newer one, judged as for the packages an upgrade leaves
      behind (below), so the report says the same of a pair wherever it shows it.
    - For each retired package the solution uses (RetiredNuGetPackageIds.txt), what to replace it with, instead of an
      upgrade: the package that replaced it, at its newest version, and whether that version pairs with the newest
      versions of the packages it requires exactly; where the solution names the retired package, and the packages that
      bring it in; and what the replacement's changelog says about the retired package, which is how to move from it. Or,
      for a retired package no one package replaced, what its record says to use instead.
    - For each package the solution names a version for (references directly, or pins in Directory.Packages.props), not
      retired, and that has a newer version: the PackageVersion line to raise in each Directory.Packages.props that names
      it, with the version each names, the oldest of which the upgrade starts from; the other Compze packages the upgrade
      brings along, calling out a patch that brings a minor version, the references to raise with it, and the changelog
      sections in between as released. A Compze
      package requires an exact version of each Compze package whose internals it uses, so it brings that one along at
      exactly its version, and the report names any the solution has newer versions of: NuGet warns about such a pairing
      (NU1608), or refuses it (NU1107).
    - For each such upgrade, also the Compze packages of the solution it leaves behind: those that depend on a package it
      raises, the upgraded one or one it brings along, and stay at a version built against an older version of it. For
      each, whether it may use that package's internals (an InternalsVisibleTo grant in that package's project); whether
      a release checked it beside the new version: Compze's, as the post-release binding check checks the newest version
      of each package in the release against the newest published version of every other package, on nuget.org or the
      shared feed; or the release of either of the two versions, in the repository it was released from, as DbPool's
      checks its family together, or as Compze.Utilities' checks its family beside the newest published version of every
      other package and records the versions it checked in its GitHub release; and the version of it that the release of
      the upgrade's version had, or
      checked, to upgrade it to as well. One that may use
      internals and no release checked is marked UNCHECKED, ON
      INTERNALS: that is what fails at run time. One whose version requires an exact version of what the upgrade raises,
      as Compze's packages released since they require exact versions do, says itself that it uses those internals: it is
      marked REQUIRES EXACT VERSIONS, and NuGet warns about it or refuses it. Read at the commit the upgrade's package
      records as its build, or, for an older release that records none, at its release tag.
    - The Compze versions named outside the solution: in each Directory.Packages.props of the repository that none of
      its projects takes its versions from, and each sproj it doesn't contain, which neither its restore nor its build
      reads, with the newest version of each. What git ignores, such as bin and obj, is left out, and so is a worktree
      nested in the repository.

    It reads each upgrade's changelogs and projects in the repository that released the version, its release repository
    (Get-CompzeReleaseRepositories), which the version's package names: this Compze checkout for the packages Compze
    releases, and a clone of its own repository, in the temporary folder, for a package released from there,
    such as the DbPool family. It fetches each first, to have the latest release tags.

    What an upgrade breaks in the solution's code is not in the report: upgrade, and the build names it, once every
    project builds against the version it runs with, which transitive pinning makes sure of.

    .PARAMETER Solution
    The solution to report on. Defaults to the only solution file in the current directory.

    .EXAMPLE
    C-Get-CompzeUpgradeReport
    #>
    [CmdletBinding()]
    param(
        [string]$Solution
    )

    # Stop at the first error, inherited by every function this calls: a failed lookup must never read as "no newer
    # version" or "no changes".
    $ErrorActionPreference = 'Stop'

    . (Join-Path $script:CompzeRoot ".github/scripts/lib/Changelogs.ps1")
    . (Join-Path $script:CompzeRoot ".github/scripts/lib/DependencyFloors.ps1")
    . (Join-Path $script:CompzeRoot ".github/scripts/lib/PublicFeeds.ps1")

    # The helpers come first: PowerShell knows a function only once its definition has run.

    function FindSolution {
        if ($Solution) { return (Resolve-Path -LiteralPath $Solution).Path }
        $solutionFiles = @(Get-ChildItem -LiteralPath (Get-Location).Path -File | Where-Object { $_.Extension -in '.slnx', '.sln' })
        if ($solutionFiles.Count -ne 1) {
            throw "C-Get-CompzeUpgradeReport: $(Get-Location) holds $($solutionFiles.Count) solution files, so name the one to report on with -Solution."
        }
        return $solutionFiles[0].FullName
    }

    function SortVersions($Versions) {
        # Distinct, oldest first. Like any PowerShell function, it returns one version as a bare string, which indexes
        # by character: call it inside @().
        return @($Versions | Sort-Object -Unique | Sort-Object { [semver]$_ })
    }

    function GetCompzePackagesUsed {
        # For each Compze package any project resolves: its uses (one per project), the versions resolved, and the
        # versions the solution names for it: those it references directly, and under transitive pinning the versions its
        # PackageVersion lines name, since each sets the version wherever its projects get the package.
        $packageIds = @($graphs | ForEach-Object { $_.Packages.Keys } | Where-Object { $_ -like 'Compze.*' } | Sort-Object -Unique)
        foreach ($packageId in $packageIds) {
            $uses = @(foreach ($graph in $graphs) {
                if ($graph.Packages.ContainsKey($packageId)) {
                    [PSCustomObject]@{ Graph = $graph; Version = $graph.Packages[$packageId].Version; IsDirectReference = $graph.DirectPackageReferences.ContainsKey($packageId) }
                }
            })
            $isPinned = TestIsPinned $packageId
            $namedVersions = @(SortVersions @(if ($isPinned) { GetPins $packageId | ForEach-Object { $_.Version } } else { $uses | Where-Object IsDirectReference | ForEach-Object { $_.Version } }))
            [PSCustomObject]@{
                PackageId            = $packageId
                Uses                 = $uses
                ResolvedVersions     = @(SortVersions @($uses | ForEach-Object { $_.Version }))
                NamedVersions        = $namedVersions
                IsNamedBySolution    = $namedVersions.Count -gt 0
                IsPinned             = $isPinned
                IsReferencedDirectly = @($uses | Where-Object IsDirectReference).Count -gt 0
            }
        }
    }

    function FindNewestRelease([string]$PackageId) {
        $newestPublished = $publishedVersions[$PackageId] | Select-Object -Last 1
        $newestPending = @($pendingReleaseFeedPackages | Where-Object { $_.PackageId -eq $PackageId } | Sort-Object { [semver]$_.Version }) | Select-Object -Last 1
        if ($newestPending -and (-not $newestPublished -or [semver]$newestPending.Version -gt [semver]$newestPublished)) {
            return [PSCustomObject]@{ Version = $newestPending.Version; IsPending = $true }
        }
        if (-not $newestPublished) { return $null }
        return [PSCustomObject]@{ Version = $newestPublished; IsPending = $false }
    }

    function FindNewestReleaseOfAnyPackage([string]$PackageId) {
        # FindNewestRelease, for a package the solution may not use, whose published versions the report reads first.
        if (-not $publishedVersions.ContainsKey($PackageId)) {
            $onNuGetOrg = GetNuGetOrgRestorableVersionsMap @($PackageId)
            $versionsOnNuGetOrg[$PackageId] = $onNuGetOrg[$PackageId]
            $publishedVersions[$PackageId] = (MergePublishedVersions @($PackageId) $versionsOnSharedFeed $onNuGetOrg)[$PackageId]
        }
        return FindNewestRelease $PackageId
    }

    function TestIsNewestRelease([string]$PackageId, [string]$Version) {
        $newestRelease = $newestReleases[$PackageId]
        return [bool]$newestRelease -and [semver]$newestRelease.Version -eq [semver]$Version
    }

    function TestIsCheckedByEveryRelease([string]$PackageId, [string]$Version) {
        # Whether every Compze release checks the version against the newest version of every other Compze package, as
        # its post-release binding check does with the packages Compze builds: the newest version of a package that this
        # Compze checkout has a project for. Every release has since 2026-11-12.
        return (TestIsNewestRelease $PackageId $Version) -and (TestCompzeBuilds $PackageId)
    }

    function TestCompzeBuilds([string]$PackageId) {
        # Whether this Compze checkout has a project for the package, as every package Compze still publishes has.
        return Test-Path -LiteralPath (Join-Path $script:CompzeRoot "src/$PackageId/$PackageId.csproj")
    }

    function DescribeWhyEveryReleaseDoesNotCheck([string]$PackageId, [string]$Version) {
        # Why Compze's releases don't check the version beside the newest of every other package, as a sentence.
        if (-not (TestIsNewestRelease $PackageId $Version)) { return "$PackageId $Version isn't its package's newest version." }
        $otherReleaseRepository = $releaseRepositories | Where-Object { $_.PackageIds -contains $PackageId } | Select-Object -First 1
        if ($otherReleaseRepository) { return "$PackageId is released from $($otherReleaseRepository.Url)." }
        $retirement = FindRetirement $PackageId
        return "Compze no longer builds $PackageId$(if ($retirement) { ", which $($retirement.ReplacedBy) replaced" })."
    }

    function NewPackageVersion([string]$PackageId, [string]$Version) {
        return [PSCustomObject]@{ PackageId = $PackageId; Version = $Version }
    }

    function DescribeReleaseThatCheckedThePair($PackageVersion, $OtherPackageVersion) {
        # Which release checked two package versions beside each other, as a sentence: Compze's releases, when both are the
        # newest versions of packages Compze builds (TestIsCheckedByEveryRelease); else the release of either version, when
        # it checked the other at that version (FindVersionTheReleaseChecked). $null when no release the report can read
        # checked them. The left-behind packages of an upgrade and the packages resolved at different versions are judged
        # by this one function, so the report says the same of a pair wherever it shows it.
        if ((TestIsCheckedByEveryRelease $PackageVersion.PackageId $PackageVersion.Version) -and (TestIsCheckedByEveryRelease $OtherPackageVersion.PackageId $OtherPackageVersion.Version)) {
            return "Compze's releases checked that pair: each checks the newest version of every package Compze builds against the newest of every other, and both are."
        }
        if (TestReleaseCheckedTheOther $PackageVersion $OtherPackageVersion) { return "The release of $($PackageVersion.PackageId) $($PackageVersion.Version) checked that pair." }
        if (TestReleaseCheckedTheOther $OtherPackageVersion $PackageVersion) { return "The release of $($OtherPackageVersion.PackageId) $($OtherPackageVersion.Version) checked that pair." }
        return $null
    }

    function TestReleaseCheckedTheOther($PackageVersion, $OtherPackageVersion) {
        $versionChecked = FindVersionTheReleaseChecked $PackageVersion.PackageId $PackageVersion.Version $OtherPackageVersion.PackageId
        return [bool]$versionChecked -and [semver]$versionChecked -eq [semver]$OtherPackageVersion.Version
    }

    function DescribeWhyNoReleaseCheckedThePair($PackageVersion, $OtherPackageVersion) {
        # Why no release checked two package versions beside each other, a sentence for each reason: what keeps Compze's
        # releases from checking them, and the version of the other package that the release of each checked, where the
        # report can tell.
        $whyCompzesReleasesDoNot = @(foreach ($pairedVersion in @($PackageVersion, $OtherPackageVersion)) {
            if (-not (TestIsCheckedByEveryRelease $pairedVersion.PackageId $pairedVersion.Version)) { DescribeWhyEveryReleaseDoesNotCheck $pairedVersion.PackageId $pairedVersion.Version }
        })
        if ($whyCompzesReleasesDoNot.Count -gt 0) {
            "Compze's releases check only the newest version of each package Compze builds, beside the newest of every other."
            $whyCompzesReleasesDoNot
        }
        foreach ($ordered in @([PSCustomObject]@{ Released = $PackageVersion; Other = $OtherPackageVersion }, [PSCustomObject]@{ Released = $OtherPackageVersion; Other = $PackageVersion })) {
            $versionChecked = FindVersionTheReleaseChecked $ordered.Released.PackageId $ordered.Released.Version $ordered.Other.PackageId
            if ($versionChecked) { "The release of $($ordered.Released.PackageId) $($ordered.Released.Version) checked $($ordered.Other.PackageId) at $(FormatVersions $ordered.Other.PackageId @($versionChecked))." }
        }
    }

    function FindVersionTheReleaseChecked([string]$PackageId, [string]$Version, [string]$OtherPackageId) {
        # The version of another Compze package that the release of a published version checked it beside: the one its
        # GitHub release records (FindVersionTheBindingCheckChecked), for a release repository whose releases record them;
        # else, for a release that checked the packages against each other (TestCheckedThePackagesAgainstEachOther), the
        # version of the other package its build revision had, as Compze's binding check checks each package of a release
        # beside the newest of every other, which is the version its project has. $null when the report can't tell, as for
        # a version only the pending-release feed has, which no release checked.
        if ($publishedVersions[$PackageId] -notcontains $Version) { return $null }
        $manifest = ReadReleaseManifest $PackageId $Version
        $repository = FindReleaseRepository $manifest
        if ($repository.BindingCheckedVersionsAsset) { return FindVersionTheBindingCheckChecked $PackageId $Version $OtherPackageId }
        $release = ReadRelease $PackageId $Version $manifest
        if (-not $release.BuildRevision -or -not (TestCheckedThePackagesAgainstEachOther $repository $release.BuildRevision)) { return $null }
        $otherProject = ReadProjectAtRevision $repository $OtherPackageId $release.BuildRevision
        if ($otherProject) { return $otherProject.Version }
        return $null
    }

    function FindRetirement([string]$PackageId) {
        # The record of the package's retirement, with ReplacedBy; $null for a package Compze still publishes.
        return $retiredPackages | Where-Object { $_.PackageId -eq $PackageId } | Select-Object -First 1
    }

    function FindSuccessor([string]$RetiredPackageId) {
        # What replaced a retired package in the end: its record's successor, and while that one is retired too, that
        # one's, as Compze.Internals.Serialization.Newtonsoft's ends at Compze.Serialization.SystemTextJson. An object with
        # PackageId, the package that replaced it ($null when the records end with no one successor); RetiredPackageIds,
        # the retired packages on the way, it first; and Retirement, the record they end at, whose ReplacedBy says what
        # to use instead when no one package does.
        $retiredPackageIds = @($RetiredPackageId)
        $retirement = FindRetirement $RetiredPackageId
        while ($retirement.SuccessorPackageId -and ($successorsRetirement = FindRetirement $retirement.SuccessorPackageId)) {
            if ($retiredPackageIds -contains $retirement.SuccessorPackageId) {
                throw "C-Get-CompzeUpgradeReport: RetiredNuGetPackageIds.txt names successors in a circle: $($retiredPackageIds -join ' -> ') -> $($retirement.SuccessorPackageId)."
            }
            $retiredPackageIds += $retirement.SuccessorPackageId
            $retirement = $successorsRetirement
        }
        return [PSCustomObject]@{ PackageId = $retirement.SuccessorPackageId; RetiredPackageIds = $retiredPackageIds; Retirement = $retirement }
    }

    function TestIsOnlyInThePendingReleaseFeed([string]$PackageId, [string]$Version) {
        return ($publishedVersions[$PackageId] -notcontains $Version) -and
               @($pendingReleaseFeedPackages | Where-Object { $_.PackageId -eq $PackageId -and $_.Version -eq $Version }).Count -gt 0
    }

    function FormatVersions([string]$PackageId, $Versions) {
        return (@(foreach ($version in $Versions) {
            if ($versionsOnNuGetOrg[$PackageId] -contains $version) { $version }
            elseif ($versionsOnSharedFeed[$PackageId] -contains $version) { "$version (shared feed)" }
            elseif (TestIsOnlyInThePendingReleaseFeed $PackageId $version) { "$version (pending)" }
            else { $version }
        })) -join ', '
    }

    function FormatVersionsTheSolutionHas($UsedPackage) {
        # The versions the solution names for the package, or, for one it names none for, those it resolves.
        $versions = if ($UsedPackage.IsNamedBySolution) { $UsedPackage.NamedVersions } else { $UsedPackage.ResolvedVersions }
        return FormatVersions $UsedPackage.PackageId $versions
    }

    function GetVersionsMissingFromPublicFeeds {
        foreach ($usedPackage in $usedPackages) {
            foreach ($version in @(SortVersions @(@($usedPackage.NamedVersions) + @($usedPackage.ResolvedVersions)))) {
                if ($publishedVersions[$usedPackage.PackageId] -notcontains $version) {
                    [PSCustomObject]@{ PackageId = $usedPackage.PackageId; Version = $version }
                }
            }
        }
    }

    function GetPins([string]$PackageId) {
        # The PackageVersion lines that name a version of the package for the solution's projects, which take their
        # versions from central package management: one for each Directory.Packages.props that has one, as an object with
        # PackagesProps, the file (FindPackagesPropsPinning); Version, the version it names, as the restore read it; and
        # Graphs, the projects that take that version from it. Ordered by the file's name. A solution's projects may take
        # their versions from several files, as Deskmancer's MachineLoad has one of its own: each names its own version.
        if (-not $pinsByPackageId.ContainsKey($PackageId)) {
            $pinningGraphs = @($graphs | Where-Object { $_.UsesCentralPackageManagement -and $_.CentralPackageVersions.ContainsKey($PackageId) })
            $pinsByPackageId[$PackageId] = @($pinningGraphs | Group-Object { (FindPackagesPropsPinning $_ $PackageId).Name } | Sort-Object Name | ForEach-Object {
                [PSCustomObject]@{ PackagesProps = FindPackagesPropsPinning $_.Group[0] $PackageId; Version = $_.Group[0].CentralPackageVersions[$PackageId]; Graphs = $_.Group }
            })
        }
        return $pinsByPackageId[$PackageId]
    }

    function FormatPackageVersionLines($Pins) {
        # As "its PackageVersion lines in Directory.Packages.props (0.26.0-alpha) and MachineLoad/Directory.Packages.props (0.25.0-alpha)".
        $lines = if (@($Pins).Count -gt 1) { "lines" } else { "line" }
        return "its PackageVersion $lines in $(JoinWithAnd @($Pins | ForEach-Object { "$($_.PackagesProps.Name) ($($_.Version))" }))"
    }

    function FindPackagesPropsPinning($Graph, [string]$PackageId) {
        # The Directory.Packages.props whose PackageVersion line names the version of a package for a project that takes
        # its versions from central package management: the one it takes them from (FindPackagesPropsOf), or, where that
        # one has no line for the package, the nearest above it that has, as a file it imports.
        $packagesProps = FindPackagesPropsOf $Graph
        for ($candidate = $packagesProps; $candidate; $candidate = FindNearestPackagesProps (Split-Path -Parent (Split-Path -Parent $candidate.Path))) {
            if ($candidate.PackageVersions.ContainsKey($PackageId)) { return $candidate }
        }
        return $packagesProps
    }

    function FindPackagesPropsOf($Graph) {
        # The Directory.Packages.props a project that manages its versions centrally takes them from: the nearest in its
        # folder or above, as MSBuild finds it.
        $packagesProps = FindNearestPackagesProps (Split-Path -Parent $Graph.ProjectPath)
        if (-not $packagesProps) { throw "C-Get-CompzeUpgradeReport: $($Graph.ProjectName) manages its package versions centrally, but the repository has no Directory.Packages.props in its folder or above." }
        return $packagesProps
    }

    function FindNearestPackagesProps([string]$Folder) {
        # The repository's Directory.Packages.props in the folder or the nearest folder above it; $null when there is none.
        for ($current = $Folder; $current; $current = Split-Path -Parent $current) {
            $packagesProps = $repositoryFiles.PackagesProps | Where-Object { (Split-Path -Parent $_.Path) -eq $current } | Select-Object -First 1
            if ($packagesProps) { return $packagesProps }
        }
        return $null
    }

    function GetPackagesPropsInUse {
        # Each Directory.Packages.props that projects of the solution take their versions from, as an object with
        # PackagesProps and Graphs, the projects, ordered by the file's name.
        return @($graphs | Where-Object UsesCentralPackageManagement | Group-Object { (FindPackagesPropsOf $_).Name } | Sort-Object Name | ForEach-Object {
            [PSCustomObject]@{ PackagesProps = FindPackagesPropsOf $_.Group[0]; Graphs = $_.Group }
        })
    }

    function TestIsPinned([string]$PackageId) {
        # Whether the package's PackageVersion lines set its version wherever the solution gets it, as under transitive
        # pinning they do.
        return $usesTransitivePinningEverywhere -and @(GetPins $PackageId).Count -gt 0
    }

    function TestIsPinnedIn($Graph, [string]$PackageId) {
        # Whether a PackageVersion line sets the package's version in the project wherever it gets it, as under transitive
        # pinning it does.
        return $Graph.UsesTransitivePinning -and $Graph.CentralPackageVersions.ContainsKey($PackageId)
    }

    function TestIsSetByItsPackageVersionLine($Graph, [string]$PackageId) {
        # Whether the version the project resolves of the package is the one a PackageVersion line names for it: under
        # transitive pinning, or for a package it references directly without a VersionOverride.
        return $Graph.UsesCentralPackageManagement -and $Graph.CentralPackageVersions.ContainsKey($PackageId) -and
               ($Graph.UsesTransitivePinning -or $Graph.DirectPackageReferences.ContainsKey($PackageId)) -and
               $Graph.CentralPackageVersions[$PackageId] -eq $Graph.Packages[$PackageId].Version
    }

    function FormatProjectNames($Graphs) {
        return (@($Graphs | ForEach-Object { $_.ProjectName } | Sort-Object -Unique)) -join ', '
    }

    function WriteOverview {
        $idWidth = ($usedPackages | ForEach-Object { $_.PackageId.Length } | Measure-Object -Maximum).Maximum
        $versionTexts = @{}
        foreach ($usedPackage in $usedPackages) { $versionTexts[$usedPackage.PackageId] = FormatVersionsTheSolutionHas $usedPackage }
        $versionWidth = ($versionTexts.Values | ForEach-Object { $_.Length } | Measure-Object -Maximum).Maximum

        "The Compze packages $(Split-Path -Leaf $solutionPath) uses, as restored just now, and their newest versions:"
        ""
        foreach ($usedPackage in $usedPackages) {
            $newestRelease = $newestReleases[$usedPackage.PackageId]
            $successor = if (FindRetirement $usedPackage.PackageId) { FindSuccessor $usedPackage.PackageId } else { $null }
            $status = if ($successor -and $successor.PackageId) { "retired: replace it with $($successor.PackageId), see below" }
                      elseif ($successor) { "retired, with no one successor, see below" }
                      elseif (-not $newestRelease) { "absent from the public feeds and this machine's pending-release feed" }
                      elseif ($upgradedPackageIds -contains $usedPackage.PackageId) { "-> $(FormatVersions $usedPackage.PackageId $newestRelease.Version)" }
                      elseif ([semver]$newestRelease.Version -gt [semver]$usedPackage.ResolvedVersions[-1]) { "$(FormatVersions $usedPackage.PackageId $newestRelease.Version) is out" }
                      else { "newest" }
            $reference = if ($usedPackage.IsReferencedDirectly) { "referenced directly" }
                         elseif ($usedPackage.IsPinned) { "pinned in $(JoinWithAnd @(GetPins $usedPackage.PackageId | ForEach-Object { $_.PackagesProps.Name }))" }
                         else { "only through other packages" }
            $differentVersions = if ($usedPackage.ResolvedVersions.Count -gt 1) { "; projects resolve different versions, see below" } else { "" }
            "  {0}  {1}  {2}; {3}{4}" -f $usedPackage.PackageId.PadRight($idWidth), $versionTexts[$usedPackage.PackageId].PadRight($versionWidth), $status, $reference, $differentVersions
        }
        if ($restore.ProjectsWithoutRestoreOutput.Count -gt 0) {
            ""
            "These projects of the solution have no restore output in obj/, so the report leaves them out: $($restore.ProjectsWithoutRestoreOutput -join ', ')."
        }
        if ($filesOutsideTheSolution.Count -gt 0) {
            ""
            "Files of the repository that the solution doesn't use name Compze versions too: see the last section."
        }
        $missingVersions = @(GetVersionsMissingFromPublicFeeds)
        $usesOrCanUpgradeToAPendingVersion = @($missingVersions | Where-Object { TestIsOnlyInThePendingReleaseFeed $_.PackageId $_.Version }).Count -gt 0 -or
                                             @($newestReleases.Values | Where-Object IsPending).Count -gt 0
        if ($usesOrCanUpgradeToAPendingVersion) {
            ""
            "(pending) marks a local-only build. CI needs a version published to the shared feed or nuget.org before you push a branch whose head references it."
        }
        ""
        if ($missingVersions.Count -eq 0) {
            "The public feeds have every Compze version the solution names or resolves. With nuget.org and the shared feed configured in CI, these references are ready to push."
        } else {
            "MISSING FROM PUBLIC FEEDS: $(JoinWithAnd @($missingVersions | ForEach-Object { "$($_.PackageId) $(FormatVersions $_.PackageId @($_.Version))" })). CI needs those versions on the shared feed or nuget.org before you push."
        }
        if ($upgrades.Count -eq 0) {
            ""
            "No package the solution names a version for$(if ($retiredPackagesUsed.Count -gt 0) { ", other than the retired ones to replace," }) has a newer version."
        }
    }

    function WriteHowTheSolutionSetsItsVersions {
        ""
        "== How the solution sets its Compze versions =="
        ""
        $settings = @($graphs | Group-Object { "$($_.UsesCentralPackageManagement)|$($_.UsesTransitivePinning)" })
        if ($settings.Count -gt 1) {
            "Its projects set their versions in different ways:"
            foreach ($setting in $settings) {
                $graph = $setting.Group[0]
                $way = if ($graph.UsesTransitivePinning) { "central package management with transitive pinning" }
                       elseif ($graph.UsesCentralPackageManagement) { "central package management without transitive pinning" }
                       else { "each project names its own versions" }
                "  ${way}: $(FormatProjectNames $setting.Group)"
            }
            ""
        }
        if ($usesTransitivePinningEverywhere) {
            "Central package management with transitive pinning: every project gets the version its Directory.Packages.props names for each package listed there, also where it gets the package only through other packages."
        } elseif ($usesCentralPackageManagementEverywhere) {
            "Central package management without transitive pinning: Directory.Packages.props sets the versions of the packages a project references directly, but a project that gets a package only through other packages gets the lowest version they allow, which is often older than the one named. Turn on transitive pinning, in Directory.Packages.props:"
            ""
            "  <CentralPackageTransitivePinningEnabled>true</CentralPackageTransitivePinningEnabled>"
            ""
            "Every project then gets the version its Directory.Packages.props names and builds against it, and a restore that would need a newer version fails with NuGet's package-downgrade error (NU1109), where without pinning the mismatch shows only when the code runs."
        } else {
            "Each project names its own package versions, without central package management, so projects can reference different versions of a package, and get different ones through other packages. Central package management with transitive pinning gives every project the one version a Directory.Packages.props names: https://learn.microsoft.com/nuget/consume-packages/central-package-management#transitive-pinning"
        }
        $packagesPropsInUse = @(GetPackagesPropsInUse)
        if ($packagesPropsInUse.Count -gt 1) {
            ""
            "Its projects take their versions from $($packagesPropsInUse.Count) Directory.Packages.props files, each naming versions of its own:"
            foreach ($inUse in $packagesPropsInUse) { "  $($inUse.PackagesProps.Name): $(FormatProjectNames $inUse.Graphs)" }
        }
        if ($usesCentralPackageManagementEverywhere) {
            $packagesNoLineNamesByFile = @(foreach ($inUse in $packagesPropsInUse) {
                $packagesNoLineNames = @($usedPackages | ForEach-Object PackageId | Where-Object {
                    $packageId = $_
                    @($inUse.Graphs | Where-Object { $_.Packages.ContainsKey($packageId) -and -not $_.CentralPackageVersions.ContainsKey($packageId) }).Count -gt 0
                })
                if ($packagesNoLineNames.Count -gt 0) { [PSCustomObject]@{ PackagesProps = $inUse.PackagesProps; PackageIds = $packagesNoLineNames -join ', ' } }
            })
            foreach ($sameMissingLines in @($packagesNoLineNamesByFile | Group-Object PackageIds)) {
                ""
                "No PackageVersion line in $(JoinWithAnd @($sameMissingLines.Group | ForEach-Object { $_.PackagesProps.Name })) names these Compze packages, which the projects get only through other packages, so transitive pinning can't set their versions: $($sameMissingLines.Name). Add a line for each to pin it."
            }
        }
    }

    function WriteDifferentVersions {
        $packagesAtDifferentVersions = @($usedPackages | Where-Object { $_.ResolvedVersions.Count -gt 1 })
        ""
        "== Packages the projects resolve at different versions =="
        if ($packagesAtDifferentVersions.Count -eq 0) {
            ""
            "None: every project resolves the same version of each Compze package."
            return
        }
        foreach ($usedPackage in $packagesAtDifferentVersions) {
            $newerVersion = $usedPackage.ResolvedVersions[-1]
            ""
            "$($usedPackage.PackageId): $(FormatVersions $usedPackage.PackageId $usedPackage.ResolvedVersions)"
            $holdersBuiltAgainstAnOlderVersion = @()
            $graphsHeldBackThroughOtherPackages = @()
            $isReferencedDirectlyAtAnOlderVersion = $false
            $packagesPropsNamingAnOlderVersion = @()
            foreach ($olderVersion in @($usedPackage.ResolvedVersions | Select-Object -SkipLast 1)) {
                $usesAtTheOlderVersion = @($usedPackage.Uses | Where-Object Version -eq $olderVersion)
                $usesSetByAPackageVersionLine = @($usesAtTheOlderVersion | Where-Object { TestIsSetByItsPackageVersionLine $_.Graph $usedPackage.PackageId })
                foreach ($setting in @($usesSetByAPackageVersionLine | Group-Object { (FindPackagesPropsPinning $_.Graph $usedPackage.PackageId).Name } | Sort-Object Name)) {
                    $packagesPropsNamingAnOlderVersion += $setting.Name
                    "  $olderVersion in $(FormatProjectNames @($setting.Group | ForEach-Object { $_.Graph })): the version its PackageVersion line in $($setting.Name) names."
                }
                $chains = @($usesAtTheOlderVersion | Where-Object { $usesSetByAPackageVersionLine -notcontains $_ } | ForEach-Object {
                    [PSCustomObject]@{ Graph = $_.Graph; Chain = Find-DependencyChain -Graph $_.Graph -PackageId $usedPackage.PackageId }
                })
                foreach ($holding in @($chains | Group-Object { if ($_.Chain.Holder) { "$($_.Chain.Holder.Name) $($_.Chain.Holder.Version)" } else { "" } })) {
                    $holder = $holding.Group[0].Chain.Holder
                    $holdingGraphs = @($holding.Group | ForEach-Object { $_.Graph })
                    $cause = if (-not $holder) { $isReferencedDirectlyAtAnOlderVersion = $true; "referenced directly" }
                             elseif ($holder.IsProject) { $isReferencedDirectlyAtAnOlderVersion = $true; "referenced directly by (project) $($holder.Name)" }
                             else { $graphsHeldBackThroughOtherPackages += $holdingGraphs; $holdersBuiltAgainstAnOlderVersion += $holder; "only through other packages, held there by $($holder.Name) $($holder.Version), which requires it" }
                    "  $olderVersion in $(FormatProjectNames $holdingGraphs): $cause."
                    "    $((@($holding.Group | Sort-Object { $_.Chain.Links.Count }, { $_.Graph.ProjectName }))[0].Chain.Text)"
                }
            }
            if ($packagesPropsNamingAnOlderVersion.Count -gt 0) {
                "  Raise its PackageVersion line in $(JoinWithAnd @($packagesPropsNamingAnOlderVersion | Sort-Object -Unique)) to $newerVersion."
            }
            if ($isReferencedDirectlyAtAnOlderVersion) {
                "  Raise those direct references to $newerVersion."
            }
            if ($graphsHeldBackThroughOtherPackages.Count -gt 0) {
                $pinsOfTheHeldBackProjects = @(GetPins $usedPackage.PackageId | Where-Object { @($_.Graphs | Where-Object { $graphsHeldBackThroughOtherPackages -contains $_ }).Count -gt 0 })
                if ($usesTransitivePinningEverywhere) {
                    $packagesPropsWithoutALine = @($graphsHeldBackThroughOtherPackages | ForEach-Object { (FindPackagesPropsOf $_).Name } | Sort-Object -Unique)
                    "  No PackageVersion line in $(JoinWithAnd $packagesPropsWithoutALine) names it, so transitive pinning can't raise it there: add one, at $newerVersion or newer."
                } elseif ($usesCentralPackageManagementEverywhere -and $pinsOfTheHeldBackProjects.Count -gt 0) {
                    "  Transitive pinning would give these projects the version $(FormatPackageVersionLines $pinsOfTheHeldBackProjects) names."
                } elseif ($usesCentralPackageManagementEverywhere) {
                    "  Add a PackageVersion line for it and turn on transitive pinning, or reference it directly in those projects."
                } else {
                    "  A direct reference to $newerVersion raises it in those projects; central package management with transitive pinning would in all of them."
                }
                foreach ($holder in @($holdersBuiltAgainstAnOlderVersion | Where-Object { $_.Name -like 'Compze.*' } | Sort-Object Name, Version -Unique)) {
                    $holderVersion = NewPackageVersion $holder.Name $holder.Version
                    $newerPackageVersion = NewPackageVersion $usedPackage.PackageId $newerVersion
                    $pair = "Where $($holder.Name) $($holder.Version) runs beside $($usedPackage.PackageId) $newerVersion, it runs against a version it wasn't built against"
                    $checkedBy = DescribeReleaseThatCheckedThePair $holderVersion $newerPackageVersion
                    if ($checkedBy) {
                        "  $pair. $checkedBy"
                    } else {
                        "  $pair, and no release has checked that pair."
                        "    $((DescribeWhyNoReleaseCheckedThePair $holderVersion $newerPackageVersion) -join ' ')"
                    }
                }
                "  The projects that resolve an older version build against it: where their own code uses $($usedPackage.PackageId) and runs beside $newerVersion, nothing has checked it."
            }
        }
    }

    function WriteReplacement($UsedPackage) {
        # What to do about a retired package the solution uses, in place of upgrading it: replace it with the package that
        # replaced it (FindSuccessor), at that package's newest version, with what its changelog says about the retired
        # one; or, where no one package replaced it, what its retirement record says to use instead.
        $packageId = $UsedPackage.PackageId
        $successor = FindSuccessor $packageId
        $successorRelease = if ($successor.PackageId) { FindNewestReleaseOfAnyPackage $successor.PackageId } else { $null }
        $retired = "$packageId $(FormatVersionsTheSolutionHas $UsedPackage)"
        ""
        if (-not $successor.PackageId) { "== Replace $retired, which is retired with no one successor ==" }
        elseif (-not $successorRelease) { "== Replace $retired with $($successor.PackageId) ==" }
        else { "== Replace $retired with $($successor.PackageId) $(FormatVersions $successor.PackageId @($successorRelease.Version)) ==" }
        ""
        $retiredSince = @($successor.RetiredPackageIds | Select-Object -Skip 1)
        $noLonger = "Compze no longer publishes $packageId, nor checks it beside its other packages"
        if ($successor.PackageId) {
            "${noLonger}: $($successor.PackageId) replaced it$(if ($retiredSince.Count -gt 0) { ", after $(JoinWithAnd $retiredSince), retired too" })."
        } elseif ($retiredSince.Count -gt 0) {
            "${noLonger}: $(JoinWithAnd $retiredSince) replaced it, retired too, and no one package replaced that. RetiredNuGetPackageIds.txt says of $($successor.Retirement.PackageId): $($successor.Retirement.ReplacedBy)"
        } else {
            "$noLonger, and no one package replaced it. RetiredNuGetPackageIds.txt says of it: $($successor.Retirement.ReplacedBy)"
        }
        WriteWhereTheSolutionGetsTheRetiredPackage $packageId $successor.PackageId $successorRelease
        if ($successor.PackageId) { WriteSuccessor $successor $successorRelease }
    }

    function WriteWhereTheSolutionGetsTheRetiredPackage([string]$PackageId, [string]$SuccessorId, $SuccessorRelease) {
        # Where the solution names the retired package, and what to do there, and the packages that bring it in, and
        # whether their newest versions still do.
        $directReferences = @($graphs | Where-Object { $_.DirectPackageReferences.ContainsKey($PackageId) })
        if ($directReferences.Count -gt 0) {
            "  Referenced directly by $(FormatProjectNames $directReferences): $(if ($SuccessorId) { "reference $SuccessorId in its place" } else { "remove those references" })."
        }
        $packagesPropsNamingTheSuccessor = @(if ($SuccessorId) { GetPins $SuccessorId | ForEach-Object { $_.PackagesProps.Name } })
        foreach ($pin in @(GetPins $PackageId)) {
            $instead = if ($SuccessorRelease -and $packagesPropsNamingTheSuccessor -notcontains $pin.PackagesProps.Name) { "replace that line with one for $SuccessorId $(FormatVersions $SuccessorId @($SuccessorRelease.Version))" } else { "remove that line" }
            "  Named in $($pin.PackagesProps.Name), at $($pin.Version): $instead."
        }
        $bringers = @($graphs | ForEach-Object { $_.Packages.GetEnumerator() } | Where-Object { $_.Value.Dependencies.ContainsKey($PackageId) } |
                      ForEach-Object { [PSCustomObject]@{ PackageId = $_.Key; Version = $_.Value.Version } } | Sort-Object PackageId, { [semver]$_.Version } -Unique)
        foreach ($bringer in $bringers) {
            "  Brought in by $($bringer.PackageId) $(FormatVersions $bringer.PackageId @($bringer.Version))$(DescribeWhetherTheNewestStillBringsIn $bringer $PackageId)."
        }
    }

    function DescribeWhetherTheNewestStillBringsIn($Bringer, [string]$RetiredPackageId) {
        if (FindRetirement $Bringer.PackageId) { return ", retired too" }
        if ($Bringer.PackageId -notlike 'Compze.*') { return "" }
        $newestRelease = FindNewestReleaseOfAnyPackage $Bringer.PackageId
        if (-not $newestRelease) { return "" }
        $stillDependsOnIt = (ReadReleaseManifest $Bringer.PackageId $newestRelease.Version).CompzeDependencyFloors.Contains($RetiredPackageId)
        $newest = if ([semver]$newestRelease.Version -eq [semver]$Bringer.Version) { ", its newest version, which" } else { ", whose newest version, $(FormatVersions $Bringer.PackageId @($newestRelease.Version))," }
        return "$newest $(if ($stillDependsOnIt) { "still depends on it" } else { "no longer depends on it" })"
    }

    function WriteSuccessor($Successor, $SuccessorRelease) {
        # The successor of a retired package: whether the solution uses it already; whether its newest version pairs with
        # the newest versions of the packages it requires exactly, which the upgrades raise the solution to; and what its
        # changelog says about the retired packages it replaced, which says how to move from them.
        $successorId = $Successor.PackageId
        if (-not $SuccessorRelease) {
            "  No public feed has $successorId, nor this machine's pending-release feed."
            return
        }
        $usedSuccessor = $usedPackages | Where-Object { $_.PackageId -eq $successorId } | Select-Object -First 1
        if ($usedSuccessor) { "  The solution uses $successorId already, at $(FormatVersionsTheSolutionHas $usedSuccessor)." }
        $manifest = ReadReleaseManifest $successorId $SuccessorRelease.Version
        $successorVersion = "$successorId $(FormatVersions $successorId @($SuccessorRelease.Version)), its newest version,"
        $exactVersions = @($manifest.CompzeExactVersionDependencies.Keys | ForEach-Object {
            [PSCustomObject]@{ PackageId = $_; Version = $manifest.CompzeExactVersionDependencies[$_]; NewestRelease = FindNewestReleaseOfAnyPackage $_ }
        })
        $notTheNewest = @($exactVersions | Where-Object { -not $_.NewestRelease -or [semver]$_.Version -ne [semver]$_.NewestRelease.Version })
        if ($exactVersions.Count -eq 0) {
            "  $successorVersion requires no exact version of another Compze package, only minimum versions, which their newest versions meet."
        } elseif ($notTheNewest.Count -eq 0) {
            "  $successorVersion pairs with the newest versions of the Compze packages whose internals it uses, which it requires exactly: $(JoinWithAnd @($exactVersions | ForEach-Object { "$($_.PackageId) $(FormatVersions $_.PackageId @($_.Version))" }))."
        } else {
            "  $successorVersion doesn't pair with the newest of each Compze package whose internals it uses: it requires exactly $(JoinWithAnd @($notTheNewest | ForEach-Object { "$($_.PackageId) $($_.Version), $(if ($_.NewestRelease) { "where the newest is $(FormatVersions $_.PackageId @($_.NewestRelease.Version))" } else { "which no feed has" })" })). Wait for a release of $successorId built against them."
        }

        $release = ReadRelease $successorId $SuccessorRelease.Version $manifest
        $changelog = ReadReleasedChangelog $release
        $retiredPackageIds = JoinWithOr $Successor.RetiredPackageIds
        ""
        if ($changelog.WhyUnreadable) {
            "$($changelog.WhyUnreadable), so the report can't show what $successorId's changelog says about $retiredPackageIds."
            return
        }
        $mentions = @(foreach ($section in $changelog.Sections) {
            $entries = @(GetEntriesMentioning $section.Content $Successor.RetiredPackageIds)
            if ($entries.Count -gt 0) { [PSCustomObject]@{ Version = $section.Version; Entries = $entries } }
        })
        if ($mentions.Count -eq 0) {
            "$successorId's changelog doesn't mention $retiredPackageIds, as released$(DescribeReleasedFrom $release)."
            return
        }
        "What $successorId's changelog says about $retiredPackageIds, as released$(DescribeReleasedFrom $release):"
        foreach ($mention in $mentions) {
            ""
            "## $($mention.Version)"
            ""
            $mention.Entries -join "`n"
        }
    }

    function TestIsRaisedByTheUpgrade($Graph, $UsedPackage) {
        # Whether raising the versions the solution names for the package raises it in the graph: where a PackageVersion
        # line pins it, and otherwise when the project references it directly, or through a project that does.
        $PackageId = $UsedPackage.PackageId
        if (TestIsPinnedIn $Graph $PackageId) { return $Graph.Packages.ContainsKey($PackageId) }
        if ($Graph.DirectPackageReferences.ContainsKey($PackageId)) { return $true }
        return @($Graph.Projects.Values | Where-Object { $_.Dependencies.ContainsKey($PackageId) }).Count -gt 0
    }

    function WriteUpgrade($UsedPackage, $NewestRelease) {
        $packageId = $UsedPackage.PackageId
        $fromVersion = $UsedPackage.NamedVersions[0]
        $manifest = ReadReleaseManifest $packageId $NewestRelease.Version
        $raisedGraphs = @($graphs | Where-Object { TestIsRaisedByTheUpgrade $_ $UsedPackage })
        $otherGraphs = @($graphs | Where-Object { $raisedGraphs -notcontains $_ })
        $upgradedAlong = @()
        $addedAlong = @()
        $exactVersionsNewerInTheSolution = @()
        foreach ($dependencyId in $manifest.CompzeDependencyFloors.Keys) {
            $floor = $manifest.CompzeDependencyFloors[$dependencyId]
            $isExactVersion = $manifest.CompzeExactVersionDependencies.Contains($dependencyId)
            $olderVersions = @(SortVersions @($raisedGraphs | Where-Object { $_.Packages.ContainsKey($dependencyId) -and [semver]$_.Packages[$dependencyId].Version -lt [semver]$floor } | ForEach-Object { $_.Packages[$dependencyId].Version }))
            if ($olderVersions.Count -gt 0) {
                $upgradedAlong += [PSCustomObject]@{
                    PackageId                      = $dependencyId
                    FromVersion                    = $olderVersions[0]
                    Floor                          = $floor
                    IsExactVersion                 = $isExactVersion
                    RaisedGraphsReferencingItOlder = @($raisedGraphs | Where-Object { $_.DirectPackageReferences.ContainsKey($dependencyId) -and [semver]$_.Packages[$dependencyId].Version -lt [semver]$floor })
                    OtherGraphsReferencingItOlder  = @($otherGraphs | Where-Object { $_.DirectPackageReferences.ContainsKey($dependencyId) -and [semver]$_.Packages[$dependencyId].Version -lt [semver]$floor })
                }
            }
            $newerVersions = @(SortVersions @($raisedGraphs | Where-Object { $isExactVersion -and $_.Packages.ContainsKey($dependencyId) -and [semver]$_.Packages[$dependencyId].Version -gt [semver]$floor } | ForEach-Object { $_.Packages[$dependencyId].Version }))
            if ($newerVersions.Count -gt 0) {
                $exactVersionsNewerInTheSolution += [PSCustomObject]@{ PackageId = $dependencyId; Version = $floor; VersionsInTheSolution = $newerVersions }
            }
            if (@($raisedGraphs | Where-Object { -not $_.Packages.ContainsKey($dependencyId) }).Count -gt 0) {
                $addedAlong += [PSCustomObject]@{ PackageId = $dependencyId; Floor = $floor }
            }
        }
        $upgradedAlongAcrossAMinorVersion = @($upgradedAlong | Where-Object { TestCrossesAMinorVersion $_.FromVersion $_.Floor })
        $leftBehind = @(GetPackagesLeftBehind $UsedPackage $NewestRelease.Version $upgradedAlong $raisedGraphs)

        ""
        "== $packageId $fromVersion -> $(FormatVersions $packageId $NewestRelease.Version) =="
        $pinsToRaise = @(GetPins $packageId | Where-Object { [semver]$_.Version -lt [semver]$NewestRelease.Version })
        if ($pinsToRaise.Count -gt 0) {
            ""
            "Raise $(FormatPackageVersionLines $pinsToRaise) to $($NewestRelease.Version)."
        }
        if ((-not (TestCrossesAMinorVersion $fromVersion $NewestRelease.Version)) -and $upgradedAlongAcrossAMinorVersion.Count -gt 0) {
            ""
            "A patch upgrade that upgrades other Compze packages across a minor version: $(($upgradedAlongAcrossAMinorVersion | ForEach-Object { $_.PackageId }) -join ', '). Their changes come with it."
        }
        if ($upgradedAlong.Count -gt 0) {
            ""
            "Brings along newer versions of these Compze packages, which it requires, into the projects that reference it directly or through project references:"
            foreach ($dependency in $upgradedAlong) {
                $crossing = if (TestCrossesAMinorVersion $dependency.FromVersion $dependency.Floor) { "across a minor version" } else { "a patch" }
                $range = if ($dependency.IsExactVersion) { "exactly, since it uses its internals" } else { "or newer" }
                "  $($dependency.PackageId) $($dependency.FromVersion) -> $(FormatVersions $dependency.PackageId @($dependency.Floor)) ${range}: $crossing."
                "    $(DescribeWhatToRaise $dependency $packageId)"
            }
        }
        if ($exactVersionsNewerInTheSolution.Count -gt 0) {
            ""
            "Requires exact versions of these Compze packages, whose internals it uses, which the solution has newer versions of. NuGet warns about the pairing (NU1608), or refuses it (NU1107) where a project doesn't reference the package directly, and it breaks at run time:"
            foreach ($dependency in $exactVersionsNewerInTheSolution) {
                "  $($dependency.PackageId) $(FormatVersions $dependency.PackageId @($dependency.Version)) exactly, where the solution has $(FormatVersions $dependency.PackageId $dependency.VersionsInTheSolution). Wait for a release of $packageId built against it."
            }
        }
        if ($addedAlong.Count -gt 0) {
            ""
            "Adds these Compze packages to projects that use it and don't use them yet:"
            foreach ($dependency in $addedAlong) { "  $($dependency.PackageId) $(FormatVersions $dependency.PackageId @($dependency.Floor)) or newer" }
        }
        $release = ReadRelease $packageId $NewestRelease.Version $manifest
        if ($leftBehind.Count -gt 0) {
            WriteLeftBehind $leftBehind $release
        }

        ""
        WriteChanges $release $fromVersion
    }

    function ReadRelease([string]$PackageId, [string]$Version, $Manifest) {
        # The release of a package version: its package's Manifest; its release Repository, the one the manifest names,
        # fetched; and its BuildRevision, the revision of that repository that built it ($null when the report can't tell,
        # which DescribeWhyNoBuildRevision says why).
        $repository = FindReleaseRepository $Manifest
        FetchReleaseRepository $repository
        return [PSCustomObject]@{
            PackageId     = $PackageId
            Version       = $Version
            Manifest      = $Manifest
            Repository    = $repository
            BuildRevision = FindBuildRevision $repository $PackageId $Version $Manifest
        }
    }

    function FindReleaseRepository($Manifest) {
        # The release repository (Get-CompzeReleaseRepositories) that built a version: the one its manifest's repository
        # url names. Every package the .NET SDK packs names its repository, and Get-CompzeReleaseRepositories lists each
        # that releases Compze's packages.
        if (-not $Manifest.RepositoryUrl) {
            throw "C-Get-CompzeUpgradeReport: the package of $($Manifest.PackageId) $($Manifest.Version) names no repository, so the report can't tell which repository released it."
        }
        $repository = $releaseRepositories | Where-Object { (NormalizeRepositoryUrl $_.Url) -eq (NormalizeRepositoryUrl $Manifest.RepositoryUrl) } | Select-Object -First 1
        if (-not $repository) {
            throw "C-Get-CompzeUpgradeReport: $($Manifest.PackageId) $($Manifest.Version) was released from $($Manifest.RepositoryUrl), which Get-CompzeReleaseRepositories doesn't list: add it there, with how it tags its releases and where it keeps its changelogs."
        }
        return $repository
    }

    function NormalizeRepositoryUrl([string]$Url) {
        # A manifest names Compze's repository https://github.com/mlidbom/Compze.git, and FlexRef's without the .git.
        return ($Url.TrimEnd('/') -replace '\.git$', '').ToLowerInvariant()
    }

    function FetchReleaseRepository($Repository) {
        # Brings the git directory the report reads the release repository from up to date, to have its latest release
        # tags, once in the report's run: this Compze checkout's remotes, or the bare clone of another, cloned the first
        # time.
        if ($fetchedReleaseRepositories.Contains($Repository.Name)) { return }
        $fetchedReleaseRepositories[$Repository.Name] = $true
        if ($Repository.IsThisRepository) {
            $fetchResult = git -C $Repository.GitDirectory fetch --all --tags --quiet 2>&1
        } elseif (Test-Path -LiteralPath $Repository.GitDirectory) {
            $fetchResult = git -C $Repository.GitDirectory fetch --prune --quiet origin '+refs/heads/*:refs/heads/*' '+refs/tags/*:refs/tags/*' 2>&1
        } else {
            $cloneResult = git clone --bare --quiet "$($Repository.Url).git" $Repository.GitDirectory 2>&1
            if ($LASTEXITCODE -ne 0) { throw "C-Get-CompzeUpgradeReport: could not clone $($Repository.Url), which released a version the report reads, into $($Repository.GitDirectory).`n$cloneResult" }
            return
        }
        if ($LASTEXITCODE -ne 0) {
            Write-Warning "Could not fetch the latest release tags into $(DescribeGitDirectory $Repository), so the changelogs of its newest releases may be missing from the report.`n$fetchResult"
        }
    }

    function DescribeGitDirectory($Repository) {
        if ($Repository.IsThisRepository) { return "this Compze checkout" }
        return "the clone of $($Repository.Url)"
    }

    function ExpandForPackage($Repository, [string]$Template, [string]$PackageId, [string]$Version) {
        # A release repository's ReleaseTag or ChangelogPaths entry for a package version.
        $expanded = $Template.Replace('{PackageId}', $PackageId).Replace('{Version}', $Version)
        if ($Repository.ReleaseFamilies) { $expanded = $expanded.Replace('{ReleaseFamily}', $Repository.ReleaseFamilies[$PackageId]) }
        return $expanded
    }

    function GetPackagesLeftBehind($UsedPackage, [string]$NewVersion, $UpgradedAlong, $RaisedGraphs) {
        # The Compze packages of the solution that the upgrade leaves at their versions though they depend on a package it
        # raises, the upgraded one or one it brings along: they then run beside a version of it they weren't built
        # against. Each as an object with PackageId, Version and RaisedDependencies: for each raised package it depends
        # on, the version it was built against (its dependency floor) and the version the upgrade raises it to.
        #
        # The upgraded package is raised where raising its version raises it (TestIsRaisedByTheUpgrade). One it brings
        # along is raised where a project has an older version: in the projects that use the upgraded package, whose
        # restore raises it, and, for a pinned one, wherever the solution gets it, since its line is raised too.
        #
        # A retired package isn't among them: the solution replaces it (WriteReplacement).
        $raisedVersions = [ordered]@{ $UsedPackage.PackageId = $NewVersion }
        foreach ($dependency in $UpgradedAlong) { $raisedVersions[$dependency.PackageId] = $dependency.Floor }
        $leftBehind = [ordered]@{}
        foreach ($graph in $graphs) {
            $raisedInTheGraph = @($raisedVersions.Keys | Where-Object {
                if ($_ -eq $UsedPackage.PackageId) { $RaisedGraphs -contains $graph }
                else { $graph.Packages.ContainsKey($_) -and [semver]$graph.Packages[$_].Version -lt [semver]$raisedVersions[$_] -and (($RaisedGraphs -contains $graph) -or (TestIsPinnedIn $graph $_)) }
            })
            if ($raisedInTheGraph.Count -eq 0) { continue }
            foreach ($packageId in @($graph.Packages.Keys | Where-Object { $_ -like 'Compze.*' -and -not $raisedVersions.Contains($_) -and -not (FindRetirement $_) })) {
                $package = $graph.Packages[$packageId]
                $raisedDependencies = @($raisedInTheGraph | Where-Object { $package.Dependencies.ContainsKey($_) })
                if ($raisedDependencies.Count -eq 0) { continue }
                $key = "$packageId $($package.Version)"
                if (-not $leftBehind.Contains($key)) {
                    $leftBehind[$key] = [PSCustomObject]@{ PackageId = $packageId; Version = $package.Version; ExactVersionDependencies = $package.ExactVersionDependencies; RaisedDependencies = [ordered]@{} }
                }
                foreach ($dependencyId in $raisedDependencies) {
                    $leftBehind[$key].RaisedDependencies[$dependencyId] = [PSCustomObject]@{ PackageId = $dependencyId; BuiltAgainst = $package.Dependencies[$dependencyId]; RaisedTo = $raisedVersions[$dependencyId] }
                }
            }
        }
        return @($leftBehind.Values | Sort-Object PackageId, { [semver]$_.Version })
    }

    function WriteLeftBehind($LeftBehind, $Release) {
        # What the upgrade's release checked of each package left behind, read at the revision of its release repository
        # that built the upgrade's version: the release's own versions of the other packages, and the internals each grants
        # (InternalsVisibleTo). The versions the upgrade brings along from that repository are that revision's too, since
        # its dependency floors are the versions its dependencies had when it was packed.
        $repository = $Release.Repository
        ""
        "Leaves behind these Compze packages of the solution, built against older versions of what it raises. $($repository.ReleaseChecks):"
        $buildRevision = $Release.BuildRevision
        if (-not $buildRevision) {
            foreach ($package in $LeftBehind) { "  $(DescribeBuiltAgainst $package)." }
            "  The report can't tell which commit built $($Release.PackageId) $($Release.Version): $(DescribeWhyNoBuildRevision $Release). So it can't tell which of them may use the internals of what it raises, nor whether a $($repository.Name) release checked them beside it."
            return
        }
        $releaseCheckedThePackagesAgainstEachOther = TestCheckedThePackagesAgainstEachOther $repository $buildRevision
        ReadProjectsAtRevision $repository @($LeftBehind | ForEach-Object { $_.PackageId; @($_.RaisedDependencies.Keys) }) $buildRevision
        $checked = @()
        foreach ($package in $LeftBehind) {
            $raisedDependencies = @($package.RaisedDependencies.Values)
            $atTheRelease = ReadProjectAtRevision $repository $package.PackageId $buildRevision
            # A version released since Compze's packages require exact versions of the packages whose internals they use
            # says so itself: no need to infer it from the grants.
            $requiredExactly = @($raisedDependencies | Where-Object { $package.ExactVersionDependencies -contains $_.PackageId } | ForEach-Object { "$($_.PackageId) $($_.BuiltAgainst)" })
            if ($requiredExactly.Count -gt 0) {
                "  REQUIRES EXACT VERSIONS: $(DescribeBuiltAgainst $package). It requires exactly $(JoinWithAnd $requiredExactly), whose internals it uses. With the upgrade, NuGet warns about it (NU1608), or refuses it (NU1107) where a project doesn't reference them directly, and it breaks at run time."
                "    $(DescribeVersionThatPairs $package $atTheRelease $Release $releaseCheckedThePackagesAgainstEachOther)"
                continue
            }
            $grantingItsInternals = @($raisedDependencies | Where-Object { (ReadRaisedProject $_ $Release).InternalsVisibleTo -contains $package.PackageId } | ForEach-Object { $_.PackageId })
            $internals = if ($grantingItsInternals.Count -gt 0) { "may use the internals of $(JoinWithAnd $grantingItsInternals) (InternalsVisibleTo)" } else { $null }
            $releaseHadThisVersion = $atTheRelease -and [semver]$atTheRelease.Version -eq [semver]$package.Version
            # Checked by the release, when it had this version; or beside each package the upgrade raises, by a release that
            # checked the two (TestIsCheckedBeside).
            $isCheckedBesideEachRaisedDependency = @($raisedDependencies | Where-Object { -not (TestIsCheckedBeside $package $_) }).Count -eq 0
            if (($releaseHadThisVersion -and $releaseCheckedThePackagesAgainstEachOther) -or $isCheckedBesideEachRaisedDependency) {
                $checked += "$($package.PackageId) $(FormatVersions $package.PackageId @($package.Version))$(if ($internals) { ", which $internals" })"
                continue
            }
            if ($internals) {
                "  UNCHECKED, ON INTERNALS: $(DescribeBuiltAgainst $package), $internals, and no $($repository.Name) release checked it beside $(DescribeRaisedTo $package). Expect it to fail at run time."
            } else {
                "  Unchecked, on public API only: $(DescribeBuiltAgainst $package), and no $($repository.Name) release checked it beside $(DescribeRaisedTo $package)."
            }
            "    $(DescribeVersionThatPairs $package $atTheRelease $Release $releaseCheckedThePackagesAgainstEachOther)"
        }
        if ($checked.Count -gt 0) {
            "  Checked by a release beside what it raises, at the versions the solution has: $($checked -join '; ')."
        }
    }

    function TestIsCheckedBeside($PackageLeftBehind, $RaisedDependency) {
        # Whether a release checked the package left behind, at its version, beside a package the upgrade raises, at the
        # version it raises it to (DescribeReleaseThatCheckedThePair).
        return [bool](DescribeReleaseThatCheckedThePair (NewPackageVersion $PackageLeftBehind.PackageId $PackageLeftBehind.Version) (NewPackageVersion $RaisedDependency.PackageId $RaisedDependency.RaisedTo))
    }

    function FindVersionTheBindingCheckChecked([string]$PackageId, [string]$Version, [string]$OtherPackageId) {
        # The version of another Compze package that the binding check of a version's release checked it beside, as the
        # release's GitHub release records it (BindingCheckedVersionsAsset of Get-CompzeReleaseRepositories): a package of
        # the same release, or a published one. $null when the record names none, and for a release with no record: one
        # from a repository whose releases record none, one made before its repository recorded them, or a version no
        # GitHub release has, as one only the pending-release feed has.
        $repository = FindReleaseRepository (ReadReleaseManifest $PackageId $Version)
        if (-not $repository.BindingCheckedVersionsAsset) { return $null }
        $url = "$($repository.Url)/releases/download/$(ExpandForPackage $repository $repository.ReleaseTag $PackageId $Version)/$($repository.BindingCheckedVersionsAsset)"
        if (-not $versionsCheckedByRelease.ContainsKey($url)) {
            # -SkipHttpErrorCheck: a release with no record answers 404, which is an answer, not a failure.
            $response = Invoke-WebRequest -Uri $url -SkipHttpErrorCheck -TimeoutSec 30
            if ($response.StatusCode -ne 200 -and $response.StatusCode -ne 404) { throw "C-Get-CompzeUpgradeReport: GitHub answered $($response.StatusCode) for $url." }
            # GitHub serves a release's assets as bytes, whatever they hold. Package ids are case-insensitive.
            $versionsCheckedByRelease[$url] = if ($response.StatusCode -eq 200) {
                $record = [System.Text.Encoding]::UTF8.GetString($response.RawContentStream.ToArray()) | ConvertFrom-Json -AsHashtable
                $versionsChecked = [hashtable]::new($record.published, [StringComparer]::OrdinalIgnoreCase)
                foreach ($releasedPackageId in @($record.thisRelease.Keys)) { $versionsChecked[$releasedPackageId] = $record.thisRelease[$releasedPackageId] }
                $versionsChecked
            } else { $null }
        }
        $versionsChecked = $versionsCheckedByRelease[$url]
        if ($null -eq $versionsChecked) { return $null }
        return $versionsChecked[$OtherPackageId]
    }

    function DescribeVersionThatPairs($PackageLeftBehind, $ProjectAtTheRelease, $Release, [bool]$ReleaseCheckedThePackagesAgainstEachOther) {
        # The version of a package left behind, and no release checked, that pairs with the upgrade: the one the release
        # of the upgrade's version had, or, for a package its repository has no project of, the one its binding check
        # checked beside it. Never an older version than the solution's: moving to it would be a downgrade, and that it
        # pairs says nothing of the version the solution runs.
        $theRelease = "The release of $($Release.PackageId) $($Release.Version)"
        $itsReleases = "$($Release.Repository.Name)'s releases"
        if (-not $ProjectAtTheRelease) {
            $versionChecked = FindVersionTheBindingCheckChecked $Release.PackageId $Release.Version $PackageLeftBehind.PackageId
            if (-not $versionChecked -or [semver]$versionChecked -eq [semver]$PackageLeftBehind.Version) { return "$theRelease had no project $($PackageLeftBehind.PackageId), so the report knows no version of it that pairs with the upgrade." }
            $theReleaseCheckedIt = "$theRelease checked it at $(FormatVersions $PackageLeftBehind.PackageId @($versionChecked))"
            if ([semver]$versionChecked -lt [semver]$PackageLeftBehind.Version) { return DescribeOnlyAnOlderVersionPairs $theReleaseCheckedIt $PackageLeftBehind }
            return "${theReleaseCheckedIt}: upgrade it to that version too."
        }
        $versionAtTheRelease = FormatVersions $PackageLeftBehind.PackageId @($ProjectAtTheRelease.Version)
        if ([semver]$ProjectAtTheRelease.Version -eq [semver]$PackageLeftBehind.Version) { return "$theRelease had it at this version, but came before $itsReleases checked the packages against each other." }
        if ([semver]$ProjectAtTheRelease.Version -lt [semver]$PackageLeftBehind.Version) { return DescribeOnlyAnOlderVersionPairs "$theRelease had it at $versionAtTheRelease" $PackageLeftBehind }
        if ($ReleaseCheckedThePackagesAgainstEachOther) { return "$theRelease checked it at ${versionAtTheRelease}: upgrade it to that version too." }
        return "$theRelease had it at $versionAtTheRelease, though it came before $itsReleases checked the packages against each other: upgrade it to that version too."
    }

    function DescribeOnlyAnOlderVersionPairs([string]$WhatTheReleaseHad, $PackageLeftBehind) {
        # For a release that had or checked a package left behind only at a version older than the solution's.
        return "$WhatTheReleaseHad, older than the solution's $(FormatVersions $PackageLeftBehind.PackageId @($PackageLeftBehind.Version)), so no release checked the pair at the versions the solution runs, and the report knows no version of it that pairs with the upgrade."
    }

    function DescribeBuiltAgainst($PackageLeftBehind) {
        return "$($PackageLeftBehind.PackageId) $(FormatVersions $PackageLeftBehind.PackageId @($PackageLeftBehind.Version)), built against $(JoinWithAnd @($PackageLeftBehind.RaisedDependencies.Values | ForEach-Object { "$($_.PackageId) $($_.BuiltAgainst)" }))"
    }

    function DescribeRaisedTo($PackageLeftBehind) {
        return JoinWithAnd @($PackageLeftBehind.RaisedDependencies.Values | ForEach-Object { "$($_.PackageId) $(FormatVersions $_.PackageId @($_.RaisedTo))" })
    }

    function FindBuildRevision($Repository, [string]$PackageId, [string]$Version, $Manifest) {
        # The revision of its release repository that built the version: the commit its package records, or, for an older
        # release that predates the record, its release tag. The record comes first because two of Compze's release tags
        # sit on a later commit than the one built: Compze.Internals.SystemCE/v0.13.0-internal and
        # Compze.Sql.Common/v0.8.0-alpha, on 81f775b23, where 9f1109e17 built them. $null when the repository has neither.
        if ($Manifest.RepositoryCommit) { $revision = $Manifest.RepositoryCommit }
        elseif ($Repository.ReleaseTag) { $revision = ExpandForPackage $Repository $Repository.ReleaseTag $PackageId $Version }
        else { return $null }
        git -C $Repository.GitDirectory rev-parse --verify --quiet "$revision^{commit}" | Out-Null
        if ($LASTEXITCODE -ne 0) { return $null }
        return $revision
    }

    function DescribeWhyNoBuildRevision($Release) {
        $repository = $Release.Repository
        if ($Release.Manifest.RepositoryCommit) { return "its package names commit $($Release.Manifest.RepositoryCommit), which $(DescribeGitDirectory $repository) doesn't have" }
        if (-not $repository.ReleaseTag) { return "its package names no commit, and $($repository.Name) tags no releases" }
        return "its package names no commit, and $(DescribeGitDirectory $repository) has no tag $(ExpandForPackage $repository $repository.ReleaseTag $Release.PackageId $Release.Version)"
    }

    function TestCheckedThePackagesAgainstEachOther($Repository, [string]$BuildRevision) {
        # Whether the release from the revision checked the packages it released against each other: whether the revision
        # has the script of its release repository that checks them (PackagesCheckedTogetherBy). Compze's is the
        # post-release binding check (.github/scripts/PostReleaseBindingCheck), which checks the newest version of every
        # Compze package against the newest of every other: its releases from 2026-11-12 on.
        if (-not $Repository.PackagesCheckedTogetherBy) { return $false }
        $key = "$($Repository.Name)@$BuildRevision"
        if (-not $releasesThatCheckedThePackagesAgainstEachOther.ContainsKey($key)) {
            git -C $Repository.GitDirectory cat-file -e "${BuildRevision}:$($Repository.PackagesCheckedTogetherBy)" 2>$null
            $releasesThatCheckedThePackagesAgainstEachOther[$key] = $LASTEXITCODE -eq 0
        }
        return $releasesThatCheckedThePackagesAgainstEachOther[$key]
    }

    function ReadRaisedProject($RaisedDependency, $Release) {
        # A package the upgrade raises, as its project was at the version it raises it to. The revision that built the
        # upgrade has it when one release repository releases both: the upgraded package was built there, and what it
        # brings along from that repository are the versions its dependencies had there. One it brings along from another
        # release repository, as the DbPool family brings Compze.Threading, is read where its own release built it.
        $packageId = $RaisedDependency.PackageId
        $project = ReadProjectAtRevision $Release.Repository $packageId $Release.BuildRevision
        if ($project) { return $project }
        $itsRelease = ReadRelease $packageId $RaisedDependency.RaisedTo (ReadReleaseManifest $packageId $RaisedDependency.RaisedTo)
        if (-not $itsRelease.BuildRevision) {
            throw "C-Get-CompzeUpgradeReport: $(DescribeGitDirectory $Release.Repository) has no src/$packageId/$packageId.csproj at $($Release.BuildRevision), which built $($Release.PackageId) $($Release.Version), and the report can't tell which commit built $packageId $($RaisedDependency.RaisedTo), which it raises: $(DescribeWhyNoBuildRevision $itsRelease)."
        }
        $project = ReadProjectAtRevision $itsRelease.Repository $packageId $itsRelease.BuildRevision
        if (-not $project) { throw "C-Get-CompzeUpgradeReport: $(DescribeGitDirectory $itsRelease.Repository) has no src/$packageId/$packageId.csproj at $($itsRelease.BuildRevision), though it built $packageId $($RaisedDependency.RaisedTo)." }
        return $project
    }

    function ReadReleaseManifest([string]$PackageId, [string]$Version) {
        # The manifest of a version: this machine's pending-release feed's, for a version only it has, else that of the
        # public feed that has it. Each read once, since the upgrades and the replacements read many of the same.
        $key = "$PackageId@$Version"
        if (-not $manifests.ContainsKey($key)) {
            $manifests[$key] = if (TestIsOnlyInThePendingReleaseFeed $PackageId $Version) {
                $pendingReleaseFeedPackages | Where-Object { $_.PackageId -eq $PackageId -and $_.Version -eq $Version } | Select-Object -First 1
            } else {
                Read-PublishedPackageManifest -PackageId $PackageId -Version $Version
            }
        }
        return $manifests[$key]
    }

    function ReadProjectAtRevision($Repository, [string]$PackageId, [string]$Revision) {
        # A package's project at a revision of its release repository, as an object with Version and InternalsVisibleTo:
        # the assemblies it grants its internals to, which the projects name in their csproj, each as its package is
        # named. $null when the repository had no such project then.
        ReadProjectsAtRevision $Repository @($PackageId) $Revision
        return $projectsAtRevisions[(ProjectAtRevisionKey $Repository $PackageId $Revision)]
    }

    function ReadProjectsAtRevision($Repository, $PackageIds, [string]$Revision) {
        # Reads, for ReadProjectAtRevision, the projects it hasn't read yet at the revision, all through one git process:
        # one for each would cost more than the rest of the report. Each once, since the upgrades the report offers often
        # come from one release.
        #
        # A project names its version, as Compze's do; or takes its release family's, from the repository's
        # ReleaseFamilies.props, as Compze.Utilities' do; or the one of its repository's Directory.Build.props, as the DbPool
        # family's take the version they are released at together.
        $unread = @($PackageIds | Sort-Object -Unique | Where-Object { -not $projectsAtRevisions.ContainsKey((ProjectAtRevisionKey $Repository $_ $Revision)) })
        if ($unread.Count -eq 0) { return }
        $sharedFiles = @('Directory.Build.props') + @(if ($Repository.ReleaseFamilies) { 'ReleaseFamilies.props' })
        $files = Read-CompzeFilesAtRevision -Repository $Repository.GitDirectory -Revision $Revision -Path @(@($unread | ForEach-Object { "src/$_/$_.csproj" }) + $sharedFiles)
        foreach ($packageId in $unread) {
            $projectLines = $files["src/$packageId/$packageId.csproj"]
            $projectsAtRevisions[(ProjectAtRevisionKey $Repository $packageId $Revision)] = if ($null -eq $projectLines) { $null } else {
                [xml]$project = $projectLines -join "`n"
                $version = $project.SelectSingleNode('//Version')
                if ($null -eq $version) { $version = FindReleaseFamilyVersion $Repository $files $packageId }
                if ($null -eq $version -and $null -ne $files['Directory.Build.props']) { $version = ([xml]($files['Directory.Build.props'] -join "`n")).SelectSingleNode('//Version') }
                if ($null -eq $version) { throw "C-Get-CompzeUpgradeReport: neither src/$packageId/$packageId.csproj, ReleaseFamilies.props nor Directory.Build.props names a Version for $packageId in $(DescribeGitDirectory $Repository) at $Revision." }
                [PSCustomObject]@{
                    Version            = $version.InnerText.Trim()
                    InternalsVisibleTo = @($project.SelectNodes('//InternalsVisibleTo[@Include]') | ForEach-Object { $_.GetAttribute('Include') })
                }
            }
        }
    }

    function FindReleaseFamilyVersion($Repository, $Files, [string]$PackageId) {
        # The Version element of ReleaseFamilies.props that the package's release family sets: <Version Condition="'$(ReleaseFamily)' == '<family>'">.
        # $null for a repository without release families.
        if (-not $Repository.ReleaseFamilies -or $null -eq $Files['ReleaseFamilies.props']) { return $null }
        $family = $Repository.ReleaseFamilies[$PackageId]
        if (-not $family) { throw "C-Get-CompzeUpgradeReport: Get-CompzeReleaseRepositories names no release family of $($Repository.Name) for $PackageId. Add the package, with its family as ReleaseFamilies.props sets it, to that repository's ReleaseFamilies there." }
        $versions = ([xml]($Files['ReleaseFamilies.props'] -join "`n")).SelectNodes('//Version')
        return $versions | Where-Object { $_.GetAttribute('Condition') -match "==\s*'$([regex]::Escape($family))'" } | Select-Object -First 1
    }

    function ProjectAtRevisionKey($Repository, [string]$PackageId, [string]$Revision) {
        return "$($Repository.Name):$PackageId@$Revision"
    }

    function GetFilesOutsideTheSolution {
        # The files of the repository that name Compze versions and that the solution doesn't use, so neither the report's
        # restore nor the solution's build reads them: each Directory.Packages.props that none of its projects takes its
        # versions from, and each sproj it doesn't contain. Each as an object with Name; VersionsFrom, for a sproj that
        # names no version of a package itself, the Directory.Packages.props it takes them from ($null otherwise); and
        # CompzeVersions, for each Compze package it names, an object with PackageId and Version, as written: for a sproj
        # that names none, the one its VersionsFrom names ($null when none does).
        $pinnedPackageIds = @($graphs | ForEach-Object { $_.CentralPackageVersions.Keys } | Where-Object { $_ -like 'Compze.*' } | Sort-Object -Unique)
        $namesOfPackagesPropsInUse = @(@(GetPackagesPropsInUse | ForEach-Object { $_.PackagesProps.Name }) +
                                       @($pinnedPackageIds | ForEach-Object { GetPins $_ } | ForEach-Object { $_.PackagesProps.Name }) | Sort-Object -Unique)
        foreach ($packagesProps in @($repositoryFiles.PackagesProps | Where-Object { $namesOfPackagesPropsInUse -notcontains $_.Name })) {
            $compzeVersions = @(GetCompzeVersionsNamed $packagesProps.PackageVersions $null)
            if ($compzeVersions.Count -gt 0) { [PSCustomObject]@{ Name = $packagesProps.Name; VersionsFrom = $null; CompzeVersions = $compzeVersions } }
        }
        foreach ($sproj in @($repositoryFiles.Sprojs | Where-Object { $restore.ProjectPaths -notcontains $_.Path })) {
            $versionsFrom = FindNearestPackagesProps (Split-Path -Parent $sproj.Path)
            $compzeVersions = @(GetCompzeVersionsNamed $sproj.PackageReferences $versionsFrom)
            if ($compzeVersions.Count -gt 0) {
                $takesVersionsFromIt = @($compzeVersions | Where-Object { -not $sproj.PackageReferences[$_.PackageId] }).Count -gt 0
                [PSCustomObject]@{ Name = $sproj.Name; VersionsFrom = if ($takesVersionsFromIt) { $versionsFrom } else { $null }; CompzeVersions = $compzeVersions }
            }
        }
    }

    function GetCompzeVersionsNamed($VersionsByPackageId, $VersionsFrom) {
        # Each Compze package of the file's items, with the version the item names, or else the one the
        # Directory.Packages.props it takes its versions from names.
        foreach ($packageId in @($VersionsByPackageId.Keys | Where-Object { $_ -like 'Compze.*' } | Sort-Object)) {
            $version = if ($VersionsByPackageId[$packageId]) { $VersionsByPackageId[$packageId] } elseif ($VersionsFrom) { $VersionsFrom.PackageVersions[$packageId] } else { $null }
            [PSCustomObject]@{ PackageId = $packageId; Version = $version }
        }
    }

    function WriteOutsideTheSolution {
        ""
        "== Compze versions outside the solution =="
        ""
        if ($filesOutsideTheSolution.Count -eq 0) {
            "None: the solution uses every Directory.Packages.props and sproj of the repository that names a Compze package."
            return
        }
        "$(Split-Path -Leaf $solutionPath) doesn't use these files of the repository, so the report didn't restore them, and the solution's build doesn't build them. Raise their Compze versions with the solution's, and build each after the upgrade:"
        $idWidth = ($filesOutsideTheSolution.CompzeVersions | ForEach-Object { $_.PackageId.Length } | Measure-Object -Maximum).Maximum
        $versionWidth = ($filesOutsideTheSolution.CompzeVersions | ForEach-Object { "$($_.Version)".Length } | Measure-Object -Maximum).Maximum
        foreach ($file in $filesOutsideTheSolution) {
            ""
            $description = if ($file.Name -match '(^|/)Directory\.Packages\.props$') { "which no project of the solution takes its versions from" }
                           elseif ($file.VersionsFrom) { "which the solution doesn't contain, with versions from $($file.VersionsFrom.Name)" }
                           else { "which the solution doesn't contain" }
            "  $($file.Name), ${description}:"
            foreach ($compzeVersion in $file.CompzeVersions) {
                "    {0}  {1}  {2}" -f $compzeVersion.PackageId.PadRight($idWidth), "$($compzeVersion.Version)".PadRight($versionWidth), (DescribeVersionOutsideTheSolution $compzeVersion.PackageId $compzeVersion.Version)
            }
        }
    }

    function DescribeVersionOutsideTheSolution([string]$PackageId, [string]$Version) {
        if (-not $Version) { return "no file names its version" }
        if (-not (TestIsVersion $Version)) { return "a version the report can't read without MSBuild" }
        $successor = if (FindRetirement $PackageId) { FindSuccessor $PackageId } else { $null }
        if ($successor -and $successor.PackageId) { return "retired: replace it with $($successor.PackageId)" }
        if ($successor) { return "retired, with no one successor. RetiredNuGetPackageIds.txt says: $($successor.Retirement.ReplacedBy)" }
        $newestRelease = FindNewestReleaseOfAnyPackage $PackageId
        if (-not $newestRelease) { return "absent from the public feeds and this machine's pending-release feed" }
        if ([semver]$Version -ge [semver]$newestRelease.Version) { return "newest" }
        $raise = "-> $(FormatVersions $PackageId @($newestRelease.Version))"
        if ($upgradedPackageIds -contains $PackageId) { return "$raise, as in its upgrade above" }
        if (@($usedPackages | Where-Object { $_.PackageId -eq $PackageId -and $_.IsNamedBySolution }).Count -gt 0) { return "$raise, the version the solution names" }
        return "$raise; the solution names no version of it, so the report shows no upgrade of it"
    }

    function JoinWithAnd($Texts) {
        $all = @($Texts)
        if ($all.Count -le 1) { return $all -join '' }
        return "$($all[0..($all.Count - 2)] -join ', ') and $($all[-1])"
    }

    function JoinWithOr($Texts) {
        $all = @($Texts)
        if ($all.Count -le 1) { return $all -join '' }
        return "$($all[0..($all.Count - 2)] -join ', ') or $($all[-1])"
    }

    function TestIsVersion([string]$Text) {
        # Whether the text is a semantic version, as a changelog's "Unreleased" heading isn't.
        $version = $null
        return [System.Management.Automation.SemanticVersion]::TryParse($Text, [ref]$version)
    }

    function DescribeWhatToRaise($Dependency, [string]$UpgradedPackageId) {
        $olderPins = @(GetPins $Dependency.PackageId | Where-Object { [semver]$_.Version -lt [semver]$Dependency.Floor })
        if ($usesCentralPackageManagementEverywhere -and $olderPins.Count -gt 0) {
            if ($usesTransitivePinningEverywhere) {
                return "Raise $(FormatPackageVersionLines $olderPins) too, or the restore fails with NuGet's package-downgrade error (NU1109)."
            }
            if ($Dependency.RaisedGraphsReferencingItOlder.Count -gt 0) {
                return "Projects that use $UpgradedPackageId reference it directly: $(FormatProjectNames $Dependency.RaisedGraphsReferencingItOlder). Raise $(FormatPackageVersionLines $olderPins) too, or their restore fails with NuGet's package-downgrade error (NU1605)."
            }
            if ($Dependency.OtherGraphsReferencingItOlder.Count -gt 0) {
                return "Projects that don't use $UpgradedPackageId reference it directly: $(FormatProjectNames $Dependency.OtherGraphsReferencingItOlder). Raise $(FormatPackageVersionLines $olderPins) too: where their code runs beside $UpgradedPackageId, it would run against a newer version than it was built against."
            }
            return "The restore raises it by itself."
        }
        if (-not $usesCentralPackageManagementEverywhere) {
            $texts = @()
            if ($Dependency.RaisedGraphsReferencingItOlder.Count -gt 0) {
                $texts += "Referenced directly at an older version by projects that use ${UpgradedPackageId}: $(FormatProjectNames $Dependency.RaisedGraphsReferencingItOlder). Raise those references too, or their restore fails with NuGet's package-downgrade error (NU1605)."
            }
            if ($Dependency.OtherGraphsReferencingItOlder.Count -gt 0) {
                $texts += "Referenced directly at an older version by projects that don't use ${UpgradedPackageId}: $(FormatProjectNames $Dependency.OtherGraphsReferencingItOlder). Where their code runs beside it, it runs against a newer version than it was built against, so raise those references too."
            }
            if ($texts.Count -gt 0) { return $texts -join ' ' }
        }
        return "The restore raises it by itself."
    }

    function WriteChanges($Release, [string]$FromVersion) {
        # The sections of the release repository's changelogs for the versions after the one the solution names, up to the
        # release's, newest first, as the release's build revision has them.
        $changelog = ReadReleasedChangelog $Release
        if ($changelog.WhyUnreadable) {
            "$($changelog.WhyUnreadable), so the report can't show what changed."
            return
        }
        "Its changelog from $FromVersion to $($Release.Version), as released$(DescribeReleasedFrom $Release):"
        foreach ($section in @($changelog.Sections | Where-Object { [semver]$_.Version -gt [semver]$FromVersion })) {
            ""
            "## $($section.Version)"
            ""
            if ($section.Content) { $section.Content } else { "(no entry)" }
        }
    }

    function ReadReleasedChangelog($Release) {
        # The sections of the release repository's changelogs for the release's package, as the release's build revision
        # has them: Sections, those of the versions up to the release's, newest first; or WhyUnreadable, a sentence on why
        # the report can't read them.
        $repository = $Release.Repository
        if (-not $Release.BuildRevision) {
            return [PSCustomObject]@{ Sections = @(); WhyUnreadable = "The report can't tell which commit built $($Release.PackageId) $($Release.Version): $(DescribeWhyNoBuildRevision $Release)" }
        }
        if ($repository.ChangelogPaths.Count -eq 0) {
            return [PSCustomObject]@{ Sections = @(); WhyUnreadable = "$($repository.Name) keeps no changelog" }
        }
        $changelogPaths = @($repository.ChangelogPaths | ForEach-Object { ExpandForPackage $repository $_ $Release.PackageId $Release.Version })
        $changelogs = Read-CompzeFilesAtRevision -Repository $repository.GitDirectory -Revision $Release.BuildRevision -Path $changelogPaths
        $changelogPathsFound = @($changelogPaths | Where-Object { $null -ne $changelogs[$_] })
        if ($changelogPathsFound.Count -eq 0) {
            return [PSCustomObject]@{ Sections = @(); WhyUnreadable = "There is no $(JoinWithOr $changelogPaths) in $(DescribeGitDirectory $repository) at $($Release.BuildRevision)" }
        }
        $sections = @($changelogPathsFound | ForEach-Object { GetChangelogSections $changelogs[$_] } | Where-Object {
            (TestIsVersion $_.Version) -and ([semver]$_.Version -le [semver]$Release.Version)
        })
        return [PSCustomObject]@{ Sections = @($sections | Sort-Object { [semver]$_.Version } -Descending); WhyUnreadable = $null }
    }

    function DescribeReleasedFrom($Release) {
        if ($Release.Repository.IsThisRepository) { return "" }
        return " from $($Release.Repository.Url)"
    }

    function GetEntriesMentioning([string]$SectionContent, $PackageIds) {
        # The entries of a changelog section that name any of the packages: each a line that starts "- ", with the lines
        # that follow it up to the next such line. Text before the first entry is an entry of its own.
        $mentionsAPackage = "(?<![\w.])($(@($PackageIds | ForEach-Object { [regex]::Escape($_) }) -join '|'))(?!\w|\.\w)"
        $entries = [System.Collections.Generic.List[string]]::new()
        $entryLines = @()
        foreach ($line in @($SectionContent -split '\r?\n')) {
            if ($line -match '^- ' -and $entryLines.Count -gt 0) {
                $entries.Add($entryLines -join "`n")
                $entryLines = @()
            }
            $entryLines += $line
        }
        if ($entryLines.Count -gt 0) { $entries.Add($entryLines -join "`n") }
        return @($entries | Where-Object { $_ -match $mentionsAPackage } | ForEach-Object { $_.Trim() })
    }

    $solutionPath = FindSolution
    $restore = Read-SolutionRestoreGraphs -SolutionPath $solutionPath
    $graphs = @($restore.Graphs)
    $repositoryFiles = Read-RepositoryPackageVersionFiles -SolutionPath $solutionPath
    $pinsByPackageId = @{}
    $usesCentralPackageManagementEverywhere = @($graphs | Where-Object { -not $_.UsesCentralPackageManagement }).Count -eq 0
    $usesTransitivePinningEverywhere = @($graphs | Where-Object { -not $_.UsesTransitivePinning }).Count -eq 0
    $usedPackages = @(GetCompzePackagesUsed)
    $filesOutsideTheSolution = @(GetFilesOutsideTheSolution)
    if ($usedPackages.Count -eq 0) {
        "$solutionPath uses no Compze packages.$(if ($filesOutsideTheSolution.Count -gt 0) { " These files of the repository, which the solution doesn't use, name Compze versions: $(JoinWithAnd @($filesOutsideTheSolution.Name)). Report on a solution that uses them." })"
        return
    }

    $releaseRepositories = @(Get-CompzeReleaseRepositories)
    $fetchedReleaseRepositories = @{}
    $retiredPackages = @(Get-RetiredNuGetPackageIds)
    $retiredPackagesUsed = @($usedPackages | Where-Object { FindRetirement $_.PackageId })
    $successorPackageIds = @($retiredPackagesUsed | ForEach-Object { (FindSuccessor $_.PackageId).PackageId } | Where-Object { $_ })
    $pendingReleaseFeedPackages = @(Get-PendingReleaseFeedPackages)
    # Read the shared feed first. Anything pruned while the report runs is already available on nuget.org.
    $versionsOnSharedFeed = ReadSharedFeedVersionsMap
    $packageIds = @(@($usedPackages.PackageId) + $successorPackageIds + @($pendingReleaseFeedPackages | ForEach-Object PackageId) + @($versionsOnSharedFeed.Keys | Where-Object { $_ -like 'Compze.*' }) | Sort-Object -Unique)
    $versionsOnNuGetOrg = GetNuGetOrgRestorableVersionsMap $packageIds
    $publishedVersions = MergePublishedVersions $packageIds $versionsOnSharedFeed $versionsOnNuGetOrg
    $newestReleases = @{}
    foreach ($usedPackage in $usedPackages) {
        $newestRelease = FindNewestRelease $usedPackage.PackageId
        if ($newestRelease) { $newestReleases[$usedPackage.PackageId] = $newestRelease }
    }
    $projectsAtRevisions = @{}
    $manifests = @{}
    $releasesThatCheckedThePackagesAgainstEachOther = @{}
    $versionsCheckedByRelease = @{}
    # A retired package is replaced, not upgraded: an upgrade to its last version would hold back what it requires exactly.
    $upgrades = @($usedPackages | Where-Object { $_.IsNamedBySolution -and $retiredPackagesUsed -notcontains $_ -and $newestReleases.ContainsKey($_.PackageId) -and [semver]$newestReleases[$_.PackageId].Version -gt [semver]$_.NamedVersions[0] })
    $upgradedPackageIds = @($upgrades | ForEach-Object { $_.PackageId })

    WriteOverview
    WriteHowTheSolutionSetsItsVersions
    WriteDifferentVersions
    foreach ($retiredPackage in $retiredPackagesUsed) { WriteReplacement $retiredPackage }
    foreach ($upgradedPackage in $upgrades) { WriteUpgrade $upgradedPackage $newestReleases[$upgradedPackage.PackageId] }
    WriteOutsideTheSolution
}
