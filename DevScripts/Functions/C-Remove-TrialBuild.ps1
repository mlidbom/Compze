function C-Remove-TrialBuild {
    <#
    .SYNOPSIS
    Removes every numbered build of one trial label from the pending-release feed and NuGet global packages folder.

    .DESCRIPTION
    Removes the feed files first so a new restore can no longer extract them. Also finds cache entries whose
    feed file is already gone. If an entry is in use, close its holder and run the command again.

    .PARAMETER Label
    The trial label used with C-Publish-TrialBuild. Matching is case-insensitive.

    .EXAMPLE
    C-Remove-TrialBuild -Label stj-spike
    #>
    [CmdletBinding()]
    param([Parameter(Mandatory)][string]$Label)

    $ErrorActionPreference = 'Stop'
    Invoke-WithTrialBuildLock $Label {
        foreach ($package in Get-PendingReleaseFeedPackages) {
            $trial = Get-TrialBuildIdentity $package.Version
            if ($trial -and $trial.Label -eq $Label) { Remove-Item -LiteralPath $package.NupkgPath }
        }
        $globalPackages = Get-NuGetGlobalPackagesDirectory
        foreach ($package in Get-CachedTrialBuildPackages $globalPackages $Label) {
            if (-not (Remove-NuGetGlobalPackagesEntry $globalPackages $package.PackageId $package.Version)) {
                throw "$($package.PackageId) $($package.Version) is in use in $globalPackages. Close its holder and rerun C-Remove-TrialBuild -Label $Label."
            }
        }
    }
}
