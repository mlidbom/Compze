# wip: The follow-up measurements of topic d7ece0419d194b98b7900496cd760cec, run on threadripper after the throughput rounds of
# Run-InboxRetentionMeasurements.ps1, whose retention run was stopped for a cleanup batch statement that sorted the whole table:
# that run again with the batch statement fixed, the storage runs, the server's work per handled tessage, and more rounds of
# MySQL's throughput, whose first rounds varied. Revert this script once they are done.
$ErrorActionPreference = 'Continue' # A failed test is reported in its run's file, and the runs after it still run.
. ./load-development-commands.ps1
$env:MSBUILDDISABLENODEREUSE = '1'
dotnet build-server shutdown *> $null

$results = Join-Path $PWD 'measurement-results'
New-Item -ItemType Directory -Force $results | Out-Null
$allEngines = 'PgSql:Microsoft:NamedPipes', 'MySql:Microsoft:NamedPipes', 'MsSql:Microsoft:NamedPipes'
$env:COMPZE_MACHINE_SLOWNESS = '100'
$env:COMPZE_MEASUREMENT_SECONDS_THE_LIMIT_ALLOWS = '10'
$env:COMPZE_PERFORMANCE_TESTS_STRESS_TEST_ONLY = 'false'
Remove-Item Env:\COMPZE_MEASUREMENT_TRIAL -ErrorAction SilentlyContinue

function Invoke-Measurement([string]$Name, [string]$Filter, [string[]]$Combinations, [bool]$DeletesAtOnce) {
    $env:COMPZE_MEASUREMENT_INBOX_DELETES_AT_ONCE = if ($DeletesAtOnce) { 'true' } else { 'false' }
    $file = Join-Path $results "$Name.txt"
    $started = Get-Date
    "$Name started $($started.ToString('HH:mm:ss')), durable: True, deletes at once: $DeletesAtOnce" | Tee-Object -FilePath (Join-Path $results 'log.txt') -Append
    C-Test -NoBuild -ShowOutput -Filter $Filter -Combinations $Combinations *>&1 | Out-String -Width 300 | Set-Content $file
    "$Name ended $((Get-Date).ToString('HH:mm:ss')), after $([int]((Get-Date) - $started).TotalSeconds) s, C-Test exit code $LASTEXITCODE" | Tee-Object -FilePath (Join-Path $results 'log.txt') -Append
}

Invoke-Measurement 'retention-and-cleanup-durable' 'FullyQualifiedName~InboxRetentionMeasurements.Keeping' $allEngines -DeletesAtOnce $false
Invoke-Measurement 'storage-durable-keep' 'FullyQualifiedName~InboxRetentionMeasurements.Storage' $allEngines -DeletesAtOnce $false
Invoke-Measurement 'storage-durable-delete' 'FullyQualifiedName~InboxRetentionMeasurements.Storage' $allEngines -DeletesAtOnce $true
Invoke-Measurement 'server-work-durable-keep-1' 'FullyQualifiedName~InboxRetentionMeasurements.Server' $allEngines -DeletesAtOnce $false
Invoke-Measurement 'server-work-durable-delete-1' 'FullyQualifiedName~InboxRetentionMeasurements.Server' $allEngines -DeletesAtOnce $true

foreach ($round in 4..6) {
    Invoke-Measurement "throughput-durable-keep-$round" 'FullyQualifiedName~ExactlyOnceThroughputPerformanceTests' 'MySql:Microsoft:NamedPipes' -DeletesAtOnce $false
    Invoke-Measurement "throughput-durable-delete-$round" 'FullyQualifiedName~ExactlyOnceThroughputPerformanceTests' 'MySql:Microsoft:NamedPipes' -DeletesAtOnce $true
}
