# Creates the GitHub release of each version in the release artifact that Create Releases' pack job staged
# (Invoke-ReleaseChecks.ps1 -StageDirectory), as the workflow's github-releases job, once the shared feed serves the
# versions: each at the built commit, with its nupkg and snupkg, which tags the version. With its tags made, the release
# has finished publishing, and the next release can start (Assert-NoEarlierReleaseIsPublishing.ps1).
# Safe to rerun: a version that already has its GitHub release, published with its assets, is left as it is
# (lib/GitHubReleases.ps1).

param(
    [Parameter(Mandatory)][string]$Directory
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/lib/GitHubReleases.ps1"

$release = Get-Content -Raw (Join-Path $Directory release.json) | ConvertFrom-Json
$commit = git rev-parse HEAD
if ($LASTEXITCODE -ne 0 -or $release.Commit -ne $commit) { throw "Release artifact belongs to $($release.Commit), checkout is $commit." }
foreach ($package in $release.Packages) {
    CreateGitHubRelease $package $Directory -Commit $commit -Verbose
}
