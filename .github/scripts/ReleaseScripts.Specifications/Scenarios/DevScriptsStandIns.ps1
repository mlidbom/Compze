# The stand-ins in DevScripts' module with which the release scenarios run its commands (Invoke-DevScriptsCommand.ps1 -StandIns):
#   - Assert-NoReleaseIsPublishing, which asks GitHub whether a Create Releases run is still publishing, passes: a scenario's
#     repository is on no GitHub;
#   - C-Pack packs as Pack-ScenarioPackages.ps1 does, building nothing;
#   - Get-PendingReleaseFeedDirectory names a folder of the scenario's own that holds nothing, in place of this machine's
#     pending-release feed, whose trial builds would otherwise be among the versions the commands read.
# Each is defined in the module's scope, which Invoke-DevScriptsCommand.ps1 dot-sources this script into.

function script:Assert-NoReleaseIsPublishing([string]$Command) { }
function script:C-Pack {
    param([switch]$CI, [switch]$NoBuild)
    if (-not $CI) { throw 'The scenarios pack as C-Pack -CI does, at the versions the project files state, only.' }
    & (Join-Path $script:CompzeRoot 'scenario-harness/Pack-ScenarioPackages.ps1') -RepositoryRoot $script:CompzeRoot -OutputDirectory (Join-Path $script:CompzeRoot 'nupkgs')
    $global:LASTEXITCODE = 0
}
function script:Get-PendingReleaseFeedDirectory { Join-Path $script:CompzeRoot 'scenario-harness/pending-release-feed' }
