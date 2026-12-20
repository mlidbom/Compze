# Chooses the test jobs of a CI run (ci.yml): those of the full matrix that the run's choices choose, lib/CiTestJobs.ps1
# says how. With no choices, as on a push, it chooses the full matrix.
#
# Each choice is a list separated by commas or spaces, and an empty one chooses every value: so PgSql,MySql for
# -PersistenceLayers and nothing else chooses the PgSql and MySql jobs of every transport, on Linux and, for PgSql, on
# Windows, which runs no MySql. A value CI doesn't have, such as a misspelled one, fails the script, and so does a choice
# of no job at all.
#
# Writes linux= and windows=, each a JSON array of the chosen jobs for that operating system's matrix, to the step's outputs
# (GITHUB_OUTPUT), and what it chose to the run's summary (GITHUB_STEP_SUMMARY), when it runs in a workflow.
#
# Usage:
#   & .github/scripts/Select-CiTestJobs.ps1 -PersistenceLayers PgSql -Transports Tcp -OperatingSystems Linux -TestFilter 'FullyQualifiedName~Compze.Sql'

param(
    [string]$PersistenceLayers = '',
    [string]$Transports = '',
    [string]$OperatingSystems = '',
    [string]$TestFilter = ''
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

. "$PSScriptRoot/lib/CiTestJobs.ps1"

AssertEveryPairIsTested
$chosenJobs = @(SelectCiTestJobs $PersistenceLayers $Transports $OperatingSystems $TestFilter)
if ($chosenJobs.Count -eq 0) {
    throw "The choices choose no test job: no job of the full matrix has a persistence layer, transport and operating system that are each chosen. Windows runs no MySql."
}

function Get-OperatingSystemMatrix([string]$OperatingSystem) {
    $entries = @($chosenJobs | Where-Object OperatingSystem -eq $OperatingSystem | ForEach-Object {
        [ordered]@{
            name            = NameOfCiTestJob $_
            persistence     = $_.Persistence
            transport       = $_.Transport
            combinations    = @($_.Combinations | ForEach-Object { TextOfCiCombination $_ }) -join "`n"
            configuration   = $_.Configuration
            'test-projects' = TestProjectsOfCiTestJob $_
            build           = BuildOfCiTestJob $_
            'dumps-artifact-label' = DumpsArtifactLabelOfCiTestJob $_
            'test-filter'   = $_.TestFilter
        }
    })
    return ConvertTo-Json -InputObject $entries -Compress -Depth 3
}

function Write-CiSummary([string]$Message) {
    Write-Host $Message
    if ($env:GITHUB_STEP_SUMMARY) { $Message >> $env:GITHUB_STEP_SUMMARY }
}

$fullMatrixJobCount = @(GetTheFullCiMatrix).Count
$chosenJobNames = @($chosenJobs | ForEach-Object { NameOfCiTestJob $_ })
$fullMatrixJobNames = @(GetTheNamesOfTheFullCiMatrix)
$isFullMatrix = $null -eq (Compare-Object $fullMatrixJobNames $chosenJobNames)

if ($isFullMatrix) { Write-CiSummary "This run tests the full matrix: all $fullMatrixJobCount test jobs." }
else {
    Write-CiSummary "This run tests part of the full matrix: $($chosenJobs.Count) of its $fullMatrixJobCount test jobs. A partial run never counts as the commit's verification: neither the release gate nor main's skip of a commit that an earlier run tested accepts it."
}
Write-CiSummary ""
Write-CiSummary "The jobs marked so run every test project but the script specifications, which the script specifications' jobs run. The others run only the test projects with [PCT] tests, the only tests that depend on a job's pluggable components: lib/CiTestJobs.ps1 says why."
Write-CiSummary ""
$chosenJobs | ForEach-Object { Write-CiSummary "- $(NameOfCiTestJob $_)$(if ($_.RunsEveryTestProject) { ': every test project' + $(if ($_.WithoutTestProject) { " but $($_.WithoutTestProject)" }) })" }

if ($env:GITHUB_OUTPUT) {
    "linux=$(Get-OperatingSystemMatrix Linux)" >> $env:GITHUB_OUTPUT
    "windows=$(Get-OperatingSystemMatrix Windows)" >> $env:GITHUB_OUTPUT
}
else {
    Write-Host ""
    Write-Host "linux=$(Get-OperatingSystemMatrix Linux)"
    Write-Host "windows=$(Get-OperatingSystemMatrix Windows)"
}
