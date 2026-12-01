# The version itself identifies a trial, including builds published before these commands existed.
function Get-TrialBuildIdentity([string]$Version) {
    if ($Version -match '^\d+\.\d+\.\d+-0\.(?<label>[a-z0-9-]+(?:\.[a-z0-9-]+)*)\.(?<number>[1-9][0-9]*)$') {
        [PSCustomObject]@{ Label = $Matches.label.ToLowerInvariant(); Number = [long]$Matches.number }
    }
}

function Invoke-WithTrialBuildLock([string]$Label, [scriptblock]$Action) {
    if ($Label -notmatch '\A[a-z0-9-]+(?:\.[a-z0-9-]+)*\z' -or
        -not [semver]::TryParse("1.0.0-0.$Label.1", [ref]([semver]$null))) {
        throw "Invalid trial label '$Label'. Use dot-separated NuGet prerelease identifiers, such as stj-spike."
    }
    $directory = Join-Path (Split-Path (Get-PendingReleaseFeedDirectory) -Parent) 'compze-trial-builds'
    [IO.Directory]::CreateDirectory($directory) | Out-Null
    $series = Join-Path $directory "trial-$($Label.ToLowerInvariant())"
    # Keep one publisher or remover per label. Closing the handle also releases it after a process interruption.
    $lock = [IO.FileStream]::new("$series.lock", 'OpenOrCreate', 'ReadWrite', 'None', 1, [IO.FileOptions]::DeleteOnClose)
    try { & $Action "$series.sequence" } finally { $lock.Dispose() }
}

function Get-CachedTrialBuildPackages([string]$GlobalPackagesDirectory, [string]$Label) {
    if (-not (Test-Path -LiteralPath $GlobalPackagesDirectory)) { return }
    foreach ($package in Get-ChildItem -LiteralPath $GlobalPackagesDirectory -Directory -Filter 'compze.*') {
        foreach ($version in Get-ChildItem -LiteralPath $package.FullName -Directory -Filter '*-0.*') {
            $trial = Get-TrialBuildIdentity $version.Name
            if ($trial -and $trial.Label -eq $Label) {
                [PSCustomObject]@{ PackageId = $package.Name; Version = $version.Name; Number = $trial.Number }
            }
        }
    }
}
