# wip: The measurements of topic d7ece0419d194b98b7900496cd760cec, run on threadripper. Revert this script once they are done.
# Runs from the checkout's root, after C-Build, and writes each run's output to measurement-results\.
param(
    [int]$ThroughputRounds = 3
)

$ErrorActionPreference = 'Continue' # A failed test is reported in its run's file, and the runs after it still run.
. ./load-development-commands.ps1
$env:MSBUILDDISABLENODEREUSE = '1'
dotnet build-server shutdown *> $null

$results = Join-Path $PWD 'measurement-results'
New-Item -ItemType Directory -Force $results | Out-Null
$combinations = 'PgSql:Microsoft:NamedPipes', 'MySql:Microsoft:NamedPipes', 'MsSql:Microsoft:NamedPipes'
$throughput = 'FullyQualifiedName~ExactlyOnceThroughputPerformanceTests'
$env:COMPZE_MACHINE_SLOWNESS = '100'
$env:COMPZE_MEASUREMENT_SECONDS_THE_LIMIT_ALLOWS = '10'
Remove-Item Env:\COMPZE_MEASUREMENT_TRIAL -ErrorAction SilentlyContinue

function Invoke-Measurement([string]$Name, [string]$Filter, [bool]$Durable, [bool]$DeletesAtOnce) {
    $env:COMPZE_PERFORMANCE_TESTS_STRESS_TEST_ONLY = if ($Durable) { 'false' } else { 'true' }
    $env:COMPZE_MEASUREMENT_INBOX_DELETES_AT_ONCE = if ($DeletesAtOnce) { 'true' } else { 'false' }
    $file = Join-Path $results "$Name.txt"
    $started = Get-Date
    "$Name started $($started.ToString('HH:mm:ss')), durable: $Durable, deletes at once: $DeletesAtOnce" | Tee-Object -FilePath (Join-Path $results 'log.txt') -Append
    C-Test -NoBuild -ShowOutput -Filter $Filter -Combinations $combinations *>&1 | Out-String -Width 300 | Set-Content $file
    "$Name ended $((Get-Date).ToString('HH:mm:ss')), after $([int]((Get-Date) - $started).TotalSeconds) s, C-Test exit code $LASTEXITCODE" | Tee-Object -FilePath (Join-Path $results 'log.txt') -Append
}

foreach ($round in 1..$ThroughputRounds) {
    Invoke-Measurement "throughput-durable-keep-$round" $throughput -Durable $true -DeletesAtOnce $false
    Invoke-Measurement "throughput-durable-delete-$round" $throughput -Durable $true -DeletesAtOnce $true
}

Invoke-Measurement 'retention-and-cleanup-durable' 'FullyQualifiedName~InboxRetentionMeasurements.Keeping' -Durable $true -DeletesAtOnce $false
Invoke-Measurement 'storage-durable-keep' 'FullyQualifiedName~InboxRetentionMeasurements.Storage' -Durable $true -DeletesAtOnce $false
Invoke-Measurement 'storage-durable-delete' 'FullyQualifiedName~InboxRetentionMeasurements.Storage' -Durable $true -DeletesAtOnce $true

Invoke-Measurement 'throughput-fastest-keep' $throughput -Durable $false -DeletesAtOnce $false
Invoke-Measurement 'throughput-fastest-delete' $throughput -Durable $false -DeletesAtOnce $true
