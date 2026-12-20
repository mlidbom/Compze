function Format-ReleaseTag([string]$PackageName, [string]$Version) {
    return "$PackageName/v$Version"
}

function Test-ReleaseTag([string]$Tag) {
    git rev-parse "refs/tags/$Tag" 2>$null | Out-Null
    return $LASTEXITCODE -eq 0
}

function Select-UntaggedPackages($Packages) {
    return @($Packages | Where-Object { -not (Test-ReleaseTag $_.Tag) })
}
