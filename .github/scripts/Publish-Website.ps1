# Publishes the site that C-Build-Website built from the commit checked out here to Cloudflare, which serves compze.net from
# its Worker compze-net, as src/Websites/Website/wrangler.jsonc says. Wrangler reads the Worker's key from
# CLOUDFLARE_API_TOKEN. Succeeds once the site itself serves the commit, or serves a later one already.
param([uri]$Site = 'https://compze.net/')
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
. "$PSScriptRoot/lib/HttpReads.ps1"

$website = (Resolve-Path "$PSScriptRoot/../../src/Websites/Website").Path
$built = Join-Path $website _site
$commit = git rev-parse HEAD

function Get-ServedCommit {
    $response = InvokeHttpRead "${Site}released-commit.txt?read=$([guid]::NewGuid())" -SkipHttpErrorCheck
    if ($response.StatusCode -ne 200) { throw "$Site responded with $($response.StatusCode) when asked which commit it is built from." }
    ([string]$response.Content).Trim()
}

function Test-IsAncestor([string]$Ancestor, [string]$Descendant) {
    $PSNativeCommandUseErrorActionPreference = $false
    git merge-base --is-ancestor $Ancestor $Descendant
    if ($LASTEXITCODE -gt 1) { throw "Couldn't compare commit $Ancestor with commit $Descendant." }
    $LASTEXITCODE -eq 0
}

$served = Get-ServedCommit
if ($served -ne $commit -and (Test-IsAncestor $commit $served)) { Write-Host "$Site already serves the later commit $served."; exit 0 }

Set-Content -LiteralPath (Join-Path $built released-commit.txt) -Value $commit

# Cloudflare serves each file at its own address only. The front page has a second one, /, and GitHub Pages, which served the
# site until December 2026, also answered for each page without its .html. The first matching line applies.
$pages = Get-ChildItem $built -Recurse -Filter *.html | ForEach-Object { [IO.Path]::GetRelativePath($built, $_.FullName).Replace('\', '/') }
@('/ /index.html 200') + ($pages | ForEach-Object { "/$($_ -replace '\.html$') /$_ 301" }) + (Get-Content (Join-Path $website moved-pages.redirects)) | Set-Content -LiteralPath (Join-Path $built _redirects)

npx --yes wrangler@4.177.0 deploy --config (Join-Path $website wrangler.jsonc)

$deadline = [datetime]::UtcNow.AddMinutes(5)
while ((Get-ServedCommit) -ne $commit) {
    if ([datetime]::UtcNow -gt $deadline) { throw "$Site hasn't served commit $commit within 5 minutes of its publishing." }
    Start-Sleep -Seconds 5
}
Write-Host "$Site serves commit $commit."
