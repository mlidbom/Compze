# wip: the hunt for SQL Server statements that arrive garbled. Runs Compze.Sql.InternalSpecifications on SQL Server in
# -Concurrent test processes at once, -Rounds times, and prints each failure with the history the probe wrote of its
# physical connection (test/Compze.Sql.InternalSpecifications/SqlServerPhysicalConnectionHistory.cs).
param([int] $Rounds = 20, [int] $Concurrent = 4, [string] $Filter = '', [switch] $History)

$ErrorActionPreference = 'Stop'
dotnet build test/Compze.Sql.InternalSpecifications -v q -nologo
if ($LASTEXITCODE -ne 0) { throw 'The build failed.' }
$output = 'test/Compze.Sql.InternalSpecifications/bin/Debug/net11.0'
Set-Content "$output/TestUsingPluggableComponentCombinations" "MsSql:Microsoft:NamedPipes`nMsSql:Autofac:Tcp`n"
$results = Join-Path (Get-Location) 'HuntResults'
Remove-Item -Recurse -Force $results -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Force $results | Out-Null
$env:COMPZE_TEST_DIAGNOSTICS_DIRECTORY = Join-Path $results 'diagnostics'
$env:COMPZE_SQL_CONNECTION_HISTORY = if ($History) { '1' } else { '' }
$histories = Join-Path $env:COMPZE_TEST_DIAGNOSTICS_DIRECTORY 'sql-physical-connection-history'
$failedRuns = 0
for ($round = 1; $round -le $Rounds; $round++) {
   $logs = 1..$Concurrent | ForEach-Object { Join-Path $results "round-$round-process-$_.log" }
   $processes = $logs | ForEach-Object {
      $log = $_
      $arguments = @('test', "$output/Compze.Sql.InternalSpecifications.dll")
      if ($Filter) { $arguments += @('--filter', $Filter) }
      Start-Process dotnet -ArgumentList $arguments -RedirectStandardOutput $log -RedirectStandardError "$log.err" -NoNewWindow -PassThru
   }
   $processes | Wait-Process
   for ($index = 0; $index -lt $Concurrent; $index++) {
      $log = $logs[$index]
      if ($processes[$index].ExitCode -ne 0) {
         $failedRuns++
         Write-Host "===== Round $round, process $($index + 1) failed ====="
         Get-Content $log | Where-Object { $_ -match '^\s+Failed |Error Message|SqlException|Exception :' }
      }
   }
   Write-Host "Round $round of $Rounds done: $failedRuns failed runs so far."
}
if (Test-Path $histories) {
   foreach ($history in Get-ChildItem $histories) { Write-Host "===== $($history.Name) ====="; Get-Content $history }
}
Write-Host "$failedRuns of $($Rounds * $Concurrent) runs failed."
