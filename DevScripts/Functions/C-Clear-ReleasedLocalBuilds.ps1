# NOTE: Scripts that make changes should NOT log everything they do. They should only write output if something goes wrong.
function C-Clear-ReleasedLocalBuilds {
    <#
    .SYNOPSIS
    Puts the published build in the place of every local build of a Compze package version a release has published, in the NuGet global packages folder, and removes the version from the pending-release feed

    .DESCRIPTION
    A local build is a package packed on this machine rather than by the release workflow: a version published to the
    pending-release feed (C-Publish-ToPendingReleaseFeed), or one a Compze restore extracted from nupkgs/ after
    C-Pack -CI or C-SimulateRelease packed the real versions. Once a release has published the version, this machine
    should run the published build like every other machine does. But the NuGet global packages folder keeps serving the
    first copy of a version any restore extracted, so without this the local build would stay in use for good: the same
    version number with different content, as when a Compze package seemed to be built from the wrong commit
    (2026-07-25).

    A version is published once a public feed has it: the shared feed, minutes after its release's merge, or nuget.org.
    Both serve the same build, which the release packed once (.github/scripts/lib/PublicFeeds.ps1).

    For each published version this:
    - puts the published build in the place of the local build in the global packages folder (an entry whose
      .nupkg.metadata names a local folder as its source). It never just deletes the local build: a build between its
      restore and its compile would find its files gone (Switch-ReleasedLocalBuildToPublishedBuild says how);
    - removes the version from the pending-release feed, so no restore can extract the local build again;
    - warns when the feed's build came from a commit whose src/<PackageId> differs from that of the published build:
      then what ran on this machine was not what shipped. (Older releases record no commit; then it says it cannot tell.)

    A local build in use (open or memory-mapped by a build server, the IDE or NCrunch) is left entirely as it is, and
    reported, to be cleared on a later run.

    Reports each local trial build in one line with its label, number, package count and source commit. Also
    reports each version pending a real release that no release has published yet. Writes nothing when
    there is nothing to clear or report, so a user-level SessionStart hook runs it in every Claude session on this machine.

    .EXAMPLE
    C-Clear-ReleasedLocalBuilds
    #>
    [CmdletBinding()]
    [Diagnostics.CodeAnalysis.SuppressMessageAttribute('PSUseApprovedVerbs', '')]
    param()

    # Stop at the first error, inherited by every function this calls: a failed lookup must never read as
    # "no release has published it" or "a release has published it", and carry on deleting or publishing on that misreading.
    $ErrorActionPreference = 'Stop'

    $globalPackagesDirectory = Get-NuGetGlobalPackagesDirectory
    $trialBuilds = @{}
    $feedPackages = @(foreach ($package in Get-PendingReleaseFeedPackages) {
        $trial = Get-TrialBuildIdentity $package.Version
        if ($trial) {
            $build = "$($trial.Label).$($trial.Number) (commit $($package.RepositoryCommit.Substring(0, 9)))"
            $trialBuilds[$build]++
        } else { $package }
    })
    foreach ($build in $trialBuilds.Keys | Sort-Object) {
        $packages = if ($trialBuilds[$build] -eq 1) { 'package' } else { 'packages' }
        Write-Host "Trial build $build has $($trialBuilds[$build]) $packages in the pending-release feed."
    }
    $feedVersions = @($feedPackages | ForEach-Object { "$($_.PackageId)/$($_.Version)".ToLowerInvariant() })
    $otherLocalBuilds = @(Get-CompzeLocalBuildsInGlobalPackages -GlobalPackagesDirectory $globalPackagesDirectory |
                          Where-Object { -not (Get-TrialBuildIdentity $_.Version) -and $feedVersions -notcontains "$($_.PackageId)/$($_.Version)".ToLowerInvariant() })
    if ($feedPackages.Count -eq 0 -and $otherLocalBuilds.Count -eq 0) { return }

    $publishedVersions = Get-PublishedVersions -PackageId @(@($feedPackages) + @($otherLocalBuilds) | ForEach-Object { $_.PackageId })
    $released = @(@($feedPackages) + @($otherLocalBuilds) | Where-Object { $publishedVersions[$_.PackageId] -contains $_.Version.ToLowerInvariant() })
    $toSwitch = @($released | Where-Object { Test-IsLocalBuildInGlobalPackages -GlobalPackagesDirectory $globalPackagesDirectory -PackageId $_.PackageId -Version $_.Version })

    # Beside the global packages folder, so that a restored version's folder is renamed into it on the same volume.
    $staging = Join-Path (Split-Path $globalPackagesDirectory -Parent) ".compze-published-builds-$([guid]::NewGuid().ToString('N'))"
    try {
        $publishedBuilds = if ($toSwitch.Count -gt 0) { Restore-PublishedBuilds -Packages $toSwitch -Directory $staging } else { @{} }

        foreach ($package in $feedPackages) {
            $packageVersion = "$($package.PackageId) $($package.Version)"
            if ($publishedVersions[$package.PackageId] -notcontains $package.Version.ToLowerInvariant()) {
                Write-Host ("$packageVersion is in the pending-release feed (built from $($package.RepositoryCommit.Substring(0, 9))) and no release has published it: " +
                            "this machine restores the local build, and a commit referencing it fails CI elsewhere until a release publishes it.")
                continue
            }

            $releasedFrom = (Read-PublishedPackageManifest -PackageId $package.PackageId -Version $package.Version).RepositoryCommit
            if (-not $releasedFrom) {
                Write-Warning "$packageVersion as published records no build commit, so whether the local build run on this machine matched it cannot be checked."
            } elseif (Test-PackageSourceChangedBetweenCommits -PackageId $package.PackageId -FromCommit $package.RepositoryCommit -ToCommit $releasedFrom) {
                Write-Warning ("$packageVersion as run on this machine was built from $($package.RepositoryCommit.Substring(0, 9)), but the published build from $($releasedFrom.Substring(0, 9)), " +
                               "and src/$($package.PackageId) differs between them: what was tested here against the local build is not what shipped.")
            }
            if (-not (Switch-ReleasedLocalBuildToPublishedBuild -GlobalPackagesDirectory $globalPackagesDirectory -PackageId $package.PackageId -Version $package.Version -PublishedBuilds $publishedBuilds)) { continue }
            Remove-Item -LiteralPath $package.NupkgPath
            Write-Host "$packageVersion is published: removed it from the pending-release feed, and the NuGet global packages folder holds the published build of it now."
        }

        foreach ($localBuild in $otherLocalBuilds) {
            if ($publishedVersions[$localBuild.PackageId] -notcontains $localBuild.Version.ToLowerInvariant()) { continue }
            if (-not (Switch-ReleasedLocalBuildToPublishedBuild -GlobalPackagesDirectory $globalPackagesDirectory -PackageId $localBuild.PackageId -Version $localBuild.Version -PublishedBuilds $publishedBuilds)) { continue }
            Write-Host ("$($localBuild.PackageId) $($localBuild.Version) is published, but the NuGet global packages folder held a local build of it (extracted from $($localBuild.Source)): " +
                        "put the published build in its place.")
        }
    } finally {
        if (Test-Path -LiteralPath $staging) { Remove-Item -LiteralPath $staging -Recurse -Force }
    }
}
