# wip: The storage measurements of topic d7ece0419d194b98b7900496cd760cec again, on emptied tables, with the Receivers given
# minutes to catch up on MySQL. Revert this script once they are done.
$ErrorActionPreference = 'Continue' # A failed test is reported in its run's file, and the runs after it still run.
. ./load-development-commands.ps1
$env:MSBUILDDISABLENODEREUSE = '1'
dotnet build-server shutdown *> $null

$results = Join-Path $PWD 'measurement-results'
$allEngines = 'PgSql:Microsoft:NamedPipes', 'MySql:Microsoft:NamedPipes', 'MsSql:Microsoft:NamedPipes'
$env:COMPZE_MACHINE_SLOWNESS = '100'
$env:COMPZE_PERFORMANCE_TESTS_STRESS_TEST_ONLY = 'false'
Remove-Item Env:\COMPZE_MEASUREMENT_TRIAL -ErrorAction SilentlyContinue

foreach ($deletesAtOnce in $false, $true) {
    $name = if ($deletesAtOnce) { 'storage-on-emptied-tables-durable-delete' } else { 'storage-on-emptied-tables-durable-keep' }
    $env:COMPZE_MEASUREMENT_INBOX_DELETES_AT_ONCE = if ($deletesAtOnce) { 'true' } else { 'false' }
    $started = Get-Date
    "$name started $($started.ToString('HH:mm:ss')), durable: True, deletes at once: $deletesAtOnce" | Tee-Object -FilePath (Join-Path $results 'log.txt') -Append
    C-Test -NoBuild -ShowOutput -Filter 'FullyQualifiedName~InboxRetentionMeasurements.Storage' -Combinations $allEngines *>&1 | Out-String -Width 300 | Set-Content (Join-Path $results "$name.txt")
    "$name ended $((Get-Date).ToString('HH:mm:ss')), after $([int]((Get-Date) - $started).TotalSeconds) s, C-Test exit code $LASTEXITCODE" | Tee-Object -FilePath (Join-Path $results 'log.txt') -Append
}
