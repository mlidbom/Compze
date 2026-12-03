# NOTE: Scripts that make changes should NOT log everything they do. They should only write output if something goes wrong.
function C-Set-TestDatabaseServers {
    <#
    .SYNOPSIS
    Chooses the machine whose SQL Server, PostgreSQL and MySQL the tests use: this one, or another on the network

    .DESCRIPTION
    The tests reserve their SQL Server, PostgreSQL and MySQL databases from the DbPool service whose registry server a user
    environment variable names, or from one on this machine at port 7531 when it isn't set:

        COMPOSABLE_DBPOOL_SERVICE

    A service on this machine (C-Start-DbPoolService) and the DbPool service's own specifications own the servers that
    three more user environment variables name:

        COMPOSABLE_MSSQL_DATABASE_POOL_MASTER_CONNECTIONSTRING
        COMPOSABLE_PGSQL_DATABASE_POOL_MASTER_CONNECTIONSTRING
        COMPOSABLE_MYSQL_DATABASE_POOL_MASTER_CONNECTIONSTRING

    With -Computer, all four name that machine: the service at its port 7531, and the servers with the development
    credentials CI uses as well, sa for SQL Server, postgres and root, each with the password Development!1. A name is
    resolved to its IPv4 address, which is what the other machine's PostgreSQL lets in. Each server's port and the
    service's are tried first, then a login with each connection string, and nothing is changed unless the service answers
    and all three servers let this machine in. The logins are made by LogInToTestDatabaseServers.cs, beside this command,
    which dotnet run builds the first time.

    With -ThisMachine, the four variables are removed, so the tests look for a service on this machine, which owns the
    servers on this machine.

    The variables are set for the user and for this PowerShell session. Processes already running keep what they had:
    restart Rider, and with it NCrunch, and other terminals, for them to follow.

    What the other machine needs: a DbPool service at port 7531, as the service's README installs one; each server
    reachable from this one (TCP/IP enabled on SQL Server, mixed-mode authentication and sa enabled; a pg_hba.conf line for
    this machine's subnet; a MySQL root@'%'); and its firewall letting in 1433, 5432 and 3306, and the service's program.

    Every PostgreSQL the tests use, on this machine or another, has lc_messages set to 'C':

        ALTER SYSTEM SET lc_messages = 'C'; SELECT pg_reload_conf();

    No restart is needed. On Windows, each new connection's server process otherwise turns the Windows locale name
    into an ISO one by reading through every locale Windows knows, and processes that start side by side contend for
    the registry's lock while they do it. That was about a third of PostgreSQL's processor time in our specifications.
    'C' changes only the language of the server's messages, to PostgreSQL's own English; error codes, sorting and
    formatting stay the same. On Linux, such as CI's containers, the lookup doesn't happen, so it changes nothing there.

    Without either switch, it shows which servers the tests use now.

    .PARAMETER Computer
    The machine whose DbPool service and servers the tests are to use, by name or IPv4 address, such as threadripper

    .PARAMETER ThisMachine
    The tests are to use this machine's servers

    .EXAMPLE
    C-Set-TestDatabaseServers -Computer threadripper

    .EXAMPLE
    C-Set-TestDatabaseServers -ThisMachine

    .EXAMPLE
    C-Set-TestDatabaseServers
    Shows which servers the tests use now
    #>
    [CmdletBinding(DefaultParameterSetName = 'Show')]
    [Diagnostics.CodeAnalysis.SuppressMessageAttribute('PSUseApprovedVerbs', '')]
    [Diagnostics.CodeAnalysis.SuppressMessageAttribute('PSUseShouldProcessForStateChangingFunctions', '', Justification = 'A development setting that the same command switches back')]
    param(
        [Parameter(ParameterSetName = 'Computer', Mandatory)]
        [string]$Computer,

        [Parameter(ParameterSetName = 'ThisMachine', Mandatory)]
        [switch]$ThisMachine
    )

    $service = @{ Variable = 'COMPOSABLE_DBPOOL_SERVICE'; Port = 7531; ValueFor = { param($address) "$($address):7531" } }
    $servers = @(
        @{ Variable = 'COMPOSABLE_MSSQL_DATABASE_POOL_MASTER_CONNECTIONSTRING'; Port = 1433; ValueFor = { param($address) "Data Source=$address;Initial Catalog=master;User Id=sa;Password=Development!1;TrustServerCertificate=True;" } }
        @{ Variable = 'COMPOSABLE_PGSQL_DATABASE_POOL_MASTER_CONNECTIONSTRING'; Port = 5432; ValueFor = { param($address) "Host=$address;Database=postgres;Username=postgres;Password=Development!1;" } }
        @{ Variable = 'COMPOSABLE_MYSQL_DATABASE_POOL_MASTER_CONNECTIONSTRING'; Port = 3306; ValueFor = { param($address) "Server=$address;Database=mysql;Uid=root;Pwd=Development!1;" } }
    )
    $settings = @($service) + $servers

    switch ($PSCmdlet.ParameterSetName) {
        'Show' {
            foreach ($setting in $settings) {
                $value = [Environment]::GetEnvironmentVariable($setting.Variable, 'User')
                $shown = if ($null -eq $value) { '(not set: this machine)' }
                         elseif ($value -eq '') { '(empty: this machine)' }
                         else { $value }
                Write-Host ("{0}: {1}" -f $setting.Variable, $shown)
            }
        }
        'ThisMachine' {
            foreach ($setting in $settings) {
                [Environment]::SetEnvironmentVariable($setting.Variable, $null, 'User')
                Set-Item -Path "Env:$($setting.Variable)" -Value $null
            }
        }
        'Computer' {
            $address = Resolve-IPv4AddressOf $Computer
            $unreachable = $settings | Where-Object { -not (Test-TcpPortAnswers -Address $address -Port $_.Port) } | ForEach-Object { $_.Port }
            if ($unreachable) {
                throw "$Computer ($address) doesn't answer on port(s) $($unreachable -join ', '), of the DbPool service ($($service.Port)) and the SQL servers. Nothing was changed."
            }
            $connectionStrings = $servers | ForEach-Object { & $_.ValueFor $address }
            $refusals = dotnet run --file (Join-Path $PSScriptRoot 'Internals/LogInToTestDatabaseServers.cs') -- @connectionStrings
            if ($LASTEXITCODE -ne 0) {
                throw "$Computer ($address) doesn't let this machine log in. Nothing was changed.`n$($refusals -join "`n")"
            }
            foreach ($setting in $settings) {
                $value = & $setting.ValueFor $address
                [Environment]::SetEnvironmentVariable($setting.Variable, $value, 'User')
                Set-Item -Path "Env:$($setting.Variable)" -Value $value
            }
        }
    }
}

function Resolve-IPv4AddressOf([string]$computer) {
    $address = [Net.Dns]::GetHostAddresses($computer) | Where-Object AddressFamily -eq 'InterNetwork' | Select-Object -First 1
    if (-not $address) { throw "$computer has no IPv4 address." }
    $address.IPAddressToString
}

function Test-TcpPortAnswers([string]$Address, [int]$Port) {
    $client = [Net.Sockets.TcpClient]::new()
    try { $client.ConnectAsync($Address, $Port).Wait(3000) }
    catch [AggregateException] { $false }
    finally { $client.Dispose() }
}
