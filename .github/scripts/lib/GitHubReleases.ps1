function GetReleaseAssets($Package, [string]$NupkgsPath) {
    @("nupkg", "snupkg") |
        ForEach-Object { Join-Path $NupkgsPath "$($Package.PackageName).$($Package.Version).$_" } |
        Where-Object { Test-Path $_ }
}

# Each release's tag names the commit the release was built from, even if main has advanced.
function CreateGitHubRelease($Package, [string]$NupkgsPath, [string]$Commit, [switch]$DryRun, [switch]$Verbose) {
    $releaseName = "$($Package.PackageName) v$($Package.Version)"
    $assets = @(GetReleaseAssets $Package $NupkgsPath)

    $prereleaseFlag = @()
    if ($Package.Version -match '-') {
        $prereleaseFlag = @("--prerelease")
    }

    if ($Verbose) {
        $assetNames = $assets | ForEach-Object { Split-Path $_ -Leaf }
        Write-Host "  Create GitHub release (prerelease: $($prereleaseFlag.Count -gt 0)), tagging $Commit"
        Write-Host "    Assets: $($assetNames -join ', ')"
        Write-Host "    Changelog:"
    }
    Write-Host "    ┌──────────────────────────────────"
    $Package.ChangelogContent -split "`n" | ForEach-Object { Write-Host "    │ $_" }
    Write-Host "    └──────────────────────────────────"
    if (-not $DryRun) {
        $tempNotesFile = [System.IO.Path]::GetTempFileName()
        try {
            [IO.File]::WriteAllText($tempNotesFile, $Package.ChangelogContent)

            $tagCommit = git rev-parse --verify --quiet "refs/tags/$($Package.Tag)^{commit}"
            if ($LASTEXITCODE -eq 0) {
                if ($tagCommit -ne $Commit) { throw "$($Package.Tag) points at $tagCommit, expected $Commit." }
            } else {
                gh release create $Package.Tag --target $Commit --title $releaseName --notes-file $tempNotesFile @prereleaseFlag
                if ($LASTEXITCODE -ne 0) { throw "Failed to create release for $releaseName" }
            }

            # A failed job can resume after creating the tag or uploading only some assets.
            $details = gh release view $Package.Tag --json assets
            if ($LASTEXITCODE -ne 0) { throw "Failed to read release assets for $releaseName" }
            $uploaded = ($details | ConvertFrom-Json).assets
            foreach ($path in $assets) {
                $asset = $uploaded | Where-Object name -eq (Split-Path $path -Leaf)
                $uploadOptions = @()
                if ($asset) {
                    if ($asset.state -eq 'starter' -and $asset.size -eq 0) {
                        $uploadOptions = @('--clobber') # GitHub's placeholder for an interrupted upload.
                    } elseif ($asset.digest -eq "sha256:$((Get-FileHash $path).Hash)") {
                        continue
                    } else {
                        throw "Release asset differs from $path"
                    }
                }
                gh release upload $Package.Tag $path @uploadOptions
                if ($LASTEXITCODE -ne 0) { throw "Failed to upload $path" }
            }
        } finally {
            Remove-Item $tempNotesFile -ErrorAction SilentlyContinue
        }
    }
}
