<#
.SYNOPSIS
Measures how long DbPools take to lend databases from a DbPool service of the measurement's own, both built from this checkout.

.DESCRIPTION
Builds, in Release, the measurement program beside this script and the DbPool service's program as the service's specifications
run it (Compze.Tests.DbPoolService.ChildProcess.Internals). Starts that service for the pool lending_times, with the configuration
file given, beside any other service that owns the same SQL instances; measures each engine against it; and stops it.

The pool keeps its databases on the instances between runs, as an installed service's does, so a run lends databases that
earlier runs left. Run it at two commits, on the same machine, to compare them, as for a change to the protocol between the
DbPool's client and its service.

.PARAMETER ServiceConfiguration
The service's configuration file: the SQL instances it owns, ListenOn 127.0.0.1, and port 0, so that it runs beside a service
installed on the machine.

.PARAMETER Engines
The engines to measure, as the measurement program names them: PgSql, MySql and MsSql unless given.

.PARAMETER MeasurementOptions
More options for the measurement program, such as '--rounds', '50'.

.EXAMPLE
pwsh test/Compze.Tests.DbPoolLendingTimes/measure-against-a-service-of-its-own.ps1 -ServiceConfiguration $env:TEMP/lending-times.json
#>
param(
   [Parameter(Mandatory)] [string] $ServiceConfiguration,
   [string[]] $Engines = @('PgSql', 'MySql', 'MsSql'),
   [string[]] $MeasurementOptions = @()
)

$ErrorActionPreference = 'Stop'
$repository = (Resolve-Path "$PSScriptRoot/../..").Path
$serviceProgramProject = Join-Path $repository 'test/Compze.Tests.DbPoolService.ChildProcess.Internals'
$ServiceConfiguration = (Resolve-Path $ServiceConfiguration).Path

function Get-TheReleaseBuildOf([string] $project) {
   $name = Split-Path $project -Leaf
   dotnet build $project --configuration Release --nologo --verbosity quiet | Out-Host
   if ($LASTEXITCODE -ne 0) { throw "Building $name failed." }
   $built = Get-ChildItem (Join-Path $project 'bin/Release') -Recurse -Filter "$name.dll" | Select-Object -First 1
   if (-not $built) { throw "The build of $name produced no $name.dll under $project/bin/Release." }
   $built.FullName
}

$measurementProgram = Get-TheReleaseBuildOf $PSScriptRoot
$serviceProgram = Get-TheReleaseBuildOf $serviceProgramProject

$folder = New-Item -ItemType Directory (Join-Path ([IO.Path]::GetTempPath()) "dbpool-lending-times-$PID")
$addressFile = Join-Path $folder 'address'
$start = [Diagnostics.ProcessStartInfo]::new('dotnet')
foreach ($argument in $serviceProgram, 'lending_times', 'run', '--configuration', $ServiceConfiguration, '--address-file', $addressFile, '--stop-when-stdin-closes') { $start.ArgumentList.Add($argument) }
$start.RedirectStandardInput = $true
$start.RedirectStandardOutput = $true
$start.RedirectStandardError = $true
$start.UseShellExecute = $false
$start.CreateNoWindow = $true
$service = [Diagnostics.Process]::Start($start)
$whatItWrote = $service.StandardOutput.ReadToEndAsync(), $service.StandardError.ReadToEndAsync()
try {
   $startedBy = [DateTime]::UtcNow.AddSeconds(60)
   while (-not (Test-Path $addressFile)) {
      if ($service.HasExited) { throw "The DbPool service exited with $($service.ExitCode) before it wrote its address." }
      if ([DateTime]::UtcNow -gt $startedBy) { throw 'The DbPool service wrote no address within 60 seconds.' }
      Start-Sleep -Milliseconds 100
   }
   $address = (Get-Content $addressFile -Raw).Trim()
   foreach ($engine in $Engines) {
      dotnet $measurementProgram $engine --service $address @MeasurementOptions
      if ($LASTEXITCODE -ne 0) { throw "Measuring $engine failed." }
   }
}
finally {
   $service.StandardInput.Close()
   if (-not $service.WaitForExit(60000)) {
      $service.Kill($true)
      Write-Warning 'The DbPool service did not stop within 60 seconds of its standard input closing, and was killed.'
   }
   Write-Host "The DbPool service exited with $($service.ExitCode). It wrote:"
   $whatItWrote | ForEach-Object { Write-Host $_.Result }
   Remove-Item -Recurse -Force $folder
}
