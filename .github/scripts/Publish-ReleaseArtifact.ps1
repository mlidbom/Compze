# Publishes the release artifact that Create Releases' pack job staged (Publish-NuGetWithReleases.ps1 -StageDirectory) to
# one destination, as one of the workflow's jobs:
# - GitHubReleases: the github-releases job, once the shared feed serves the versions. Creates each version's GitHub
#   release at the built commit, with its nupkg and snupkg, which tags the version. With its tags made, the release has
#   finished publishing, and the next release can start (Assert-NoEarlierReleaseIsPublishing.ps1).
# - NuGetOrg: the nuget-org job. Pushes each nupkg to nuget.org. Nothing waits for it: no release waits for nuget.org
#   (lib/PublicFeeds.ps1), so a failed nuget-org job is rerun on its own, and holds no other release up.
# Each is safe to rerun: a version that already has its GitHub release, published with its assets, is left as it is
# (lib/GitHubReleases.ps1), and one nuget.org already has is skipped (lib/NuGetPublishing.ps1).

param(
    [Parameter(Mandatory)][string]$Directory,
    [Parameter(Mandatory)][ValidateSet('GitHubReleases', 'NuGetOrg')][string]$To
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/lib/NuGetPublishing.ps1"
. "$PSScriptRoot/lib/GitHubReleases.ps1"

$release = Get-Content -Raw (Join-Path $Directory release.json) | ConvertFrom-Json
$commit = git rev-parse HEAD
if ($LASTEXITCODE -ne 0 -or $release.Commit -ne $commit) { throw "Release artifact belongs to $($release.Commit), checkout is $commit." }
foreach ($package in $release.Packages) {
    switch ($To) {
        'GitHubReleases' { CreateGitHubRelease $package $Directory -Commit $commit -Verbose }
        'NuGetOrg' { PushToNuGet $package $Directory -Verbose }
    }
}
