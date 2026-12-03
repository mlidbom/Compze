# NOTE: Scripts that make changes should NOT log everything they do. They should only write output if something goes wrong.
function C-Start-DbPoolService {
    <#
    .SYNOPSIS
    Starts this checkout's DbPool service in the background, for the tests of this machine to reserve their PostgreSQL, MySQL and SQL Server databases from

    .DESCRIPTION
    The PostgreSQL, MySQL and SQL Server tests reserve their databases from a DbPool service: the one the environment variable
    COMPOSABLE_DBPOOL_SERVICE names, as threadripper:7531, or the one on this machine at port 7531 when it isn't set. This starts
    one on this machine, from this checkout's build (C-Build first), and returns once its registry server takes connections.
    C-Stop-DbPoolService stops it.

    It owns the SQL instances the master connection strings name, as the tests of this machine always found them: the
    environment variables COMPOSABLE_MSSQL_DATABASE_POOL_MASTER_CONNECTIONSTRING, COMPOSABLE_PGSQL_DATABASE_POOL_MASTER_CONNECTIONSTRING
    and COMPOSABLE_MYSQL_DATABASE_POOL_MASTER_CONNECTIONSTRING, or the servers on this machine with the development credentials.
    Its configuration file and its log are in a folder of its own under $env:TEMP\Compze.DbPool.Service.

    It listens on this machine only (127.0.0.1) unless given -ListenOn, an address other machines can reach it at.

    .PARAMETER Port
    The port of the service's registry server: 7531, where the tests find a service on their own machine, unless given

    .PARAMETER PoolName
    The name the service's databases go by on each SQL instance: compze_dbpool unless given. Two services with the same pool
    name can't own the same instance at once.

    .PARAMETER ListenOn
    The IP address of this machine the service's endpoint listens on: 127.0.0.1 unless given

    .EXAMPLE
    C-Start-DbPoolService; C-Test -Combinations 'PgSql:Microsoft:SystemTextJson:AspNetCore'; C-Stop-DbPoolService
    #>
    [CmdletBinding()]
    [Diagnostics.CodeAnalysis.SuppressMessageAttribute('PSUseApprovedVerbs', '')]
    [Diagnostics.CodeAnalysis.SuppressMessageAttribute('PSUseShouldProcessForStateChangingFunctions', '', Justification = 'Starts a development process that C-Stop-DbPoolService stops')]
    param(
        [int]$Port = 7531,
        [string]$PoolName = 'compze_dbpool',
        [string]$ListenOn = '127.0.0.1'
    )

    $service = Get-DbPoolServiceOfThisCheckout
    if (Test-Path $service.ProcessIdFile) {
        $running = Get-Process -Id (Get-Content $service.ProcessIdFile) -ErrorAction SilentlyContinue
        if ($running) { throw "This checkout's DbPool service already runs, as process $($running.Id). C-Stop-DbPoolService stops it." }
    }
    if (-not (Test-Path $service.Program)) { throw "There is no build of the DbPool service at $($service.Program): run C-Build first." }

    New-Item -ItemType Directory -Force $service.Folder | Out-Null
    $masterConnectionString = @{
        PostgreSql   = [Environment]::GetEnvironmentVariable('COMPOSABLE_PGSQL_DATABASE_POOL_MASTER_CONNECTIONSTRING') ?? 'Host=localhost;Database=postgres;Username=postgres;Password=Development!1;'
        MySql        = [Environment]::GetEnvironmentVariable('COMPOSABLE_MYSQL_DATABASE_POOL_MASTER_CONNECTIONSTRING') ?? 'Server=localhost;Database=mysql;Uid=root;Pwd=Development!1;'
        MicrosoftSql = [Environment]::GetEnvironmentVariable('COMPOSABLE_MSSQL_DATABASE_POOL_MASTER_CONNECTIONSTRING') ?? 'Data Source=localhost;Initial Catalog=master;Integrated Security=True;TrustServerCertificate=True;'
    }
    [ordered]@{
        ListenOn           = $ListenOn
        RegistryServerPort = $Port
        PoolName           = $PoolName
        PostgreSql         = $masterConnectionString.PostgreSql
        MySql              = $masterConnectionString.MySql
        MicrosoftSql       = $masterConnectionString.MicrosoftSql
    } | ConvertTo-Json | Set-Content $service.ConfigurationFile -Encoding utf8

    # No window: a console program started without one to inherit gets a terminal window of its own here.
    $startInfo = [Diagnostics.ProcessStartInfo]::new('pwsh')
    $startInfo.UseShellExecute = $false
    $startInfo.CreateNoWindow = $true
    $runTheService = "& dotnet '$($service.Program)' run --configuration '$($service.ConfigurationFile)' *> '$($service.LogFile)'"
    foreach ($argument in @('-NoProfile', '-NonInteractive', '-Command', $runTheService)) { $startInfo.ArgumentList.Add($argument) }
    $process = [Diagnostics.Process]::Start($startInfo)
    Set-Content $service.ProcessIdFile $process.Id

    $deadline = (Get-Date).AddSeconds(60)
    while (-not (Test-DbPoolServiceTakesConnections -Port $Port)) {
        if ($process.HasExited) { throw "The DbPool service ended before it took connections. Its log, $($service.LogFile):`n$(Get-Content $service.LogFile -Raw)" }
        if ((Get-Date) -gt $deadline) { throw "The DbPool service took no connections at port $Port within 60 seconds. Its log: $($service.LogFile)" }
        Start-Sleep -Milliseconds 250
    }
}

# Where this checkout's DbPool service runs from, and keeps its configuration, log and process id.
function Get-DbPoolServiceOfThisCheckout {
    $checkoutId = [BitConverter]::ToString([Security.Cryptography.SHA256]::HashData([Text.Encoding]::UTF8.GetBytes($script:CompzeRoot.ToLowerInvariant()))).Replace('-', '').Substring(0, 12)
    $folder = Join-Path ([IO.Path]::GetTempPath()) "Compze.DbPool.Service\$checkoutId"
    [PSCustomObject]@{
        Program           = Join-Path $script:CompzeRoot 'src\Compze.DbPool.Service\bin\Debug\net11.0\Compze.DbPool.Service.dll'
        Folder            = $folder
        ConfigurationFile = Join-Path $folder 'configuration.json'
        LogFile           = Join-Path $folder 'service.log'
        ProcessIdFile     = Join-Path $folder 'process.id'
    }
}

function Test-DbPoolServiceTakesConnections([int]$Port) {
    $client = [Net.Sockets.TcpClient]::new()
    try { $client.ConnectAsync('127.0.0.1', $Port).Wait(500) -and $client.Connected }
    catch { $false }
    finally { $client.Dispose() }
}
