# Experimental branch only. Run at the root of its built checkout, on threadripper.
# Give it two other built Compze checkouts. Each runs the full suite against the same
# private MySQL 9.7 instance and DbPool service. Use a fresh results directory per run.
# Int32.MaxValue measures the current unlimited behaviour. Four measures the proposed
# shared limit on preparations. The service reports successful reservations per minute
# and first, median, 95th-percentile and maximum wait. suites.csv records both outcomes.
# -MaxParallelThreads controls the test classes each assembly may run concurrently.
# The SQL data directory is private to the trial and is retained with the evidence.
[CmdletBinding()]
param(
   [Parameter(Mandatory)][string]$FirstCheckout,
   [Parameter(Mandatory)][string]$SecondCheckout,
   [Parameter(Mandatory)][int]$MaximumPreparations,
   [Parameter(Mandatory)][string]$ResultsDirectory,
   [int]$MaxParallelThreads = 8
)
$ErrorActionPreference = 'Stop'
$serviceProgram = (Resolve-Path './test/Compze.Tests.DbPoolService.ChildProcess.Internals/bin/Debug/net11.0/Compze.Tests.DbPoolService.ChildProcess.Internals.dll').Path
$first = (Resolve-Path -LiteralPath $FirstCheckout).Path
$second = (Resolve-Path -LiteralPath $SecondCheckout).Path
if ($first -eq $second) { throw 'C-Test needs two separate output trees for its combination files.' }
$results = [IO.Directory]::CreateDirectory($ResultsDirectory).FullName
$serverDirectory = Join-Path $results 'mysql'
if (Test-Path -LiteralPath $serverDirectory) { throw "The trial already has server data in $serverDirectory." }
$serverTool = Join-Path $PSScriptRoot 'private_server.py'
$mysql = 'C:\Program Files\MySQL\MySQL Server 9.7'
$portProbe = [Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback, 0)
$portProbe.Start()
$port = $portProbe.LocalEndpoint.Port
$portProbe.Stop()
$env:MYSQL_MEASUREMENT_USER = 'root'
$env:MYSQL_MEASUREMENT_PASSWORD = [guid]::NewGuid().ToString('N')
$env:COMPOSABLE_MYSQL_DATABASE_POOL_MASTER_CONNECTIONSTRING = "Server=127.0.0.1;Port=$port;Database=mysql;Uid=root;Pwd=$env:MYSQL_MEASUREMENT_PASSWORD"
$env:COMPZE_MEASURE_MYSQL_PREPARATIONS = "$MaximumPreparations"
$config = Join-Path $results 'service.json'
$addressFile = Join-Path $results 'address'
$service = $null
$startedServer = $false
try {
   python $serverTool start $mysql $port $serverDirectory *> (Join-Path $results 'mysql-start.log')
   if ($LASTEXITCODE) { throw "Private MySQL did not start. See $results/mysql-start.log." }
   $startedServer = $true
   @{ListenOn='127.0.0.1'; RegistryServerPort=0; MySql=$env:COMPOSABLE_MYSQL_DATABASE_POOL_MASTER_CONNECTIONSTRING} | ConvertTo-Json | Set-Content -LiteralPath $config
   $startInfo = [Diagnostics.ProcessStartInfo]::new('dotnet')
   $startInfo.UseShellExecute = $false
   $startInfo.CreateNoWindow = $true
   $startInfo.RedirectStandardInput = $true
   $startInfo.RedirectStandardOutput = $true
   $startInfo.RedirectStandardError = $true
   foreach ($argument in $serviceProgram,'preparation_trial','run','--configuration',$config,'--address-file',$addressFile,'--stop-when-stdin-closes') { $startInfo.ArgumentList.Add($argument) }
   $service = [Diagnostics.Process]::Start($startInfo)
   $stdout = $service.StandardOutput.ReadToEndAsync()
   $stderr = $service.StandardError.ReadToEndAsync()
   $deadline = (Get-Date).AddMinutes(3)
   while (![IO.File]::Exists($addressFile)) {
      if ($service.HasExited -or (Get-Date) -ge $deadline) { throw 'The private DbPool service could not start.' }
      Start-Sleep -Milliseconds 100
   }
   $env:COMPOSABLE_DBPOOL_SERVICE = [IO.File]::ReadAllText($addressFile).Trim()
   "Testing against private MySQL on port $port and the private DbPool service at $env:COMPOSABLE_DBPOOL_SERVICE, maximum preparations $MaximumPreparations, classes per assembly $MaxParallelThreads."
   $jobs = foreach ($checkout in $first,$second) {
      $label = Split-Path $checkout -Leaf
      Start-Job -Name $label -ArgumentList $checkout,$results,$label,$MaxParallelThreads -ScriptBlock {
         param($checkout,$results,$label,$maxParallelThreads)
         Set-Location -LiteralPath $checkout
         Import-Module ./DevScripts/Compze.psm1 -DisableNameChecking
         $log = Join-Path $results "$label.log"
         $ErrorActionPreference = 'Stop'
         $started = Get-Date
         try {
            C-Test -NoBuild -All -MaxParallelThreads $maxParallelThreads -Combinations 'MySql:Microsoft:SystemTextJson:Tcp' -KeepResultsIn (Join-Path $results "$label-trx") *> $log
            $passed = $LASTEXITCODE -eq 0
         } catch {
            $_ | Out-String | Add-Content -LiteralPath $log
            $passed = $false
         }
         [pscustomobject]@{Checkout=$label; Passed=$passed; Started=$started; Ended=(Get-Date); Log=$log}
      }
   }
   $outcomes = $jobs | Receive-Job -Wait -AutoRemoveJob
   $outcomes | Select-Object Checkout,Passed,Started,Ended,Log | Export-Csv -LiteralPath (Join-Path $results 'suites.csv')
   $outcomes | Select-Object Checkout,Passed,Started,Ended | Format-Table | Out-String
} finally {
   try {
      if ($service) {
         $service.StandardInput.Close()
         if (!$service.WaitForExit(90000)) { $service.Kill(); $service.WaitForExit() }
         [IO.File]::WriteAllText((Join-Path $results 'service.log'),$stdout.GetAwaiter().GetResult() + $stderr.GetAwaiter().GetResult())
         $service.Dispose()
      }
   } finally {
      if ([IO.File]::Exists($config)) { [IO.File]::Delete($config) }
      if ($startedServer) {
         python $serverTool stop $mysql $port *> (Join-Path $results 'mysql-stop.log')
         if ($LASTEXITCODE) { throw "Private MySQL did not shut down. See $results/mysql-stop.log." }
      }
   }
}
Select-String -LiteralPath (Join-Path $results 'service.log') -Pattern 'MEASURED RESERVATIONS' | ForEach-Object Line
