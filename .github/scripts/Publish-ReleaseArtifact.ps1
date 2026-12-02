param([Parameter(Mandatory)][string]$Directory)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/lib/NuGetPublishing.ps1"
. "$PSScriptRoot/lib/GitHubReleases.ps1"

$release = Get-Content -Raw (Join-Path $Directory release.json) | ConvertFrom-Json
$commit = git rev-parse HEAD
if ($LASTEXITCODE -ne 0 -or $release.Commit -ne $commit) { throw "Release artifact belongs to $($release.Commit), checkout is $commit." }
foreach ($package in $release.Packages) {
    PushToNuGet $package $Directory -Verbose
    CreateGitHubRelease $package $Directory -Commit $commit -Verbose
}
