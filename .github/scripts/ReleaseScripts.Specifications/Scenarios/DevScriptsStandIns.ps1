# The stand-in in DevScripts' module with which the release scenarios run its commands (Invoke-DevScriptsCommand.ps1
# -StandIns): C-Pack packs as Pack-ScenarioPackages.ps1 does, building nothing, so with no MSBuild nodes to count. It is
# defined in the module's scope, which Invoke-DevScriptsCommand.ps1 dot-sources this script into.

function script:C-Pack {
    param([switch]$CI, [switch]$NoBuild, [int]$MaxCpuCount)
    if (-not $CI) { throw 'The scenarios pack as C-Pack -CI does, at the versions releases publish, only.' }
    & (Join-Path $script:CompzeRoot 'scenario-harness/Pack-ScenarioPackages.ps1') -RepositoryRoot $script:CompzeRoot -OutputDirectory (Join-Path $script:CompzeRoot 'nupkgs')
    $global:LASTEXITCODE = 0
}
