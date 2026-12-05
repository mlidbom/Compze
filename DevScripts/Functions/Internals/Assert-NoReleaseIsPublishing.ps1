function Assert-NoReleaseIsPublishing([string]$Command) {
    # Refuses, for $Command, while a Create Releases run hasn't finished publishing, as Create Releases' pack job refuses
    # (.github/scripts/lib/ReleaseRunsStillPublishing.ps1 says why): until it has, $Command would take that release's
    # versions for the next release's own. So the next release's preparation can start the moment the preceding release is
    # on main, and stops here only for the minutes its shared-feed and github-releases jobs take.
    . (Join-Path $script:CompzeRoot ".github/scripts/lib/ReleaseRunsStillPublishing.ps1")
    $repository = gh repo view (git -C $script:CompzeRoot remote get-url origin) --json nameWithOwner --jq .nameWithOwner
    if ($LASTEXITCODE -ne 0) { throw "${Command}: gh couldn't name the GitHub repository of the checkout's origin, so it can't tell whether a release is still publishing." }
    $stillPublishing = @(GetReleaseRunsStillPublishing $repository)
    if ($stillPublishing.Count -eq 0) { return }
    throw "$Command refuses, and changed nothing: a release hasn't finished publishing, and run now, $Command would take its versions for this release's own.`n  $($stillPublishing -join "`n  ")`nIts shared-feed and github-releases jobs take minutes: run $Command again once they have succeeded."
}
