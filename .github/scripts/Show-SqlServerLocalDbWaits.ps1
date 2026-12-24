<#
.SYNOPSIS
Prints what SQL Server LocalDB waited for during a job's run (DbPool's action start-dbpool-service starts it): its waits, with
the longest single wait of each kind, the latches it waited for, and how long its reads and writes took on each drive.

.DESCRIPTION
A test that times out in SQL Server while the test process's thread pool is idle waited for the server: these say for what.
WRITELOG is a commit waiting for its log's write, PAGEIOLATCH_* a read of a data page, PREEMPTIVE_OS_WRITEFILEGATHER the
zeroing of a new file, such as CREATE DATABASE's log. The reads and writes are grouped by drive, by the kind of database (the
DbPool service's and the tests' own, tempdb, the instance's other system databases, and the resource database, which holds the
system procedures' code, beside LocalDB's program on C:) and by data file or log, with how long each took on average. SQL Server
counts all of them since the instance started.

A wait that ends in a timeout is counted too, for as long as it lasted: a command that timed out waiting for a lock shows as an
LCK_M_* wait at least that long. The first run of a system procedure in the instance reads its pages from the resource database,
one at a time: in CI run 48805197963, sp_rename's first run waited 30 s for C:.

When LocalDB doesn't run, such as in a job whose build failed before anything started it, it says only that.

.EXAMPLE
pwsh -NoProfile -File .github/scripts/Show-SqlServerLocalDbWaits.ps1
#>

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$instanceName = 'MSSQLLocalDB'
# A connection to an instance that doesn't run starts it, or times out, which would add a failure to the job's own.
if (-not (& SqlLocalDB.exe info $instanceName | Select-String '^State:\s+Running')) {
    Write-Host "The SQL Server LocalDB instance $instanceName doesn't run, so there are no waits to show."
    return
}

$instance = "(localdb)\$instanceName"
Import-Module SqlServer

function Show-Query([string]$title, [string]$query) {
    Write-Host "----- $title -----"
    Invoke-Sqlcmd -ServerInstance $instance -TrustServerCertificate -Query $query | Format-Table -AutoSize | Out-String -Width 250 | Write-Host
}

# The waits of the server's own idle tasks, which wait for work rather than for anything a request does.
$idleTaskWaits = @'
wait_type NOT LIKE N'SLEEP[_]%' AND wait_type NOT LIKE N'%[_]QUEUE' AND wait_type NOT LIKE N'%[_]SLEEP' AND wait_type NOT LIKE N'XE[_]%'
AND wait_type NOT LIKE N'BROKER[_]%' AND wait_type NOT LIKE N'PARALLEL[_]REDO%' AND wait_type NOT LIKE N'QDS[_]%' AND wait_type NOT LIKE N'HADR[_]%'
AND wait_type NOT LIKE N'PWAIT[_]%' AND wait_type NOT LIKE N'CLR[_]%' AND wait_type NOT LIKE N'FT[_]%'
AND wait_type NOT IN (N'CHKPT', N'DIRTY_PAGE_POLL', N'DISPATCHER_QUEUE_SEMAPHORE', N'FSAGENT', N'KSOURCE_WAKEUP', N'LOGMGR_QUEUE',
                      N'REQUEST_FOR_DEADLOCK_SEARCH', N'RESOURCE_QUEUE', N'SERVER_IDLE_CHECK', N'SOS_WORK_DISPATCHER',
                      N'SQLTRACE_BUFFER_FLUSH', N'SQLTRACE_INCREMENTAL_FLUSH_SLEEP', N'WAITFOR', N'WAIT_FOR_RESULTS',
                      N'WAIT_XTP_HOST_WAIT', N'WAIT_XTP_OFFLINE_CKPT_NEW_LOG', N'WAIT_XTP_CKPT_CLOSE', N'PREEMPTIVE_XE_GETTARGETSTATE',
                      N'PREEMPTIVE_XE_DISPATCHER', N'ONDEMAND_TASK_QUEUE', N'SNI_HTTP_ACCEPT', N'MEMORY_ALLOCATION_EXT',
                      N'PVS_PREALLOCATE', N'VDI_CLIENT_OTHER', N'SOS_SCHEDULER_YIELD_IDLE')
'@

Show-Query 'Its waits, the longest in all first' @"
SELECT TOP 15 wait_type AS WaitType, waiting_tasks_count AS Waits, CAST(wait_time_ms / 1000.0 AS decimal(10, 1)) AS Seconds,
       CAST(wait_time_ms * 1.0 / waiting_tasks_count AS decimal(10, 1)) AS AverageMs, max_wait_time_ms AS LongestMs
FROM sys.dm_os_wait_stats
WHERE waiting_tasks_count > 0 AND $idleTaskWaits
ORDER BY wait_time_ms DESC
"@

Show-Query 'Its waits, the longest single wait first' @"
SELECT TOP 10 wait_type AS WaitType, waiting_tasks_count AS Waits, max_wait_time_ms AS LongestMs
FROM sys.dm_os_wait_stats
WHERE waiting_tasks_count > 0 AND $idleTaskWaits
ORDER BY max_wait_time_ms DESC
"@

Show-Query 'Its waits for latches other than those of pages, by latch class, the longest in all first' @"
SELECT TOP 10 latch_class AS LatchClass, waiting_requests_count AS Waits, CAST(wait_time_ms / 1000.0 AS decimal(10, 1)) AS Seconds,
       max_wait_time_ms AS LongestMs
FROM sys.dm_os_latch_stats
WHERE waiting_requests_count > 0 AND latch_class <> N'BUFFER'
ORDER BY wait_time_ms DESC
"@

# Neither sys.master_files nor sys.dm_io_virtual_file_stats(NULL, NULL) has the resource database, 32767: sys.sysaltfiles has its
# files, and sys.dm_io_virtual_file_stats(32767, NULL) their reads and writes.
Show-Query 'Its reads and writes, by drive, kind of database and file' @"
WITH stats AS (
    SELECT database_id, file_id, num_of_reads, io_stall_read_ms, num_of_writes, io_stall_write_ms FROM sys.dm_io_virtual_file_stats(NULL, NULL)
    UNION ALL
    SELECT database_id, file_id, num_of_reads, io_stall_read_ms, num_of_writes, io_stall_write_ms FROM sys.dm_io_virtual_file_stats(32767, NULL)
),
files AS (
    SELECT database_id, file_id, physical_name, type_desc FROM sys.master_files
    UNION ALL
    SELECT dbid, fileid, filename, CASE WHEN groupid = 0 THEN N'LOG' ELSE N'ROWS' END FROM sys.sysaltfiles WHERE dbid = 32767
)
SELECT LEFT(files.physical_name, 3) AS Drive,
       CASE WHEN files.database_id = 32767 THEN 'resource' WHEN files.database_id = 2 THEN 'tempdb' WHEN files.database_id <= 4 THEN 'system' ELSE 'pool and tests' END AS Databases,
       files.type_desc AS Files, COUNT(*) AS FileCount,
       SUM(stats.num_of_writes) AS Writes, CAST(SUM(stats.io_stall_write_ms) * 1.0 / NULLIF(SUM(stats.num_of_writes), 0) AS decimal(10, 1)) AS AverageWriteMs,
       SUM(stats.num_of_reads) AS Reads, CAST(SUM(stats.io_stall_read_ms) * 1.0 / NULLIF(SUM(stats.num_of_reads), 0) AS decimal(10, 1)) AS AverageReadMs
FROM stats
JOIN files ON files.database_id = stats.database_id AND files.file_id = stats.file_id
GROUP BY LEFT(files.physical_name, 3), CASE WHEN files.database_id = 32767 THEN 'resource' WHEN files.database_id = 2 THEN 'tempdb' WHEN files.database_id <= 4 THEN 'system' ELSE 'pool and tests' END, files.type_desc
ORDER BY Drive, Databases, Files
"@
