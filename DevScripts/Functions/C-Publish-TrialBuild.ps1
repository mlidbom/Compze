function C-Publish-TrialBuild {
    <#
    .SYNOPSIS
    Publishes a numbered trial build of this checkout's HEAD to the local pending-release feed.

    .DESCRIPTION
    Builds committed changes in a temporary detached worktree. Includes packages with new shipped files or
    changelog entries, unreleased versions, and the packages that must be rebuilt because they use their internals.
    Changes acknowledged as shipping nothing a consumer sees follow the ordinary release rules.

    The numeric version is the next minor for a changed package, the next patch for a dependent rebuilt only
    for its exact-version dependencies, or the current version for an already prepared or new package.
    The prerelease suffix becomes -0.<label>.<number>, below the eventual alpha or stable release.
    Every package in the trial gets the same number. Publishing again advances it, even after removal.

    Checks the packed changelogs, dependencies and runtime binding with the release publisher. The packages
    go only to this machine's pending-release feed. Reference the printed versions in the consumer.

    .PARAMETER Label
    A NuGet prerelease label for this series of builds, such as stj-spike.

    .EXAMPLE
    C-Publish-TrialBuild -Label stj-spike
    #>
    [CmdletBinding()]
    param([Parameter(Mandatory)][string]$Label)

    $ErrorActionPreference = 'Stop'
    Invoke-WithTrialBuildLock $Label {
        param($sequenceFile)
        $previous = if (Test-Path -LiteralPath $sequenceFile) { [long][IO.File]::ReadAllText($sequenceFile) } else { 0L }
        foreach ($package in Get-PendingReleaseFeedPackages) {
            $trial = Get-TrialBuildIdentity $package.Version
            if ($trial -and $trial.Label -eq $Label) { $previous = [Math]::Max($previous, $trial.Number) }
        }
        foreach ($package in Get-CachedTrialBuildPackages (Get-NuGetGlobalPackagesDirectory) $Label) {
            $previous = [Math]::Max($previous, $package.Number)
        }
        $number = $previous + 1
        Invoke-PendingReleasePublication -TrialVersionSuffix "-0.$($Label.ToLowerInvariant()).$number" -RecordTrialNumber {
            [IO.File]::WriteAllText("$sequenceFile.tmp", [string]$number)
            [IO.File]::Move("$sequenceFile.tmp", $sequenceFile, $true)
        }
    }
}
