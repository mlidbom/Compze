function C-Measure-DatabaseServerConnections {
    <#
    .SYNOPSIS
    Samples client connections on the three DbPool servers while a PowerShell command runs.
    .DESCRIPTION
    Runs Command in a new pwsh in the current directory with this module imported. Before, during and after the
    command, records idle and active clients on each configured server, and the subset connected to DbPool databases.
    Each server excludes the connection taking its sample. Other workloads on the same servers count too.
    The CSV gives simultaneous counts per server. Summing separate idle and active maxima can overstate the peak.
    .EXAMPLE
    C-Measure-DatabaseServerConnections -Command 'C-Test -All -Combinations PgSql:Microsoft:SystemTextJson:AspNetCore,MySql:Microsoft:SystemTextJson:AspNetCore,MsSql:Microsoft:SystemTextJson:AspNetCore'
    #>
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)]
        [string]$Command,
        [ValidateRange(1, 60000)]
        [int]$IntervalMilliseconds = 1000,
        [string]$LogPath = (Join-Path $script:CompzeRoot "obj/database-server-connections-$(Get-Date -Format 'yyyyMMdd-HHmmss').csv")
    )

    $log = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($LogPath)
    [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($log)) | Out-Null
    $module = [Management.Automation.Language.CodeGeneration]::EscapeSingleQuotedStringContent((Join-Path $script:CompzeRoot 'DevScripts/Compze.psm1'))
    $workload = "`$ErrorActionPreference = 'Stop'; Import-Module '$module' -DisableNameChecking; $Command"
    dotnet run --file (Join-Path $PSScriptRoot 'Internals/MeasureDatabaseServerConnections.cs') -- $log $IntervalMilliseconds $workload
    if ($LASTEXITCODE -ne 0) { throw "Connection measurement or its command failed (exit $LASTEXITCODE). Samples: $log" }
    Write-Host "Database server connection samples: $log"
}
