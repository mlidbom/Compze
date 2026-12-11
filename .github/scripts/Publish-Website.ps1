# Run on the Windows website job's clean release checkout with gh-pages checked out in published-site.
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
. "$PSScriptRoot/lib/HttpReads.ps1"

Import-Module ./DevScripts/Compze.psm1 -DisableNameChecking
C-Build-Website
if ($LASTEXITCODE -ne 0) { throw "The website build failed." }

$release = git rev-parse HEAD
$pages = (Resolve-Path published-site).Path
if ((git -C $pages branch --show-current) -ne 'gh-pages' -or
    [IO.Path]::GetFullPath((git -C $pages rev-parse --show-toplevel)) -ne $pages) {
    throw "Expected the dedicated gh-pages checkout at $pages."
}
$marker = Join-Path $pages released-commit.txt
if (Test-Path $marker) {
    $previous = (Get-Content -Raw $marker).Trim()
    if ($previous -ne $release) {
        $PSNativeCommandUseErrorActionPreference = $false
        git merge-base --is-ancestor $release $previous
        $result = $LASTEXITCODE
        $PSNativeCommandUseErrorActionPreference = $true
        if ($result -eq 0) { Write-Host "A later release already published compze.net."; exit 0 }
        if ($result -ne 1) { throw "Couldn't compare release $release with website revision $previous." }
    }
}

$PSNativeCommandUseErrorActionPreference = $false
robocopy ./src/Websites/Website/_site $pages /MIR /NFL /NDL /NJH /NJS /XD .git /XF .gitignore CNAME
if ($LASTEXITCODE -ge 8) { throw "Copying the DocFX site failed with robocopy exit code $LASTEXITCODE." }
$PSNativeCommandUseErrorActionPreference = $true
Set-Content -LiteralPath $marker -Value $release
git -C $pages add --all
if (git -C $pages status --porcelain) {
    git -C $pages -c user.name=github-actions[bot] -c user.email=41898282+github-actions[bot]@users.noreply.github.com commit -m "Publish compze.net from $release"
    git -C $pages push origin gh-pages
}

# A push with GITHUB_TOKEN does not start a branch-based Pages build. Request it explicitly,
# including on a retry after the branch push succeeded. Verify the served site before reporting success.
gh api --method POST "repos/$env:GITHUB_REPOSITORY/pages/builds" --silent
$deadline = [datetime]::UtcNow.AddMinutes(15)
do {
    $response = InvokeHttpRead "https://compze.net/released-commit.txt?release=$release" -SkipHttpErrorCheck
    if ($response.StatusCode -eq 200 -and ([string]$response.Content).Trim() -eq $release) { exit 0 }
    Start-Sleep -Seconds 15
} while ([datetime]::UtcNow -lt $deadline)
throw "Pages has not served compze.net from $release within 15 minutes."
