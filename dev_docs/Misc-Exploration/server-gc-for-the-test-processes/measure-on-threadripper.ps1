# Measures what server GC gives Compze's test runs: whole-suite runs of dotnet test on the default combinations, as
# C-Run-TestRun runs it, alternating the test processes on server GC and on workstation GC, through DOTNET_gcServer in
# their environment, which overrides their runtimeconfig.json and reaches the processes they start. One build serves
# both, so nothing but the GC differs. Run from the repository's root, on a machine of its own:
#
#   Follow the running-on-threadripper skill and Compze's build instructions to prepare the checkout.
#   From its root on threadripper, run ./dev_docs/Misc-Exploration/server-gc-for-the-test-processes/measure-on-threadripper.ps1.
#
# A sampler reads the test processes' server GC threads every 5 seconds (C-Get-ServerGcThreads), so that the output shows
# which GC each run's processes actually ran.

param([int]$UndisturbedRuns = 2)

$ErrorActionPreference = 'Stop'
$modulePath = (Resolve-Path ./DevScripts/Compze.psm1).Path
Import-Module $modulePath -DisableNameChecking

C-Build
if ($LASTEXITCODE) { throw 'The build failed.' }

Write-Host "`n=== System.GC.Server in the built runtimeconfig.json files ==="
Get-ChildItem test/*/bin/Debug/net11.0/*.runtimeconfig.json, samples/*/*/bin/Debug/net11.0/*.runtimeconfig.json -ErrorAction Ignore |
    ForEach-Object { [pscustomobject]@{ File = $_.Name; ServerGC = (Get-Content -Raw $_.FullName | ConvertFrom-Json).runtimeOptions.configProperties.'System.GC.Server' } } |
    Format-Table -AutoSize | Out-String -Width 200 | Write-Host

$env:COMPOSABLE_PERFORMANCE_TESTS_STRESS_TEST_ONLY = 'true'
$outputDirectory = Join-Path $env:TEMP 'server-gc-measurement'
$samplesPath = Join-Path $outputDirectory 'server-gc-thread-samples.csv'
$stopPath = Join-Path $outputDirectory 'stop-sampling'
New-Item -ItemType Directory -Force -Path $outputDirectory | Out-Null

$processNames = 'Compze.*', 'AccountManagement.*', 'testhost*', 'dotnet'
$sampler = Start-ThreadJob -ArgumentList $modulePath, $samplesPath, $stopPath, $processNames -ScriptBlock {
    param($modulePath, $samplesPath, $stopPath, $processNames)
    Import-Module $modulePath -DisableNameChecking
    while (-not (Test-Path $stopPath)) {
        $time = Get-Date
        C-Get-ServerGcThreads -Name $processNames | Select-Object @{ n = 'Time'; e = { $time.ToString('o') } }, Name, Id, ServerGcThreads |
            Export-Csv -Append -NoTypeInformation -Path $samplesPath
        Start-Sleep -Seconds 5
    }
}

$test = 'dotnet test Compze.AllProjects.slnx --no-build -m:8'
try {
    $comparison = C-Compare-Commands -CommandLines @{
        server      = "$test -e DOTNET_gcServer=1 -- xUnit.MaxParallelThreads=8"
        workstation = "$test -e DOTNET_gcServer=0 -- xUnit.MaxParallelThreads=8"
    } -OutputDirectory $outputDirectory -UndisturbedRuns $UndisturbedRuns -MaxOtherCoresBusy ([Environment]::ProcessorCount) -WarmUpRuns 1 -IncludeFailedRuns -TimeLimitMinutes 90
} finally {
    New-Item -ItemType File -Force -Path $stopPath | Out-Null
    $sampler | Wait-Job -Timeout 60 | Remove-Job -Force
}

Write-Host "`n=== Summary ==="
$comparison | Select-Object Name, UndisturbedRuns, MedianSeconds, MinimumSeconds, MedianProcessorSeconds, MedianPeakJobMemoryMegabytes |
    Format-Table -AutoSize | Out-String -Width 200 | Write-Host

Write-Host "=== Each run, in the order they ran, warm-up runs left out ==="
$runs = $comparison | ForEach-Object { $name = $_.Name; $_.Runs | Select-Object @{ n = 'Setting'; e = { $name } }, * }
$runs | Sort-Object { (Get-Item $_.Log).CreationTime } |
    Select-Object Setting, ElapsedSeconds, CommandProcessorSeconds, OtherProcessorSeconds, PeakJobMemoryMegabytes, PeakProcessMemoryMegabytes, ExitCode, @{ n = 'Log'; e = { Split-Path -Leaf $_.Log } } |
    Format-Table -AutoSize | Out-String -Width 250 | Write-Host

Write-Host "=== The server GC threads of each run's processes, warm-up runs included: the most any process of a name had, and how many processes of the name had some and none ==="
$samples = @(Import-Csv $samplesPath)
foreach ($log in Get-ChildItem $outputDirectory -Filter *.log | Sort-Object CreationTime) {
    $during = @($samples | Where-Object { $time = [datetime]$_.Time; $time -ge $log.CreationTime -and $time -le $log.LastWriteTime })
    Write-Host "-- $($log.Name)"
    $during | Group-Object Name | ForEach-Object {
        $byProcess = $_.Group | Group-Object Id | ForEach-Object { ($_.Group.ServerGcThreads | ForEach-Object { [int]$_ } | Measure-Object -Maximum).Maximum }
        [pscustomobject]@{
            Name                      = $_.Name
            MostServerGcThreads       = ($byProcess | Measure-Object -Maximum).Maximum
            ProcessesWithServerGc     = @($byProcess | Where-Object { $_ -gt 0 }).Count
            ProcessesWithoutServerGc  = @($byProcess | Where-Object { $_ -eq 0 }).Count
        }
    } | Sort-Object Name | Format-Table -AutoSize | Out-String -Width 200 | Write-Host
}

Write-Host "=== Each run's test assemblies, as dotnet test reported them ==="
foreach ($log in Get-ChildItem $outputDirectory -Filter *.log | Sort-Object CreationTime) {
    Write-Host "-- $($log.Name)"
    Select-String -Path $log.FullName -Pattern '^\s*(Passed|Failed)!' | ForEach-Object { Write-Host $_.Line.Trim() }
}
