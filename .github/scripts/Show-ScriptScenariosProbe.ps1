# The hunt's probe (flake-hunt/script-scenarios-thread-pool only): sums up what ScriptScenarios' Probe and the scenarios' pwsh
# scripts logged in one run's folder, and with -Timeline prints all of it, merged in the order of time.

param(
    [Parameter(Mandatory)][string]$Folder,
    [switch]$Timeline
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

if (-not (Test-Path $Folder)) { "No probe folder at $Folder."; exit 0 }

$lines = foreach ($file in Get-ChildItem $Folder -Filter *.log) {
    $source = $file.BaseName
    foreach ($line in Get-Content $file.FullName) {
        if ($line -match '^(\d\d:\d\d:\d\d\.\d\d\d) (.*)$') {
            [PSCustomObject]@{ Time = [TimeSpan]::Parse($Matches[1]); Source = $source; Text = $Matches[2] }
        }
    }
}
$lines = @($lines | Sort-Object Time)

$stalls = @($lines | Where-Object Text -match '^pool stall: .* ran after (\d+) ms' | ForEach-Object { [int]($_.Text -replace '^pool stall: .* ran after (\d+) ms.*$', '$1') })
$longestStall = if ($stalls.Count) { ($stalls | Measure-Object -Maximum).Maximum } else { 0 }

# Each pwsh read's duration, from its start line to the next end line of the same process.
$reads = foreach ($group in $lines | Where-Object Source -like 'pwsh-*' | Group-Object Source) {
    $started = $null
    foreach ($line in $group.Group) {
        if ($line.Text -match '^(gh|Invoke-WebRequest) started') { $started = $line }
        elseif ($line.Text -match '^(gh|Invoke-WebRequest) ended' -and $started) {
            [PSCustomObject]@{ What = $Matches[1]; Milliseconds = [int]($line.Time - $started.Time).TotalMilliseconds }
            $started = $null
        }
    }
}
$ghReads = @($reads | Where-Object What -eq 'gh' | ForEach-Object Milliseconds)
$longestGhRead = if ($ghReads.Count) { ($ghReads | Measure-Object -Maximum).Maximum } else { 0 }

"Probe: pool stalls of 200 ms or more: $($stalls.Count), of 1 s or more: $(@($stalls | Where-Object { $_ -ge 1000 }).Count), of 3 s or more: $(@($stalls | Where-Object { $_ -ge 3000 }).Count), the longest $longestStall ms. gh reads: $($ghReads.Count), of 1 s or more: $(@($ghReads | Where-Object { $_ -ge 1000 }).Count), the longest $longestGhRead ms."

if ($Timeline) {
    "----- the probe's timeline -----"
    foreach ($line in $lines) { "$($line.Time.ToString('hh\:mm\:ss\.fff')) [$($line.Source)] $($line.Text)" }
}
