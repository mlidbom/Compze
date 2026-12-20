# Prints what SQL Server LocalDB's own log says about a job's run (.github/actions/sql-server-on-windows starts it), as the Linux
# jobs print PostgreSQL's: how often it started up the DbPool service's databases again after they were created, how often it
# flushed its plan cache, how long it took to create each of them, and each error it logged, with the end of the log. A SQL
# Server that is slow while the DbPool service's log says nothing may say why here.
#
# Creating a database of the DbPool service starts it up twice: CREATE DATABASE, then turning read-committed snapshot on. A
# start-up beyond those is SQL Server opening it again, as it does for a database with AUTO_CLOSE on whose last connection closed:
# what LocalDB did to every database of the service until DbPool 0.29.1-alpha, and a login waited for, up to its timeout.
#
# Usage: .github/scripts/Show-SqlServerLocalDbLog.ps1 [-Log <a copy of the log>]
param([string]$Log = (Join-Path $env:LOCALAPPDATA 'Microsoft/Microsoft SQL Server Local DB/Instances/MSSQLLocalDB/error.log'))

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

# How long CREATE DATABASE took for each database of the DbPool service, according to the log. It started when its session took the
# database's id ("FindFreeDatabaseID"), its files were made by the first start-up, and the second start-up, once
# read-committed snapshot was on, made it ready for the service to set up. A test that reserves a database waits for that
# while no database is ready, up to the service's deadline.
function Show-HowLongEachDatabaseOfTheServiceTookToCreate([string[]]$lines) {
    $whenEachSessionTookADatabaseId = @{}
    $creations = [ordered]@{}
    foreach ($line in $lines) {
        if ($line -notmatch '^(\d{4}-\d\d-\d\d \d\d:\d\d:\d\d\.\d\d) (\S+)\s+(.*)$') { continue }
        $time = [datetime]::ParseExact($Matches[1], 'yyyy-MM-dd HH:mm:ss.ff', [Globalization.CultureInfo]::InvariantCulture)
        $session = $Matches[2]
        $message = $Matches[3]
        if ($message -like '*FindFreeDatabaseID*') { $whenEachSessionTookADatabaseId[$session] = $time; continue }
        if ($message -notmatch "^Starting up database '(compze_dbpool_[^']+)'") { continue }
        $name = $Matches[1]
        if (-not $creations.Contains($name)) {
            $creations[$name] = [pscustomobject]@{ Name = $name; Began = $whenEachSessionTookADatabaseId[$session]; FilesMade = $time; Ready = $null }
        } elseif ($null -eq $creations[$name].Ready) {
            $creations[$name].Ready = $time
        }
    }
    $timed = @($creations.Values | Where-Object { $_.Began -and $_.Ready })
    Write-Host "----- How long CREATE DATABASE took for the DbPool service's $($creations.Count) databases -----"
    if ($timed.Count -eq 0) { return }
    $took = @($timed | ForEach-Object { ($_.Ready - $_.Began).TotalSeconds } | Sort-Object)
    Write-Host ('Ready {0:N1} s after startup at the median, {1:N1} s at most.' -f $took[[int][Math]::Floor($took.Count / 2)], $took[-1])
    foreach ($creation in $creations.Values) {
        $began = if ($creation.Began) { $creation.Began.ToString('HH:mm:ss.ff') } else { '(not in the log)' }
        $filesAfter = if ($creation.Began) { '{0,5:N1} s' -f ($creation.FilesMade - $creation.Began).TotalSeconds } else { '' }
        $readyAfter = if ($creation.Began -and $creation.Ready) { '{0,5:N1} s' -f ($creation.Ready - $creation.Began).TotalSeconds } else { '' }
        Write-Host "  $($creation.Name): started $began, its files made after $filesAfter, ready after $readyAfter"
    }
}

if (-not (Test-Path $Log)) {
    Write-Host "SQL Server LocalDB wrote no log at $Log."
    return
}
$lines = @(Get-Content $Log)
$startUpsOfEachDatabase = @($lines | Where-Object { $_ -match "Starting up database '([^']+)'" } | ForEach-Object { $Matches[1] } |
    Where-Object { $_ -notin 'master', 'model', 'msdb', 'tempdb', 'mssqlsystemresource' } | Group-Object)
$ofTheService = @($startUpsOfEachDatabase | Where-Object Name -Like 'compze_dbpool_*')
$reopenings = [int]($ofTheService | ForEach-Object { [Math]::Max(0, $_.Count - 2) } | Measure-Object -Sum).Sum
$planCacheFlushes = @($lines | Where-Object { $_ -match 'cachestore flush' }).Count
Write-Host "Opened the DbPool service's $($ofTheService.Count) databases again $reopenings times after creating them; flushed the plan cache $planCacheFlushes times."
Write-Host 'The databases started up most often:'
$startUpsOfEachDatabase | Sort-Object Count -Descending | Select-Object -First 10 | ForEach-Object { Write-Host "  $($_.Count) start-ups: $($_.Name)" }
Show-HowLongEachDatabaseOfTheServiceTookToCreate $lines
Write-Host '----- Its errors, each with the line after it -----'
for ($index = 0; $index -lt $lines.Count; $index++) {
    if ($lines[$index] -match '\bError: \d+') { Write-Host $lines[$index]; if ($index + 1 -lt $lines.Count) { Write-Host $lines[$index + 1] } }
}
Write-Host '----- The last 60 lines of its log -----'
$lines | Select-Object -Last 60 | ForEach-Object { Write-Host $_ }
