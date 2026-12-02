function GetReleaseAssets($Package, [string]$NupkgsPath) {
    @("nupkg", "snupkg") |
        ForEach-Object { Join-Path $NupkgsPath "$($Package.PackageName).$($Package.Version).$_" } |
        Where-Object { Test-Path $_ }
}

function GetOrCreateGitHubRelease($Package, [string]$Commit) {
    # GitHub's tag lookup in GraphQL includes drafts before their tag exists.
    $lookup = 'query($owner:String!, $repo:String!, $tag:String!) { repository(owner:$owner, name:$repo) { release(tagName:$tag) { isDraft } } }'
    $exists = gh api graphql -f query=$lookup -F 'owner={owner}' -F 'repo={repo}' -f "tag=$($Package.Tag)" --jq '.data.repository.release != null'
    if ($LASTEXITCODE -ne 0) { throw "Failed to look up release $($Package.Tag)" }
    if ($exists -eq 'false') {
        $isPrerelease = $Package.Version.Contains('-')
        $notes = [IO.Path]::GetTempFileName()
        try {
            [IO.File]::WriteAllText($notes, $Package.ChangelogContent)
            $draftUrl = gh release create $Package.Tag --draft --target $Commit --title "$($Package.PackageName) v$($Package.Version)" --notes-file $notes "--prerelease=$isPrerelease"
            if ($LASTEXITCODE -ne 0) { throw "Failed to create draft $($Package.Tag)" }
            Write-Host "Created draft $($Package.Tag) at $draftUrl"
        } finally {
            Remove-Item -LiteralPath $notes
        }
    }

    $details = gh release view $Package.Tag --json assets,targetCommitish,isDraft
    if ($LASTEXITCODE -ne 0) { throw "Failed to read release $($Package.Tag)" }
    $release = $details | ConvertFrom-Json
    if ($release.targetCommitish -ne $Commit) { throw "Release $($Package.Tag) targets $($release.targetCommitish), expected $Commit." }
    return $release
}

function UploadGitHubReleaseAsset($Tag, $Release, $Path) {
    $asset = $Release.assets | Where-Object name -eq (Split-Path $Path -Leaf)
    $uploadOptions = @()
    if ($asset) {
        if ($asset.digest -eq "sha256:$((Get-FileHash $Path).Hash)") { return }
        if ($asset.state -ne 'starter' -or $asset.size -ne 0) { throw "Release asset differs from $Path" }
        $uploadOptions = @('--clobber') # GitHub's empty placeholder after an interrupted upload.
    }
    gh release upload $Tag $Path @uploadOptions
    if ($LASTEXITCODE -ne 0) { throw "Failed to upload $Path" }
}

# Keep the release a draft until every asset is present. A retry resumes the same draft with the same artifact.
function CreateGitHubRelease($Package, [string]$NupkgsPath, [string]$Commit, [switch]$DryRun, [switch]$Verbose) {
    $assets = @(GetReleaseAssets $Package $NupkgsPath)
    if ($Verbose) {
        Write-Host "  Create GitHub release $($Package.Tag) at $Commit"
        Write-Host "    Assets: $(($assets | Split-Path -Leaf) -join ', ')"
    }
    Write-Host "    ┌──────────────────────────────────"
    $Package.ChangelogContent -split "`n" | ForEach-Object { Write-Host "    │ $_" }
    Write-Host "    └──────────────────────────────────"
    if ($DryRun) { return }

    $release = GetOrCreateGitHubRelease $Package $Commit
    foreach ($path in $assets) { UploadGitHubReleaseAsset $Package.Tag $release $path }
    if ($release.isDraft) {
        gh release edit $Package.Tag --draft=false
        if ($LASTEXITCODE -ne 0) { throw "Failed to publish draft $($Package.Tag)" }
    }
}
