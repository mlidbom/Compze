function C-Measure-DatabaseServerConnections {
    <#
    .SYNOPSIS
    Samples client connections on the three DbPool servers while a PowerShell command runs.
    .DESCRIPTION
    Runs Command in a new pwsh in the current directory with this module imported. Before, during and after the
    command, records idle and active clients on each configured server, and the subset connected to DbPool databases.
    Each server excludes the connection taking its sample. Other workloads on the same servers count too.
    The CSV gives simultaneous counts per server. Summing separate idle and active maxima can overstate the peak.
    .PARAMETER CountServerWork
    Also counts what the servers did for the command, and writes it beside the CSV as a .summary.md, which it prints: the
    physical connections each server started, from its own counters, so that none is missed however short it lived; the
    writes each made durable, by its own counters too: PostgreSQL's WAL, MySQL's fsyncs, SQL Server's log flushes; the
    most clients it had at once; and, for a server on this machine, the processes of its program that started and the
    processor time they used, with the whole machine's. On Windows, PostgreSQL serves each connection in a process of its
    own, which is what makes a physical connection expensive there. The times of the servers' processes are read every
    few milliseconds from Windows' list of the processes in session 0, where services run, which keeps about a sixth of
    one processor busy. A server that doesn't run as a service on this machine gets no processor time.
    For new client backends on a local PostgreSQL server that supplied no application name and showed lock-related SQL, the summary
    shows their most common sampled statements and how many distinct clients ran each.
    The .summary.json beside the CSV gives the run time, workload exit code and unrounded per-server figures.
    .PARAMETER WorkloadCheckout
    The Compze checkout whose module the workload imports. Defaults to the checkout providing the measuring command.
    Set it when comparing several checkouts with the same measuring command.
    .EXAMPLE
    C-Measure-DatabaseServerConnections -Command 'C-Test -All -Combinations PgSql:Microsoft:NamedPipes,MySql:Microsoft:NamedPipes,MsSql:Microsoft:NamedPipes'
    .EXAMPLE
    C-Measure-DatabaseServerConnections -CountServerWork -Command 'C-Test -All -Combinations PgSql:Microsoft:NamedPipes'
    #>
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)]
        [string]$Command,
        [switch]$CountServerWork,
        [ValidateRange(1, 60000)]
        [int]$IntervalMilliseconds = 1000,
        [string]$LogPath = (Join-Path $script:CompzeRoot "obj/database-server-connections-$(Get-Date -Format 'yyyyMMdd-HHmmss').csv"),
        [string]$WorkloadCheckout = $script:CompzeRoot
    )

    $log = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($LogPath)
    [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($log)) | Out-Null
    $module = [Management.Automation.Language.CodeGeneration]::EscapeSingleQuotedStringContent((Join-Path $WorkloadCheckout 'DevScripts/Compze.psm1'))
    $workload = "`$ErrorActionPreference = 'Stop'; Import-Module '$module' -DisableNameChecking; $Command"
    $programArguments = @($log, $IntervalMilliseconds, $workload) + @(if ($CountServerWork) { '--count-server-work' })
    dotnet run --file (Join-Path $PSScriptRoot 'Internals/MeasureDatabaseServerConnections.cs') -- @programArguments
    if ($LASTEXITCODE -ne 0) { throw "Connection measurement or its command failed (exit $LASTEXITCODE). Samples: $log" }
    Write-Host "Database server connection samples: $log"
}
