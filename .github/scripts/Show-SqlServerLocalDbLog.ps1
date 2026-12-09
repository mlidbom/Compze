# Prints what SQL Server LocalDB's own log says about a job's run (.github/actions/sql-server-on-windows starts it), as the Linux
# jobs print PostgreSQL's: how often it started up the DbPool service's databases again after they were created, how often it
# flushed its plan cache, and each error it logged, with the end of the log. A SQL Server that is slow while the DbPool service's
# log says nothing may say why here.
#
# Creating a database of the DbPool service starts it up twice: CREATE DATABASE, then turning read-committed snapshot on. A
# start-up beyond those is SQL Server opening it again, as it does for a database with AUTO_CLOSE on whose last connection closed:
# what LocalDB did to every database of the service until DbPool 0.29.1-alpha, and a login waited for, up to its timeout.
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
$startUpsOfEachDatabase = @($lines | Where-Object { $_ -match "Starting up database '([^']+)'" } | ForEach-Object { $Matches[1] } |
    Where-Object { $_ -notin 'master', 'model', 'msdb', 'tempdb', 'mssqlsystemresource' } | Group-Object)
$ofTheService = @($startUpsOfEachDatabase | Where-Object Name -Like 'compze_dbpool_*')
$reopenings = [int]($ofTheService | ForEach-Object { [Math]::Max(0, $_.Count - 2) } | Measure-Object -Sum).Sum
$planCacheFlushes = @($lines | Where-Object { $_ -match 'cachestore flush' }).Count
Write-Host "Opened the DbPool service's $($ofTheService.Count) databases again $reopenings times after creating them; flushed the plan cache $planCacheFlushes times."
Write-Host 'The databases started up most often:'
$startUpsOfEachDatabase | Sort-Object Count -Descending | Select-Object -First 10 | ForEach-Object { Write-Host "  $($_.Count) start-ups: $($_.Name)" }
Write-Host '----- Its errors, each with the line after it -----'
for ($index = 0; $index -lt $lines.Count; $index++) {
    if ($lines[$index] -match '\bError: \d+') { Write-Host $lines[$index]; if ($index + 1 -lt $lines.Count) { Write-Host $lines[$index + 1] } }
}
Write-Host '----- The last 60 lines of its log -----'
$lines | Select-Object -Last 60 | ForEach-Object { Write-Host $_ }
