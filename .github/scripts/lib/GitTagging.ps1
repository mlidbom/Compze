# A release's tag, v<version>, names the commit whose packages it published: every Compze package, at Compze's one version.
# Until 0.99.0-alpha each package's version had a tag of its own, <PackageId>/v<version>, as those releases still do.

function Format-ReleaseTag([string]$Version) {
    return "v$Version"
}

function Test-ReleaseTag([string]$Tag) {
    git rev-parse "refs/tags/$Tag" 2>$null | Out-Null
    return $LASTEXITCODE -eq 0
}
