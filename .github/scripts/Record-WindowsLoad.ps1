<#
.SYNOPSIS
Records the load of a Windows runner once a second until it is stopped: the processors' busy time and queue, and for each of
the drives C: and D:, how long their reads and writes took and how many waited.

.DESCRIPTION
The Windows counterpart of the vmstat recording the Linux jobs make (.github/actions/build-and-test). A runner's C: is its
operating-system disk, whose writes have stalled for seconds, and D: is a disk of its own: a SQL server or a test that stores its
files on C: waits for those stalls, with the processors idle (the diagnosing-ci-flakiness skill).

Each sample is a line of the CSV file, written as it is taken, so a recording ended by killing its process preserves every sample.
Show-WindowsLoad.ps1 summarizes it. A disk's time per read or write is the average over the reads or writes that ended within
the second, so a write that waited ten seconds shows in the second it ended, and the queue shows those still waiting.

.PARAMETER Csv
The file the samples are written to, replacing it.

.PARAMETER Drives
The letters of the drives whose reads and writes are recorded: C and D, a runner's two, unless given.

.EXAMPLE
pwsh -NoProfile -File .github/scripts/Record-WindowsLoad.ps1 -Csv "$env:RUNNER_TEMP/windows-load.csv"
#>
param(
    [Parameter(Mandatory)][string]$Csv,
    [string[]]$Drives = @('C', 'D')
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$counters = [ordered]@{
    ProcessorBusyPercent = '\Processor(_Total)\% Processor Time'
    ProcessorQueue       = '\System\Processor Queue Length'
}
foreach ($drive in $Drives) {
    $counters["${drive}WriteSeconds"] = "\LogicalDisk(${drive}:)\Avg. Disk sec/Write"
    $counters["${drive}ReadSeconds"] = "\LogicalDisk(${drive}:)\Avg. Disk sec/Read"
    $counters["${drive}WritesPerSecond"] = "\LogicalDisk(${drive}:)\Disk Writes/sec"
    $counters["${drive}Queue"] = "\LogicalDisk(${drive}:)\Current Disk Queue Length"
}

$writer = [IO.StreamWriter]::new($Csv, $false)
$writer.AutoFlush = $true
$writer.WriteLine((@('Time') + @($counters.Keys)) -join ',')
Get-Counter -Counter @($counters.Values) -SampleInterval 1 -Continuous | ForEach-Object {
    $valueOfEachCounter = @{}
    # A sample's path starts with the machine's name, \\runnervm...: what follows it is the counter as requested, in lower case.
    foreach ($sample in $_.CounterSamples) { $valueOfEachCounter[($sample.Path -replace '^\\\\[^\\]+', '')] = $sample.CookedValue }
    $values = foreach ($counter in $counters.Values) {
        [Math]::Round($valueOfEachCounter[$counter.ToLowerInvariant()], 4).ToString([Globalization.CultureInfo]::InvariantCulture)
    }
    $writer.WriteLine((@($_.Timestamp.ToUniversalTime().ToString('HH:mm:ss')) + @($values)) -join ',')
}
