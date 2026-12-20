<#
.SYNOPSIS
Summarizes the load of a Windows runner that Record-WindowsLoad.ps1 recorded: how busy the processors were, and how long the
reads and writes of the drives C: and D: took, with the seconds whose writes took longest.

.DESCRIPTION
Judge the processors as the Linux jobs' vmstat summary is judged, against the logical CPUs (the diagnosing-ci-flakiness skill).
A disk whose writes take a second or more while the processors idle is what a test or a SQL server storing its files there
waits for: a transaction's commit waits for its log's write.

.PARAMETER Csv
The file Record-WindowsLoad.ps1 wrote.

.PARAMETER Top
How many of the seconds whose writes to C: took longest are listed.

.EXAMPLE
pwsh -NoProfile -File .github/scripts/Show-WindowsLoad.ps1 -Csv "$env:RUNNER_TEMP/windows-load.csv"
#>
param(
    [Parameter(Mandatory)][string]$Csv,
    [int]$Top = 10
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

if (-not (Test-Path $Csv)) {
    Write-Host "No load was recorded: $Csv doesn't exist."
    return
}
$samples = @(Import-Csv $Csv | ForEach-Object {
    $sample = [ordered]@{ Time = $_.Time }
    foreach ($column in $_.PSObject.Properties.Name | Where-Object { $_ -ne 'Time' }) { $sample[$column] = [double]$_.$column }
    [pscustomobject]$sample
})
if ($samples.Count -eq 0) {
    Write-Host 'No load samples were recorded.'
    return
}

function Get-Milliseconds([double]$seconds) { [Math]::Round($seconds * 1000) }

$processor = $samples | Measure-Object ProcessorBusyPercent -Average -Maximum
$queue = $samples | Measure-Object ProcessorQueue -Average -Maximum
Write-Host "logical CPUs: $([Environment]::ProcessorCount)"
Write-Host ('processors busy: avg={0:N0}% peak={1:N0}%   processor queue: avg={2:N1} peak={3:N0}   ({4} samples from {5} to {6})' -f
    $processor.Average, $processor.Maximum, $queue.Average, $queue.Maximum, $samples.Count, $samples[0].Time, $samples[-1].Time)

$drives = @($samples[0].PSObject.Properties.Name | Where-Object { $_ -like '*WriteSeconds' } | ForEach-Object { $_ -replace 'WriteSeconds$', '' })
foreach ($drive in $drives) {
    $writes = $samples | Measure-Object "${drive}WriteSeconds" -Average -Maximum
    $reads = $samples | Measure-Object "${drive}ReadSeconds" -Average -Maximum
    $diskQueue = $samples | Measure-Object "${drive}Queue" -Maximum
    $writesPerSecond = $samples | Measure-Object "${drive}WritesPerSecond" -Average
    $samplesAtLeastOneTenthSecond = @($samples | Where-Object "${drive}WriteSeconds" -GE 0.1).Count
    $samplesAtLeastOneSecond = @($samples | Where-Object "${drive}WriteSeconds" -GE 1).Count
    Write-Host ('{0}: writes took avg={1} ms, at most {2} ms, over 100 ms in {3} seconds and over 1 s in {4}; reads avg={5} ms, at most {6} ms; {7:N0} writes a second; queue peak={8}' -f
        $drive, (Get-Milliseconds $writes.Average), (Get-Milliseconds $writes.Maximum), $samplesAtLeastOneTenthSecond, $samplesAtLeastOneSecond,
        (Get-Milliseconds $reads.Average), (Get-Milliseconds $reads.Maximum), $writesPerSecond.Average, $diskQueue.Maximum)
}

$columns = @('Time') + @($drives | ForEach-Object {
    $drive = $_
    @{ Name = "${drive}: write ms"; Expression = [scriptblock]::Create("[Math]::Round(`$_.${drive}WriteSeconds * 1000)") }
    @{ Name = "${drive}: queue"; Expression = [scriptblock]::Create("`$_.${drive}Queue") }
}) + @(@{ Name = 'busy %'; Expression = { [Math]::Round($_.ProcessorBusyPercent) } })
Write-Host "----- the $Top seconds whose writes to $($drives[0]): took longest -----"
$samples | Sort-Object "$($drives[0])WriteSeconds" -Descending | Select-Object -First $Top | Select-Object $columns |
    Format-Table -AutoSize | Out-String -Width 200 | Write-Host
