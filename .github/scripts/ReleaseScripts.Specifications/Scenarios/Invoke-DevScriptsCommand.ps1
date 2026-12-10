# Runs a DevScripts command in a scenario's repository, from the repository's copy of DevScripts, as a person runs it in
# PowerShell, with three stand-ins in the module:
#   - Assert-NoReleaseIsPublishing, which asks GitHub whether a Create Releases run is still publishing, passes: a scenario's
#     repository is on no GitHub;
#   - C-Pack packs as Pack-ScenarioPackages.ps1 does, building nothing;
#   - Get-PendingReleaseFeedDirectory names a folder of the scenario's own that holds nothing, in place of this machine's
#     pending-release feed, whose trial builds would otherwise be among the versions the commands read.
# Prints what the command writes, as plain text, one line per line, in UTF-8. Exits with 1 when the command fails, with 0 otherwise.
# Run from the repository's root, by ScenarioRepository.RunDevScriptsCommand.

param(
    # The command, such as C-Prepare-Release -Patch.
    [Parameter(Mandatory)][string]$CommandLine
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$PSStyle.OutputRendering = 'PlainText'
[Console]::OutputEncoding = [System.Text.UTF8Encoding]::new($false)

Import-Module ./DevScripts/Compze.psm1 -DisableNameChecking
& (Get-Module Compze) {
    function script:Assert-NoReleaseIsPublishing([string]$Command) { }
    function script:C-Pack {
        param([switch]$CI, [switch]$NoBuild)
        if (-not $CI) { throw 'The scenarios pack as C-Pack -CI does, at the versions the project files state, only.' }
        & (Join-Path $script:CompzeRoot 'scenario-harness/Pack-ScenarioPackages.ps1') -RepositoryRoot $script:CompzeRoot -OutputDirectory (Join-Path $script:CompzeRoot 'nupkgs')
        $global:LASTEXITCODE = 0
    }
    function script:Get-PendingReleaseFeedDirectory { Join-Path $script:CompzeRoot 'scenario-harness/pending-release-feed' }
}

try {
    & ([scriptblock]::Create($CommandLine)) *>&1 | ForEach-Object { "$_" }
    exit 0
} catch {
    "$_"
    exit 1
}
