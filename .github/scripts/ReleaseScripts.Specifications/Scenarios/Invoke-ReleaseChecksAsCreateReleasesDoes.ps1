# Runs the release checks in a scenario's repository as Create Releases' pack job runs them on Compze (publish-nuget.yml):
# packs every package, as C-Pack -CI does (Pack-ScenarioPackages.ps1), then runs Invoke-ReleaseChecks.ps1 with the
# workflow's arguments. Prints what the checks print, as plain text, one line per line, in UTF-8, and exits with their exit code.
# Run from the repository's root, by ScenarioRepository.RunReleaseChecks.

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$PSStyle.OutputRendering = 'PlainText'
[Console]::OutputEncoding = [System.Text.UTF8Encoding]::new($false)

& "$PSScriptRoot/Pack-ScenarioPackages.ps1" -RepositoryRoot (Get-Location).Path -OutputDirectory nupkgs
try {
    & ./.github/scripts/Invoke-ReleaseChecks.ps1 -StageDirectory release -Verbose -NoSummary *>&1 | ForEach-Object { "$_" }
    exit $LASTEXITCODE
} catch {
    "$_"
    exit 1
}
