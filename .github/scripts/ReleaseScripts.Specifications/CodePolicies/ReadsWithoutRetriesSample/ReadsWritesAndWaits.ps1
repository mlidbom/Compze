# What CodePolicies.ReadRetryOnServerErrorPolicy's scan, Find-ReadsWithoutRetries.ps1, must find, and what it must let pass, in
# each form the scripts call them. Never run.

function Read-GitHubWithoutRetries {
    gh api "repos/owner/name/actions/runs" --jq '.total_count'
    $status = gh run view 1 --repo owner/name --json status `
                 --jq '.status'
    gh.exe release view v1 --json assets
    & gh api --method GET "repos/owner/name/releases" --jq '.[].tag_name'
}

function Read-WebWithoutRetries {
    Invoke-WebRequest -Uri 'https://example.com/index.json' -SkipHttpErrorCheck
    $versions = (Invoke-RestMethod 'https://example.com/index.json').versions
    iwr https://example.com/ -Method Get
}

function Invoke-WritesAndWaits {
    gh release create v1 --draft
    gh release upload v1 package.nupkg
    gh release edit v1 --draft=false
    gh workflow run ci.yml --ref main
    gh api --method POST "repos/owner/name/pages/builds" --silent
    gh api -X DELETE "repos/owner/name/releases/1"
    gh run watch 1 --repo owner/name
    Invoke-WebRequest -Uri 'https://example.com/upload' -Method Post -InFile package.nupkg
}

function InvokeGitHubRead([string[]]$GhArguments) { gh @GhArguments }

function InvokeHttpRead { Invoke-WebRequest @args }
