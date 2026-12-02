# NOTE: Scripts that make changes should NOT log everything they do. They should only write output if something goes wrong.
function C-Get-CompzeUpgradeReport {
    <#
    .SYNOPSIS
    Reports, for a solution that uses Compze, which of its Compze package references have newer versions, what each upgrade changes, brings along and leaves behind, and where its projects run different versions of a package

    .DESCRIPTION
    Run it in a repository that uses Compze, before upgrading its Compze packages. It restores the solution and reads
    each project's restore graph (Read-SolutionRestoreGraphs). Then it reports:
    - Each Compze package the solution uses, at the versions it references directly (or, for a package it gets only
      through other packages, the versions it resolves), and the newest version on nuget.org, the shared release feed,
      or this machine's pending-release feed. (shared feed) identifies a release available to CI before nuget.org
      lists it. (pending) identifies a local-only trial or migration build.
    - Whether the public feeds have every version the solution names or resolves, naming each one CI cannot restore.
    - How the solution sets its versions: with central package management, and with transitive pinning or without it.
      Without pinning, a project that gets a package only through other packages gets the lowest version they allow, not
      the one Directory.Packages.props names, so the report recommends turning it on, and names the Compze packages no
      PackageVersion line covers.
    - The packages its projects resolve at different versions: for each older version, the chain that holds it there,
      as dotnet nuget why shows one, how to raise it, and whether Compze's release has checked the package that holds
      it, which was built against the older version, beside the newer one.
    - For each package the solution names a version for (references directly, or pins in Directory.Packages.props) and
      that has a newer version: the other Compze packages the
      upgrade brings along, calling out a patch that brings a minor version, the references to raise with it, and the
      changelog sections in between as released, read at the release tags of this Compze checkout, so it fetches the
      latest tags first. A Compze package requires an exact version of each Compze package whose internals it uses, so it
      brings that one along at exactly its version, and the report names any the solution has newer versions of: NuGet
      warns about such a pairing (NU1608), or refuses it (NU1107).
    - For each such upgrade, also the Compze packages of the solution it leaves behind: those that depend on a package it
      raises, the upgraded one or one it brings along, and stay at a version built against an older version of it. For
      each, whether it may use that package's internals (an InternalsVisibleTo grant in that package's project); whether
      a Compze release checked it beside the new version, as the post-release binding check checks the newest version of
      each package in the release against the newest of every other package on nuget.org; and the version of it that the release of the upgrade's
      version had, to upgrade it to as well. One that may use internals and no release checked is marked UNCHECKED, ON
      INTERNALS: that is what fails at run time. One whose version requires an exact version of what the upgrade raises,
      as Compze's packages released since they require exact versions do, says itself that it uses those internals: it is
      marked REQUIRES EXACT VERSIONS, and NuGet warns about it or refuses it. Read at the commit the upgrade's package
      records as its build, or, for an older release that records none, at its release tag.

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
        # versions the solution names for it: those it references directly, and under transitive pinning the version its
        # PackageVersion line names, since that line sets the version wherever the solution gets the package.
        $packageIds = @($graphs | ForEach-Object { $_.Packages.Keys } | Where-Object { $_ -like 'Compze.*' } | Sort-Object -Unique)
        foreach ($packageId in $packageIds) {
            $uses = @(foreach ($graph in $graphs) {
                if ($graph.Packages.ContainsKey($packageId)) {
                    [PSCustomObject]@{ Graph = $graph; Version = $graph.Packages[$packageId].Version; IsDirectReference = $graph.DirectPackageReferences.ContainsKey($packageId) }
                }
            })
            $isPinned = TestIsPinned $packageId
            $namedVersions = @(if ($isPinned) { GetCentralVersion $packageId } else { SortVersions @($uses | Where-Object IsDirectReference | ForEach-Object { $_.Version }) })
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
            return [PSCustomObject]@{ Version = $newestPending.Version; IsPending = $true; Manifest = $newestPending }
        }
        if (-not $newestPublished) { return $null }
        return [PSCustomObject]@{ Version = $newestPublished; IsPending = $false; Manifest = $null }
    }

    function TestIsOnlyOnSharedPublicFeed([string]$PackageId, [string]$Version) {
        return $sharedFeed.Versions[$PackageId] -contains $Version -and $versionsOnNuGetOrg[$PackageId] -notcontains $Version
    }

    function DescribeSharedFeedBinding([string]$PackageId, [string]$Version, $RaisedDependencies) {
        $versions = @{ $PackageId = $Version }
        foreach ($dependency in $RaisedDependencies) { $versions[$dependency.PackageId] = $dependency.RaisedTo }
        if (-not ($versions.Keys | Where-Object { TestIsOnlyOnSharedPublicFeed $_ $versions[$_] })) { return }

        # A release checks its own nupkgs together, even before nuget.org lists them. For everything it leaves
        # behind it checks nuget.org's version, which may have lagged the shared feed at the time.
        $uncertain = "The report cannot establish that the binding check tested these versions together. For packages outside its release it downloaded nuget.org's versions."
        $releaseCommit = $null
        foreach ($id in $versions.Keys) {
            $commit = git -C $script:CompzeRoot rev-parse --quiet --verify "refs/tags/$id/v$($versions[$id])^{commit}"
            if ($LASTEXITCODE -ne 0 -or ($releaseCommit -and $releaseCommit -ne $commit)) { return $uncertain }
            $releaseCommit = $commit
        }
        if (TestCheckedThePackagesAgainstEachOther $releaseCommit) {
            return "The binding check tested these versions together in the same release at $releaseCommit."
        }
        return $uncertain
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
        if (-not (TestIsNewestRelease $PackageId $Version)) { return "$PackageId $Version isn't its package's newest version" }
        $retirement = FindRetirement $PackageId
        return "Compze no longer builds $PackageId$(if ($retirement) { ", which $($retirement.ReplacedBy) replaced" })"
    }

    function FindRetirement([string]$PackageId) {
        # The record of the package's retirement, with ReplacedBy; $null for a package Compze still publishes.
        return $retiredPackages | Where-Object { $_.PackageId -eq $PackageId } | Select-Object -First 1
    }

    function TestIsOnlyInThePendingReleaseFeed([string]$PackageId, [string]$Version) {
        return ($publishedVersions[$PackageId] -notcontains $Version) -and
               @($pendingReleaseFeedPackages | Where-Object { $_.PackageId -eq $PackageId -and $_.Version -eq $Version }).Count -gt 0
    }

    function FormatVersions([string]$PackageId, $Versions) {
        return (@(foreach ($version in $Versions) {
            if ($versionsOnNuGetOrg[$PackageId] -contains $version) { $version }
            elseif ($sharedFeed.Versions[$PackageId] -contains $version) { "$version (shared feed)" }
            elseif (TestIsOnlyInThePendingReleaseFeed $PackageId $version) { "$version (pending)" }
            else { $version }
        })) -join ', '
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

    function GetCentralVersion([string]$PackageId) {
        # The version a Directory.Packages.props names for the package; $null when none does.
        return @($graphs | Where-Object { $_.CentralPackageVersions.ContainsKey($PackageId) } | ForEach-Object { $_.CentralPackageVersions[$PackageId] }) | Select-Object -First 1
    }

    function TestIsPinned([string]$PackageId) {
        # Whether the package's PackageVersion line sets its version wherever the solution gets it, as under transitive
        # pinning it does.
        return $usesTransitivePinningEverywhere -and [bool](GetCentralVersion $PackageId)
    }

    function FormatProjectNames($Graphs) {
        return (@($Graphs | ForEach-Object { $_.ProjectName } | Sort-Object -Unique)) -join ', '
    }

    function WriteOverview {
        $idWidth = ($usedPackages | ForEach-Object { $_.PackageId.Length } | Measure-Object -Maximum).Maximum
        $versionTexts = @{}
        foreach ($usedPackage in $usedPackages) {
            $shownVersions = if ($usedPackage.IsNamedBySolution) { $usedPackage.NamedVersions } else { $usedPackage.ResolvedVersions }
            $versionTexts[$usedPackage.PackageId] = FormatVersions $usedPackage.PackageId $shownVersions
        }
        $versionWidth = ($versionTexts.Values | ForEach-Object { $_.Length } | Measure-Object -Maximum).Maximum

        "The Compze packages $(Split-Path -Leaf $solutionPath) uses, as restored just now, and their newest versions:"
        ""
        foreach ($usedPackage in $usedPackages) {
            $newestRelease = $newestReleases[$usedPackage.PackageId]
            $retired = FindRetirement $usedPackage.PackageId
            $status = if ($retired) { "retired: replaced by $($retired.ReplacedBy)" }
                      elseif (-not $newestRelease) { "absent from the public feeds and this machine's pending-release feed" }
                      elseif ($upgradedPackageIds -contains $usedPackage.PackageId) { "-> $(FormatVersions $usedPackage.PackageId $newestRelease.Version)" }
                      elseif ([semver]$newestRelease.Version -gt [semver]$usedPackage.ResolvedVersions[-1]) { "$(FormatVersions $usedPackage.PackageId $newestRelease.Version) is out" }
                      else { "newest" }
            $reference = if ($usedPackage.IsReferencedDirectly) { "referenced directly" }
                         elseif ($usedPackage.IsPinned) { "pinned in Directory.Packages.props" }
                         else { "only through other packages" }
            $differentVersions = if ($usedPackage.ResolvedVersions.Count -gt 1) { "; projects resolve different versions, see below" } else { "" }
            "  {0}  {1}  {2}; {3}{4}" -f $usedPackage.PackageId.PadRight($idWidth), $versionTexts[$usedPackage.PackageId].PadRight($versionWidth), $status, $reference, $differentVersions
        }
        if ($restore.ProjectsWithoutRestoreOutput.Count -gt 0) {
            ""
            "These projects of the solution have no restore output in obj/, so the report leaves them out: $($restore.ProjectsWithoutRestoreOutput -join ', ')."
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
            "No package the solution names a version for has a newer version."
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
            "Central package management with transitive pinning: every project gets the version Directory.Packages.props names for each package listed there, also where it gets the package only through other packages."
        } elseif ($usesCentralPackageManagementEverywhere) {
            "Central package management without transitive pinning: Directory.Packages.props sets the versions of the packages a project references directly, but a project that gets a package only through other packages gets the lowest version they allow, which is often older than the one named. Turn on transitive pinning, in Directory.Packages.props:"
            ""
            "  <CentralPackageTransitivePinningEnabled>true</CentralPackageTransitivePinningEnabled>"
            ""
            "Every project then gets the version Directory.Packages.props names and builds against it, and a restore that would need a newer version fails with NuGet's package-downgrade error (NU1109), where without pinning the mismatch shows only when the code runs."
        } else {
            "Each project names its own package versions, without central package management, so projects can reference different versions of a package, and get different ones through other packages. Central package management with transitive pinning gives every project the one version a Directory.Packages.props names: https://learn.microsoft.com/nuget/consume-packages/central-package-management#transitive-pinning"
        }
        if ($usesCentralPackageManagementEverywhere) {
            $packagesNoLineNames = @($usedPackages | Where-Object { -not (GetCentralVersion $_.PackageId) } | ForEach-Object { $_.PackageId })
            if ($packagesNoLineNames.Count -gt 0) {
                ""
                "No PackageVersion line names these Compze packages, which the solution gets only through other packages, so transitive pinning can't set their versions: $($packagesNoLineNames -join ', '). Add a line for each to pin it."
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
            $isHeldBackThroughOtherPackages = $false
            $isReferencedDirectlyAtAnOlderVersion = $false
            foreach ($olderVersion in @($usedPackage.ResolvedVersions | Select-Object -SkipLast 1)) {
                $chains = @($usedPackage.Uses | Where-Object Version -eq $olderVersion | ForEach-Object {
                    [PSCustomObject]@{ Graph = $_.Graph; Chain = Find-DependencyChain -Graph $_.Graph -PackageId $usedPackage.PackageId }
                })
                foreach ($holding in @($chains | Group-Object { if ($_.Chain.Holder) { "$($_.Chain.Holder.Name) $($_.Chain.Holder.Version)" } else { "" } })) {
                    $holder = $holding.Group[0].Chain.Holder
                    $cause = if (-not $holder) { $isReferencedDirectlyAtAnOlderVersion = $true; "referenced directly" }
                             elseif ($holder.IsProject) { $isReferencedDirectlyAtAnOlderVersion = $true; "referenced directly by (project) $($holder.Name)" }
                             else { $isHeldBackThroughOtherPackages = $true; $holdersBuiltAgainstAnOlderVersion += $holder; "only through other packages, held there by $($holder.Name) $($holder.Version), which requires it" }
                    "  $olderVersion in $(FormatProjectNames @($holding.Group | ForEach-Object { $_.Graph })): $cause."
                    "    $((@($holding.Group | Sort-Object { $_.Chain.Links.Count }, { $_.Graph.ProjectName }))[0].Chain.Text)"
                }
            }
            if ($isReferencedDirectlyAtAnOlderVersion) {
                "  Raise those direct references to $newerVersion."
            }
            if ($isHeldBackThroughOtherPackages) {
                $centralVersion = GetCentralVersion $usedPackage.PackageId
                if ($usesTransitivePinningEverywhere) {
                    "  No PackageVersion line names it, so transitive pinning can't raise it: add one, at $newerVersion or newer."
                } elseif ($usesCentralPackageManagementEverywhere -and $centralVersion) {
                    "  Transitive pinning would give these projects $centralVersion, the version Directory.Packages.props names."
                } elseif ($usesCentralPackageManagementEverywhere) {
                    "  Add a PackageVersion line for it and turn on transitive pinning, or reference it directly in those projects."
                } else {
                    "  A direct reference to $newerVersion raises it in those projects; central package management with transitive pinning would in all of them."
                }
                foreach ($holder in @($holdersBuiltAgainstAnOlderVersion | Where-Object { $_.Name -like 'Compze.*' } | Sort-Object Name, Version -Unique)) {
                    $binding = DescribeSharedFeedBinding $holder.Name $holder.Version @(@{ PackageId = $usedPackage.PackageId; RaisedTo = $newerVersion })
                    if ($binding) {
                        "  Where $($holder.Name) $($holder.Version) runs beside $($usedPackage.PackageId) $newerVersion, it runs against a version it wasn't built against. $binding"
                        continue
                    }
                    # bug: calls a pair unchecked that a release did check, when the holder was its package's newest
                    #   version as the newer version was released, and isn't any more: that release checked the version
                    #   of the holder it had. WriteLeftBehind reads that at the release's build commit (FindBuildCommit,
                    #   ReadProjectAtRevision); this should too, from the newer version's manifest.
                    $whyUnchecked = @(foreach ($pairedVersion in @(@{ PackageId = $holder.Name; Version = $holder.Version }, @{ PackageId = $usedPackage.PackageId; Version = $newerVersion })) {
                        if (-not (TestIsCheckedByEveryRelease $pairedVersion.PackageId $pairedVersion.Version)) { DescribeWhyEveryReleaseDoesNotCheck $pairedVersion.PackageId $pairedVersion.Version }
                    })
                    if ($whyUnchecked.Count -eq 0) {
                        "  Where $($holder.Name) $($holder.Version) runs beside $($usedPackage.PackageId) $newerVersion, it runs against a version it wasn't built against. Compze's release checked that pair: it checks the newest version of every Compze package against the newest of every other, and both are."
                    } else {
                        "  Where $($holder.Name) $($holder.Version) runs beside $($usedPackage.PackageId) $newerVersion, it runs against a version it wasn't built against, and no Compze release has checked that pair: $($whyUnchecked -join ' and ')."
                    }
                }
                "  The projects that resolve an older version build against it: where their own code uses $($usedPackage.PackageId) and runs beside $newerVersion, nothing has checked it."
            }
        }
    }

    function TestIsRaisedByTheUpgrade($Graph, $UsedPackage) {
        # Whether raising the version the solution names for the package raises it in the graph: everywhere it is pinned,
        # and otherwise when the project references it directly, or through a project that does.
        $PackageId = $UsedPackage.PackageId
        if ($UsedPackage.IsPinned) { return $Graph.Packages.ContainsKey($PackageId) }
        if ($Graph.DirectPackageReferences.ContainsKey($PackageId)) { return $true }
        return @($Graph.Projects.Values | Where-Object { $_.Dependencies.ContainsKey($PackageId) }).Count -gt 0
    }

    function WriteUpgrade($UsedPackage, $NewestRelease) {
        $packageId = $UsedPackage.PackageId
        $fromVersion = $UsedPackage.NamedVersions[0]
        $manifest = if ($NewestRelease.Manifest) { $NewestRelease.Manifest }
                    elseif (TestIsOnlyOnSharedPublicFeed $packageId $NewestRelease.Version) { Read-SharedReleaseFeedPackageManifest $sharedFeed $packageId $NewestRelease.Version }
                    else { Read-NuGetOrgPackageManifest -PackageId $packageId -Version $NewestRelease.Version }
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
        if ($leftBehind.Count -gt 0) {
            WriteLeftBehind $leftBehind $packageId $NewestRelease $manifest
        }

        ""
        $revision = if ($manifest.RepositoryCommit) { $manifest.RepositoryCommit } else { "$packageId/v$($NewestRelease.Version)" }
        WriteChanges $packageId $fromVersion $NewestRelease.Version $revision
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
        $raisedVersions = [ordered]@{ $UsedPackage.PackageId = $NewVersion }
        foreach ($dependency in $UpgradedAlong) { $raisedVersions[$dependency.PackageId] = $dependency.Floor }
        $leftBehind = [ordered]@{}
        foreach ($graph in $graphs) {
            $raisedInTheGraph = @($raisedVersions.Keys | Where-Object {
                if ($_ -eq $UsedPackage.PackageId) { $RaisedGraphs -contains $graph }
                else { $graph.Packages.ContainsKey($_) -and [semver]$graph.Packages[$_].Version -lt [semver]$raisedVersions[$_] -and (($RaisedGraphs -contains $graph) -or (TestIsPinned $_)) }
            })
            if ($raisedInTheGraph.Count -eq 0) { continue }
            foreach ($packageId in @($graph.Packages.Keys | Where-Object { $_ -like 'Compze.*' -and -not $raisedVersions.Contains($_) })) {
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

    function WriteLeftBehind($LeftBehind, [string]$UpgradedPackageId, $NewestRelease, $Manifest) {
        # What Compze's release checked of each package left behind, read at the commit it built the upgrade's version from:
        # the release's own versions of the other packages, and the internals each grants (InternalsVisibleTo). The
        # versions the upgrade brings along are that commit's too, since its dependency floors are the versions its
        # dependencies had when it was packed.
        $theRelease = "The release of $UpgradedPackageId $($NewestRelease.Version)"
        ""
        "Leaves behind these Compze packages of the solution, built against older versions of what it raises. Compze checks the packages in each release together with nuget.org's newest versions of the packages it leaves behind:"
        $buildCommit = FindBuildCommit $UpgradedPackageId $NewestRelease.Version $Manifest
        if (-not $buildCommit) {
            foreach ($package in $LeftBehind) { "  $(DescribeBuiltAgainst $package)." }
            "  The report can't tell which commit built $UpgradedPackageId $($NewestRelease.Version): its package names none, and this Compze checkout has no tag $UpgradedPackageId/v$($NewestRelease.Version). So it can't tell which of them may use the internals of what it raises, nor whether a Compze release checked them beside it."
            return
        }
        $releaseCheckedThePackagesAgainstEachOther = TestCheckedThePackagesAgainstEachOther $buildCommit
        ReadProjectsAtRevision @($LeftBehind | ForEach-Object { $_.PackageId; @($_.RaisedDependencies.Keys) }) $buildCommit
        $checked = @()
        foreach ($package in $LeftBehind) {
            $raisedDependencies = @($package.RaisedDependencies.Values)
            $atTheRelease = ReadProjectAtRevision $package.PackageId $buildCommit
            # A version released since Compze's packages require exact versions of the packages whose internals they use
            # says so itself: no need to infer it from the grants.
            $requiredExactly = @($raisedDependencies | Where-Object { $package.ExactVersionDependencies -contains $_.PackageId } | ForEach-Object { "$($_.PackageId) $($_.BuiltAgainst)" })
            if ($requiredExactly.Count -gt 0) {
                "  REQUIRES EXACT VERSIONS: $(DescribeBuiltAgainst $package). It requires exactly $(JoinWithAnd $requiredExactly), whose internals it uses. With the upgrade, NuGet warns about it (NU1608), or refuses it (NU1107) where a project doesn't reference them directly, and it breaks at run time."
                "    $(DescribeVersionThatPairs $package $atTheRelease $theRelease $releaseCheckedThePackagesAgainstEachOther)"
                continue
            }
            $grantingItsInternals = @($raisedDependencies | Where-Object { (ReadRaisedProjectAtItsBuild $_.PackageId $buildCommit).InternalsVisibleTo -contains $package.PackageId } | ForEach-Object { $_.PackageId })
            $internals = if ($grantingItsInternals.Count -gt 0) { "may use the internals of $(JoinWithAnd $grantingItsInternals) (InternalsVisibleTo)" } else { $null }
            $binding = DescribeSharedFeedBinding $package.PackageId $package.Version $raisedDependencies
            if ($binding) {
                "  $(DescribeBuiltAgainst $package), running beside $(DescribeRaisedTo $package)$(if ($internals) { ", $internals" }). $binding"
                continue
            }
            $releaseHadThisVersion = $atTheRelease -and [semver]$atTheRelease.Version -eq [semver]$package.Version
            # Checked by the release, when it had this version; or by every release since the post-release binding check,
            # which matters for a release from before it.
            $everyReleaseChecksThem = (TestIsCheckedByEveryRelease $package.PackageId $package.Version) -and
                                      @($raisedDependencies | Where-Object { -not (TestIsCheckedByEveryRelease $_.PackageId $_.RaisedTo) }).Count -eq 0
            if (($releaseHadThisVersion -and $releaseCheckedThePackagesAgainstEachOther) -or $everyReleaseChecksThem) {
                $checked += "$($package.PackageId) $(FormatVersions $package.PackageId @($package.Version))$(if ($internals) { ", which $internals" })"
                continue
            }
            if ($internals) {
                "  UNCHECKED, ON INTERNALS: $(DescribeBuiltAgainst $package), $internals, and no Compze release checked it beside $(DescribeRaisedTo $package). Expect it to fail at run time."
            } else {
                "  Unchecked, on public API only: $(DescribeBuiltAgainst $package), and no Compze release checked it beside $(DescribeRaisedTo $package)."
            }
            "    $(DescribeVersionThatPairs $package $atTheRelease $theRelease $releaseCheckedThePackagesAgainstEachOther)"
        }
        if ($checked.Count -gt 0) {
            "  Checked beside it by Compze's release, at the versions the solution has: $($checked -join '; ')."
        }
    }

    function DescribeVersionThatPairs($PackageLeftBehind, $ProjectAtTheRelease, [string]$TheRelease, [bool]$ReleaseCheckedThePackagesAgainstEachOther) {
        # The version of a package left behind, and no release checked, that pairs with the upgrade: the one the release
        # of the upgrade's version had.
        $retirement = FindRetirement $PackageLeftBehind.PackageId
        if ($retirement) { return "It is retired, replaced by $($retirement.ReplacedBy), and no Compze release checks it any more: replace it." }
        if (-not $ProjectAtTheRelease) { return "$TheRelease had no project $($PackageLeftBehind.PackageId), so the report knows no version of it that pairs with the upgrade." }
        $versionAtTheRelease = FormatVersions $PackageLeftBehind.PackageId @($ProjectAtTheRelease.Version)
        $binding = DescribeSharedFeedBinding $PackageLeftBehind.PackageId $ProjectAtTheRelease.Version $PackageLeftBehind.RaisedDependencies.Values
        if ($binding) { return "$TheRelease had $($PackageLeftBehind.PackageId) at $versionAtTheRelease. $binding" }
        if ([semver]$ProjectAtTheRelease.Version -eq [semver]$PackageLeftBehind.Version) { return "$TheRelease had it at this version, but came before Compze's releases checked the packages against each other." }
        if ($ReleaseCheckedThePackagesAgainstEachOther) { return "$TheRelease checked it at ${versionAtTheRelease}: upgrade it to that version too." }
        return "$TheRelease had it at $versionAtTheRelease, though it came before Compze's releases checked the packages against each other: upgrade it to that version too."
    }

    function DescribeBuiltAgainst($PackageLeftBehind) {
        return "$($PackageLeftBehind.PackageId) $(FormatVersions $PackageLeftBehind.PackageId @($PackageLeftBehind.Version)), built against $(JoinWithAnd @($PackageLeftBehind.RaisedDependencies.Values | ForEach-Object { "$($_.PackageId) $($_.BuiltAgainst)" }))"
    }

    function DescribeRaisedTo($PackageLeftBehind) {
        return JoinWithAnd @($PackageLeftBehind.RaisedDependencies.Values | ForEach-Object { "$($_.PackageId) $(FormatVersions $_.PackageId @($_.RaisedTo))" })
    }

    function FindBuildCommit([string]$PackageId, [string]$Version, $Manifest) {
        # The commit Compze built the version from: the one its package records, or, for an older release that predates
        # the record, its release tag. The record comes first because two release tags sit on a later commit than the
        # one built: Compze.Internals.SystemCE/v0.13.0-internal and Compze.Sql.Common/v0.8.0-alpha, on 81f775b23, where
        # 9f1109e17 built them. $null when this Compze checkout has neither.
        $revision = if ($Manifest.RepositoryCommit) { $Manifest.RepositoryCommit } else { "$PackageId/v$Version" }
        git -C $script:CompzeRoot rev-parse --verify --quiet "$revision^{commit}" | Out-Null
        if ($LASTEXITCODE -ne 0) { return $null }
        return $revision
    }

    function TestCheckedThePackagesAgainstEachOther([string]$BuildCommit) {
        # Whether a release from the commit ran the post-release binding check (.github/scripts/PostReleaseBindingCheck),
        # which checks the newest version of every Compze package against the newest of every other: the releases from
        # 2026-11-12 on.
        if (-not $releasesThatCheckedThePackagesAgainstEachOther.ContainsKey($BuildCommit)) {
            git -C $script:CompzeRoot cat-file -e "${BuildCommit}:.github/scripts/Invoke-PostReleaseBindingCheck.ps1" 2>$null
            $releasesThatCheckedThePackagesAgainstEachOther[$BuildCommit] = $LASTEXITCODE -eq 0
        }
        return $releasesThatCheckedThePackagesAgainstEachOther[$BuildCommit]
    }

    function ReadRaisedProjectAtItsBuild([string]$PackageId, [string]$BuildCommit) {
        # A raised package's project, which the commit that built the upgrade has: the upgraded package was built from it,
        # and what it brings along are the versions its dependencies had there.
        $project = ReadProjectAtRevision $PackageId $BuildCommit
        if (-not $project) { throw "C-Get-CompzeUpgradeReport: the Compze checkout has no src/$PackageId/$PackageId.csproj at $BuildCommit, though the package was built there or the upgrade depends on it there." }
        return $project
    }

    function ReadProjectAtRevision([string]$PackageId, [string]$Revision) {
        # A package's project at a revision of the Compze checkout, as an object with Version and InternalsVisibleTo: the
        # assemblies it grants its internals to, which Compze's projects name in their csproj, each as its package is
        # named. $null when Compze had no such project then.
        ReadProjectsAtRevision @($PackageId) $Revision
        return $projectsAtRevisions["$PackageId@$Revision"]
    }

    function ReadProjectsAtRevision($PackageIds, [string]$Revision) {
        # Reads, for ReadProjectAtRevision, the projects it hasn't read yet at the revision, all through one git process:
        # one for each would cost more than the rest of the report. Each once, since the upgrades the report offers often
        # come from one release.
        $unread = @($PackageIds | Sort-Object -Unique | Where-Object { -not $projectsAtRevisions.ContainsKey("$_@$Revision") })
        if ($unread.Count -eq 0) { return }
        $files = Read-CompzeFilesAtRevision -Revision $Revision -Path @($unread | ForEach-Object { "src/$_/$_.csproj" })
        foreach ($packageId in $unread) {
            $projectLines = $files["src/$packageId/$packageId.csproj"]
            $projectsAtRevisions["$packageId@$Revision"] = if ($null -eq $projectLines) { $null } else {
                [xml]$project = $projectLines -join "`n"
                [PSCustomObject]@{
                    Version            = $project.SelectSingleNode('//Version').InnerText.Trim()
                    InternalsVisibleTo = @($project.SelectNodes('//InternalsVisibleTo[@Include]') | ForEach-Object { $_.GetAttribute('Include') })
                }
            }
        }
    }

    function JoinWithAnd($Texts) {
        $all = @($Texts)
        if ($all.Count -le 1) { return $all -join '' }
        return "$($all[0..($all.Count - 2)] -join ', ') and $($all[-1])"
    }

    function DescribeWhatToRaise($Dependency, [string]$UpgradedPackageId) {
        $centralVersion = GetCentralVersion $Dependency.PackageId
        if ($usesCentralPackageManagementEverywhere -and $centralVersion -and [semver]$centralVersion -lt [semver]$Dependency.Floor) {
            if ($usesTransitivePinningEverywhere) {
                return "Directory.Packages.props pins it at ${centralVersion}: raise that line too, or the restore fails with NuGet's package-downgrade error (NU1109)."
            }
            if ($Dependency.RaisedGraphsReferencingItOlder.Count -gt 0) {
                return "Directory.Packages.props names it at $centralVersion, and projects that use $UpgradedPackageId reference it directly: $(FormatProjectNames $Dependency.RaisedGraphsReferencingItOlder). Raise that line too, or their restore fails with NuGet's package-downgrade error (NU1605)."
            }
            if ($Dependency.OtherGraphsReferencingItOlder.Count -gt 0) {
                return "Directory.Packages.props names it at $centralVersion for projects that don't use ${UpgradedPackageId}: $(FormatProjectNames $Dependency.OtherGraphsReferencingItOlder). Raise that line too: where their code runs beside $UpgradedPackageId, it would run against a newer version than it was built against."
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

    function WriteChanges([string]$PackageId, [string]$FromVersion, [string]$Version, [string]$Revision) {
        if ((Get-PackageIdsPublishedFromOtherRepositories) -contains $PackageId) {
            "$PackageId is published from its own repository, so its changelog is there, not in Compze's."
            return
        }
        $changelogPath = "src/$PackageId/CHANGELOG.md"
        $changelogLines = Read-CompzeFileAtRevision -Revision $Revision -Path $changelogPath
        if ($null -eq $changelogLines) {
            "The Compze checkout has no $changelogPath at $Revision, so the report can't show what changed."
            return
        }
        "Its changelog from $FromVersion to $Version, as released:"
        foreach ($section in @(GetChangelogSections $changelogLines | Where-Object { ([semver]$_.Version -gt [semver]$FromVersion) -and ([semver]$_.Version -le [semver]$Version) })) {
            ""
            "## $($section.Version)"
            ""
            if ($section.Content) { $section.Content } else { "(no entry)" }
        }
    }

    $solutionPath = FindSolution
    $restore = Read-SolutionRestoreGraphs -SolutionPath $solutionPath
    $graphs = @($restore.Graphs)
    $usesCentralPackageManagementEverywhere = @($graphs | Where-Object { -not $_.UsesCentralPackageManagement }).Count -eq 0
    $usesTransitivePinningEverywhere = @($graphs | Where-Object { -not $_.UsesTransitivePinning }).Count -eq 0
    $usedPackages = @(GetCompzePackagesUsed)
    if ($usedPackages.Count -eq 0) {
        "$solutionPath uses no Compze packages."
        return
    }

    $fetchResult = git -C $script:CompzeRoot fetch --all --tags --quiet 2>&1
    if ($LASTEXITCODE -ne 0) {
        Write-Warning "Could not fetch the Compze checkout's latest release tags, so the changelogs of the newest releases may be missing from the report.`n$fetchResult"
    }

    $retiredPackages = @(Get-RetiredNuGetPackageIds)
    $pendingReleaseFeedPackages = @(Get-PendingReleaseFeedPackages)
    # Read the shared feed first. Anything pruned while the report runs is already available on nuget.org.
    $sharedFeed = Read-SharedReleaseFeed
    $packageIds = @(@($usedPackages.PackageId) + @($pendingReleaseFeedPackages | ForEach-Object PackageId) + @($sharedFeed.Versions.Keys | Where-Object { $_ -like 'Compze.*' }) | Sort-Object -Unique)
    $versionsOnNuGetOrg = Get-NuGetOrgRestorableVersions -PackageId $packageIds
    $publishedVersions = @{}
    foreach ($id in $packageIds) {
        $publishedVersions[$id] = @(SortVersions (@($versionsOnNuGetOrg[$id]) + @($sharedFeed.Versions[$id]) | Where-Object { $_ }))
    }
    $newestReleases = @{}
    foreach ($usedPackage in $usedPackages) {
        $newestRelease = FindNewestRelease $usedPackage.PackageId
        if ($newestRelease) { $newestReleases[$usedPackage.PackageId] = $newestRelease }
    }
    $projectsAtRevisions = @{}
    $releasesThatCheckedThePackagesAgainstEachOther = @{}
    $upgrades = @($usedPackages | Where-Object { $_.IsNamedBySolution -and $newestReleases.ContainsKey($_.PackageId) -and [semver]$newestReleases[$_.PackageId].Version -gt [semver]$_.NamedVersions[0] })
    $upgradedPackageIds = @($upgrades | ForEach-Object { $_.PackageId })

    WriteOverview
    WriteHowTheSolutionSetsItsVersions
    WriteDifferentVersions
    foreach ($upgradedPackage in $upgrades) { WriteUpgrade $upgradedPackage $newestReleases[$upgradedPackage.PackageId] }
}
