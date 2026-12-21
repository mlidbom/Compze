. "$PSScriptRoot/GitHubReads.ps1"

function GetPackageFiles($Packages, [string]$NupkgsPath) {
    # The nupkg of each package, and its snupkg when it has one.
    foreach ($package in $Packages) {
        "nupkg", "snupkg" |
            ForEach-Object { Join-Path $NupkgsPath "$($package.PackageName).$($package.Version).$_" } |
            Where-Object { Test-Path $_ }
    }
}

function GetOrCreateGitHubRelease($Release) {
    # GitHub's tag lookup in GraphQL includes drafts before their tag exists.
    $lookup = 'query($owner:String!, $repo:String!, $tag:String!) { repository(owner:$owner, name:$repo) { release(tagName:$tag) { isDraft } } }'
    $exists = InvokeGitHubRead 'api', 'graphql', '-f', "query=$lookup", '-F', 'owner={owner}', '-F', 'repo={repo}', '-f', "tag=$($Release.Tag)", '--jq', '.data.repository.release != null'
    if ($exists -eq 'false') {
        $isPrerelease = $Release.Version.Contains('-')
        $notes = [IO.Path]::GetTempFileName()
        try {
            [IO.File]::WriteAllText($notes, $Release.Notes)
            $draftUrl = gh release create $Release.Tag --draft --target $Release.Commit --title "Compze v$($Release.Version)" --notes-file $notes "--prerelease=$isPrerelease"
            if ($LASTEXITCODE -ne 0) { throw "Failed to create draft $($Release.Tag)" }
            Write-Host "Created draft $($Release.Tag) at $draftUrl"
        } finally {
            Remove-Item -LiteralPath $notes
        }
    }

    $gitHubRelease = InvokeGitHubRead 'release', 'view', $Release.Tag, '--json', 'assets,targetCommitish,isDraft' | ConvertFrom-Json
    if ($gitHubRelease.targetCommitish -ne $Release.Commit) { throw "Release $($Release.Tag) targets $($gitHubRelease.targetCommitish), expected $($Release.Commit)." }
    return $gitHubRelease
}

function IsUploaded($GitHubRelease, [string]$Path) {
    $asset = $GitHubRelease.assets | Where-Object name -eq (Split-Path $Path -Leaf)
    if (!$asset) { return $false }
    if ($asset.digest -eq "sha256:$((Get-FileHash $Path).Hash)") { return $true }
    $isEmptyPlaceholderOfAnInterruptedUpload = $asset.state -eq 'starter' -and $asset.size -eq 0
    if (!$isEmptyPlaceholderOfAnInterruptedUpload) { throw "Release asset differs from $Path" }
    return $false
}

function UploadGitHubReleaseAssets([string]$Tag, $GitHubRelease, [string[]]$Paths) {
    $remaining = @($Paths | Where-Object { !(IsUploaded $GitHubRelease $_) })
    if (!$remaining) { return }
    gh release upload $Tag @remaining --clobber # Replaces the placeholders of interrupted uploads.
    if ($LASTEXITCODE -ne 0) { throw "Failed to upload to $Tag" }
}

# Leave the release in draft status until every asset is present. A retry resumes the same draft with the same artifact.
function CreateGitHubRelease($Release, [string]$NupkgsPath) {
    $gitHubRelease = GetOrCreateGitHubRelease $Release
    UploadGitHubReleaseAssets $Release.Tag $gitHubRelease @(GetPackageFiles $Release.Packages $NupkgsPath)
    if ($gitHubRelease.isDraft) {
        gh release edit $Release.Tag --draft=false
        if ($LASTEXITCODE -ne 0) { throw "Failed to publish draft $($Release.Tag)" }
    }
}
