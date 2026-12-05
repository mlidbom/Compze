# NOTE: Scripts that make changes should NOT log everything they do. They should only write output if something goes wrong.
function C-Update-InstalledDbPoolService {
    <#
    .SYNOPSIS
    Updates the DbPool service installed on this machine to a version, at a moment no test is connected to it

    .DESCRIPTION
    Finds the service compze-dbpool-service installed, as the Windows service Compze.DbPool.Service or as the scheduled task
    of that name, and waits until no client is connected to it: a restarted service knows nothing of the reservations made
    before, and resets every database it finds, even one a test still holds. It then stops the service, updates the tool
    where it is installed, starts the service again, and waits until it listens.

    A client is a connection to a port the service listens on from anywhere but the service itself: tests of this machine
    and of others. Updating the Windows service needs an elevated prompt. To update the service on another machine, run this
    file there, as through Invoke-Command -FilePath, and call the function in the same script block.

    .PARAMETER Version
    The version of the NuGet package Compze.DbPool.Service to update to, such as 0.3.4-alpha.

    .PARAMETER PatienceWithClients
    How long to wait for the last client to go before giving up, changing nothing.

    .EXAMPLE
    C-Update-InstalledDbPoolService -Version 0.3.4-alpha
    #>
    [CmdletBinding()]
    [Diagnostics.CodeAnalysis.SuppressMessageAttribute('PSUseApprovedVerbs', '')]
    [Diagnostics.CodeAnalysis.SuppressMessageAttribute('PSUseShouldProcessForStateChangingFunctions', '', Justification = 'A development command whose whole purpose is the update it is asked for')]
    param(
        [Parameter(Mandatory)] [string] $Version,
        [TimeSpan] $PatienceWithClients = [TimeSpan]::FromMinutes(90)
    )
    $ErrorActionPreference = 'Stop'

    $installed = Get-InstalledDbPoolService
    $deadline = [DateTime]::UtcNow + $PatienceWithClients
    while (($clients = @(Get-ClientsOfTheDbPoolService $installed.ProcessId)).Count -ne 0) {
        if ([DateTime]::UtcNow -gt $deadline) { throw "Clients were still connected to the DbPool service after $PatienceWithClients, so it is unchanged: $($clients -join '; ')" }
        Start-Sleep -Seconds 15
        $installed = Get-InstalledDbPoolService
    }

    & $installed.Stop
    while ($installed.ProcessId -ne 0 -and (Get-Process -Id $installed.ProcessId -ErrorAction SilentlyContinue)) { Start-Sleep -Milliseconds 500 }
    Push-Location $HOME
    try {
        # An array passed as a variable reaches dotnet as one argument each: splatting a one-element array, as @('-g'), passed 'g'.
        [string[]]$whereItIsInstalled = if ($installed.ToolFolder -eq (Join-Path $HOME '.dotnet\tools')) { '-g' } else { '--tool-path', $installed.ToolFolder }
        $arguments = @('tool', 'update') + $whereItIsInstalled + @('Compze.DbPool.Service', '--version', $Version)
        $output = dotnet $arguments 2>&1
        if ($LASTEXITCODE -ne 0) { Write-Error "Updating the tool failed, so the service runs the version it ran before: $output" }
    } finally {
        Pop-Location
        & $installed.Start
    }

    $startedBy = [DateTime]::UtcNow.AddSeconds(60)
    while (-not ($started = Get-InstalledDbPoolService).ProcessId -or -not (Get-PortsTheDbPoolServiceListensOn $started.ProcessId)) {
        if ([DateTime]::UtcNow -gt $startedBy) { throw "The DbPool service listened on no port within 60 seconds of its start. Its log, service.log, is beside its configuration file." }
        Start-Sleep -Seconds 1
    }
}

###################### Helper functions ######################

# The installed service: its process, if it runs, the folder of its tool, and how to stop and start it.
function Get-InstalledDbPoolService {
    $windowsService = Get-CimInstance Win32_Service -Filter "Name='Compze.DbPool.Service'"
    if ($windowsService) {
        return [pscustomobject]@{
            ProcessId  = [int]$windowsService.ProcessId
            ToolFolder = Split-Path (Get-ExecutableOfTheDbPoolService $windowsService.PathName)
            Stop       = { Stop-Service Compze.DbPool.Service }
            Start      = { Start-Service Compze.DbPool.Service }
        }
    }
    $task = Get-ScheduledTask -TaskName 'Compze.DbPool.Service' -ErrorAction SilentlyContinue
    if ($task) {
        $process = Get-CimInstance Win32_Process -Filter "Name='compze-dbpool-service.exe'" | Select-Object -First 1
        return [pscustomobject]@{
            ProcessId  = if ($process) { [int]$process.ProcessId } else { 0 }
            ToolFolder = Split-Path (Get-ExecutableOfTheDbPoolService "$($task.Actions[0].Execute) $($task.Actions[0].Arguments)")
            Stop       = { Stop-ScheduledTask -TaskName 'Compze.DbPool.Service' }
            Start      = { Start-ScheduledTask -TaskName 'Compze.DbPool.Service' }
        }
    }
    throw 'No DbPool service is installed on this machine: neither the Windows service Compze.DbPool.Service nor the scheduled task of that name.'
}

# The path of compze-dbpool-service.exe in the command line that starts it, quoted or not.
function Get-ExecutableOfTheDbPoolService([string]$CommandLine) {
    $executable = [regex]::Match($CommandLine, '[A-Za-z]:\\[^"]*?compze-dbpool-service\.exe').Value
    if (-not $executable) { throw "No compze-dbpool-service.exe in the command line that starts the DbPool service: $CommandLine" }
    return $executable
}

# The service's TCP sockets over IPv4 and IPv6, from netstat, each as its fields: protocol, local end, remote end, state, process.
function Get-ConnectionsOfTheDbPoolService([int]$ProcessId) {
    netstat -ano | ForEach-Object { , ($_.Trim() -split '\s+') } | Where-Object { $_.Count -eq 5 -and $_[0] -eq 'TCP' -and $_[4] -eq "$ProcessId" }
}

function Get-PortsTheDbPoolServiceListensOn([int]$ProcessId) {
    Get-ConnectionsOfTheDbPoolService $ProcessId | Where-Object { $_[3] -eq 'LISTENING' } | ForEach-Object { ($_[1] -split ':')[-1] }
}

# The connections to a port the service listens on from anywhere but the service itself, which also connects to its own registry.
function Get-ClientsOfTheDbPoolService([int]$ProcessId) {
    if ($ProcessId -eq 0) { return }
    $connections = @(Get-ConnectionsOfTheDbPoolService $ProcessId)
    $listening = @($connections | Where-Object { $_[3] -eq 'LISTENING' } | ForEach-Object { ($_[1] -split ':')[-1] })
    $ownEnds = @($connections | ForEach-Object { $_[1] })
    $connections | Where-Object { $_[3] -eq 'ESTABLISHED' -and $listening -contains ($_[1] -split ':')[-1] -and $ownEnds -notcontains $_[2] } | ForEach-Object { "$($_[2]) to $($_[1])" }
}
