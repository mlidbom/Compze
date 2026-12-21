# Publishes the release artifact that Create Releases' pack job staged (Invoke-ReleaseChecks.ps1 -StageDirectory) to
# one destination, as one of the workflow's jobs:
# - GitHubRelease: the github-release job, once the shared feed serves the packages. Creates the version's one GitHub
#   release at the built commit, with every package's nupkg and snupkg, which tags the version. With its tag made, the
#   release has finished publishing.
# - NuGetOrg: the nuget-org job. Pushes each nupkg to nuget.org. Nothing waits for it: consumers restore from the shared
#   feed, so a failed nuget-org job is rerun on its own, and holds no other release up.
# Each is safe to rerun: a GitHub release published with its assets is left as it is (lib/GitHubReleases.ps1), and a
# package version nuget.org already has is skipped (lib/NuGetPublishing.ps1).

param(
    [Parameter(Mandatory)][string]$Directory,
    [Parameter(Mandatory)][ValidateSet('GitHubRelease', 'NuGetOrg')][string]$To
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/lib/NuGetPublishing.ps1"
. "$PSScriptRoot/lib/GitHubReleases.ps1"

$release = Get-Content -Raw (Join-Path $Directory release.json) | ConvertFrom-Json
$commit = git rev-parse HEAD
if ($LASTEXITCODE -ne 0 -or $release.Commit -ne $commit) { throw "Release artifact belongs to $($release.Commit), checkout is $commit." }
switch ($To) {
    'GitHubRelease' { CreateGitHubRelease $release $Directory }
    'NuGetOrg' { foreach ($package in $release.Packages) { PushToNuGet $package $Directory -Verbose } }
}
