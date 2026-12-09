# Prints what SQL Server LocalDB's own log says about a job's run (.github/actions/sql-server-on-windows starts it), as the Linux
# jobs print PostgreSQL's: how often it started up a database, which it does each time one that closed is used again, how often it
# flushed its plan cache, and each error it logged, with the end of the log. A SQL Server that is slow while the DbPool service's
# log says nothing may say why here.
#
# Usage: .github/scripts/Show-SqlServerLocalDbLog.ps1

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$log = Join-Path $env:LOCALAPPDATA 'Microsoft/Microsoft SQL Server Local DB/Instances/MSSQLLocalDB/error.log'
if (-not (Test-Path $log)) {
    Write-Host "SQL Server LocalDB wrote no log at $log."
    return
}
$lines = @(Get-Content $log)
$databaseStartUps = @($lines | Where-Object { $_ -match "Starting up database '(?!master|model|msdb|tempdb|mssqlsystemresource)" })
$planCacheFlushes = @($lines | Where-Object { $_ -match 'cachestore flush' })
Write-Host "Started up a database of the DbPool service's $($databaseStartUps.Count) times; flushed the plan cache $($planCacheFlushes.Count) times."
$databaseStartUps | Group-Object { if ($_ -match "Starting up database '([^']+)'") { $Matches[1] } } | Sort-Object Count -Descending |
    Select-Object -First 10 | ForEach-Object { Write-Host "  $($_.Count) start-ups: $($_.Name)" }
Write-Host '----- Its errors, each with the line after it -----'
for ($index = 0; $index -lt $lines.Count; $index++) {
    if ($lines[$index] -match '\bError: \d+') { Write-Host $lines[$index]; if ($index + 1 -lt $lines.Count) { Write-Host $lines[$index + 1] } }
}
Write-Host '----- The last 60 lines of its log -----'
$lines | Select-Object -Last 60 | ForEach-Object { Write-Host $_ }
