function Update-CompzeReleaseTags {
    $fetchResult = git -C $script:CompzeRoot fetch --all --tags --quiet 2>&1
    if ($LASTEXITCODE -ne 0) {
        Write-Warning "Could not fetch the latest tags, so the selection may be based on stale tags.`n$fetchResult"
    }
}
