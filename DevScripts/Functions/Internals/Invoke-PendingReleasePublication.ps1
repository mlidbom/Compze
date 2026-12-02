function Invoke-PendingReleasePublication {
    [CmdletBinding()]
    param([switch]$Replace, [string]$TrialVersionSuffix, [scriptblock]$RecordTrialNumber)

    $ErrorActionPreference = 'Stop'
    $uncommittedChanges = @(git -C $script:CompzeRoot status --porcelain)
    if ($uncommittedChanges.Count -gt 0) {
        Write-Warning "The checkout has $($uncommittedChanges.Count) uncommitted changes, which are not published: it publishes what HEAD holds."
    }

    Update-CompzeReleaseTags

    Invoke-InCleanWorktreeOfHead {
        if ($TrialVersionSuffix) {
            $trial = Set-PackageReleaseVersions -TrialVersionSuffix $TrialVersionSuffix
            if (-not $trial) { return }
        }
        . (Join-Path $script:CompzeRoot ".github/scripts/lib/UnreleasedChanges.ps1")
        $unacknowledgedUnreleasedChanges = @(GetUnacknowledgedUnreleasedChanges)
        if ($unacknowledgedUnreleasedChanges.Count -gt 0) {
            throw "C-Publish-ToPendingReleaseFeed refuses, and published nothing: $(FormatUnreleasedChangesRefusal $unacknowledgedUnreleasedChanges)"
        }

        C-Pack -CI

        $nupkgsDirectory = Join-Path $script:CompzeRoot "nupkgs"
        if ($TrialVersionSuffix) {
            Set-ReleaseDependencyLines $trial.AwaitingRelease
            Write-ChangelogSectionsIntoPackages -NupkgsDirectory $nupkgsDirectory
        }
        Push-Location $script:CompzeRoot
        try {
            $packagesToRelease = @(& (Join-Path $script:CompzeRoot ".github/scripts/Get-PackagesToRelease.ps1") -NupkgsPath $nupkgsDirectory)
            $selectionExitCode = $LASTEXITCODE
        } finally {
            Pop-Location
        }
        if ($selectionExitCode -ne 0) {
            throw "C-Publish-ToPendingReleaseFeed: the release would refuse these packages (see above), so nothing was published."
        }
        if ($packagesToRelease.Count -eq 0) {
            Write-Host "Nothing to publish: every packed version already has a release tag."
            return
        }
        if ($TrialVersionSuffix -and @($packagesToRelease | Where-Object { -not $_.Version.EndsWith($TrialVersionSuffix) }).Count) {
            throw "The trial includes a version outside $TrialVersionSuffix. Nothing was published."
        }

        $restorableOnNuGetOrg = Get-NuGetOrgRestorableVersions -PackageId @($packagesToRelease | ForEach-Object { $_.PackageName })
        $alreadyOnNuGetOrg = @($packagesToRelease | Where-Object { $restorableOnNuGetOrg[$_.PackageName] -contains $_.Version.ToLowerInvariant() })
        if ($alreadyOnNuGetOrg.Count -gt 0) {
            throw ("C-Publish-ToPendingReleaseFeed: nuget.org already has $(($alreadyOnNuGetOrg | ForEach-Object { "$($_.PackageName) $($_.Version)" }) -join ', '), " +
                   "but no release tag exists for it: a release likely crashed after pushing (C-SimulateRelease's summary shows it as TAG MISSING). Nothing was published.")
        }

        Push-Location $script:CompzeRoot
        try {
            & (Join-Path $script:CompzeRoot ".github/scripts/Invoke-PostReleaseBindingCheck.ps1") -NupkgsPath $nupkgsDirectory
            $bindingCheckExitCode = $LASTEXITCODE
        } finally {
            Pop-Location
        }
        if ($bindingCheckExitCode -ne 0) {
            throw "C-Publish-ToPendingReleaseFeed: the release would refuse these versions, since Compze packages would fail at runtime against each other (see above). Nothing was published."
        }

        # Decide for every package before publishing any, so a refusal publishes nothing.
        $feedDirectory = Initialize-PendingReleaseFeed
        $headCommit = git -C $script:CompzeRoot rev-parse HEAD
        $publications = @(foreach ($package in $packagesToRelease) {
            $nupkgFileName = "$($package.PackageName).$($package.Version).nupkg"
            $publishedNupkg = Join-Path $feedDirectory $nupkgFileName
            $packedNupkg = Join-Path $nupkgsDirectory $nupkgFileName
            $publishedFrom = if (Test-Path -LiteralPath $publishedNupkg) { (Read-PackageManifest -NupkgPath $publishedNupkg).RepositoryCommit } else { $null }
            $isNew = -not $publishedFrom
            if ($TrialVersionSuffix -and -not $isNew) { throw "$publishedNupkg already exists. Nothing was published." }
            # A package that uses another's internals was built against that package's source too.
            $sourcesBuiltFrom = @($package.PackageName) + @((Read-PackageManifest -NupkgPath $packedNupkg).CompzeExactVersionDependencies.Keys)
            $changedSources = @(if (-not $isNew) { $sourcesBuiltFrom | Where-Object { Test-PackageSourceChangedBetweenCommits -PackageId $_ -FromCommit $publishedFrom -ToCommit $headCommit } })
            [PSCustomObject]@{
                Package        = $package
                PackedNupkg    = $packedNupkg
                PublishedNupkg = $publishedNupkg
                PublishedFrom  = $publishedFrom
                IsNew          = $isNew
                IsChanged      = $changedSources.Count -gt 0
                ChangedSources = $changedSources
            }
        })

        $refused = @($publications | Where-Object { $_.IsChanged -and -not $Replace })
        if ($refused.Count -gt 0) {
            throw ("C-Publish-ToPendingReleaseFeed: a version published here must be the code that ships, and " +
                   "$(($refused | ForEach-Object { "$(($_.ChangedSources | ForEach-Object { "src/$_" }) -join ' and ') changed since commit $($_.PublishedFrom.Substring(0, 9)) published $($_.Package.PackageName) $($_.Package.Version) here" }) -join '; '). " +
                   "Bump the version, or rerun with -Replace to replace the published build on this machine. Nothing was published.")
        }

        $replacements = @($publications | Where-Object { $_.IsChanged })
        if ($replacements.Count -gt 0) {
            $globalPackagesDirectory = Get-NuGetGlobalPackagesDirectory
            foreach ($replacement in $replacements) {
                if (-not (Remove-NuGetGlobalPackagesEntry -GlobalPackagesDirectory $globalPackagesDirectory -PackageId $replacement.Package.PackageName -Version $replacement.Package.Version)) {
                    throw ("C-Publish-ToPendingReleaseFeed: not replacing $($replacement.Package.PackageName) $($replacement.Package.Version): its old build in the NuGet global packages folder is in use. " +
                           "Run 'dotnet build-server shutdown' (and restart the IDE or NCrunch if they hold it), then rerun. Nothing was published.")
                }
            }
        }

        $toPublish = @($publications | Where-Object { $_.IsNew -or $_.IsChanged })
        if ($toPublish.Count -eq 0) {
            Write-Host "Nothing to publish: the pending-release feed already has every version the release would publish, built from the same package source."
            return
        }
        if ($TrialVersionSuffix) { & $RecordTrialNumber }
        $published = [Collections.Generic.List[string]]::new()
        try {
            foreach ($publication in $toPublish) {
                # Only expose a complete archive to concurrent restores and to C-Clear-ReleasedLocalBuilds.
                $staged = Join-Path $feedDirectory ".$([guid]::NewGuid()).tmp"
                try {
                    [IO.File]::Copy($publication.PackedNupkg, $staged)
                    [IO.File]::Move($staged, $publication.PublishedNupkg, $publication.IsChanged)
                    $published.Add($publication.PublishedNupkg)
                } finally { [IO.File]::Delete($staged) }
            }
        } catch {
            if ($TrialVersionSuffix) {
                foreach ($path in $published) { [IO.File]::Delete($path) }
            }
            throw
        }
        foreach ($publication in $toPublish) {
            Write-Host "Published $($publication.Package.PackageName) $($publication.Package.Version) to the pending-release feed."
        }
    }

    $global:LASTEXITCODE = 0
}
