<#
.SYNOPSIS
Keeps a drive busy with writes that bypass the cache until a file appears: a flake hunt's way to make a Windows runner's C:
as slow as it sometimes is by itself.

.DESCRIPTION
A Windows runner's C: is its operating-system disk, whose writes now and then take seconds, while D: stays fast. SQL Server
LocalDB stores tempdb, its system databases and its default trace on C: even when the DbPool service puts the test databases
on D:, and a test can wait for those stalls with the processors idle (the diagnosing-ci-flakiness skill). A flake that shows
only on a runner whose C: stalls can be hunted with this running beside the hunted tests: it writes a file over and over,
each write going through to the disk, and so queues every other write to the drive behind its own.

.PARAMETER Drive
The letter of the drive to keep busy.

.PARAMETER StopFile
The file whose appearance ends the writing. The file it writes is deleted then.

.EXAMPLE
pwsh -NoProfile -File .github/scripts/Write-ToADriveUntilStopped.ps1 -Drive C -StopFile stop-the-drive-load
#>
param(
    [Parameter(Mandatory)][string]$Drive,
    [Parameter(Mandatory)][string]$StopFile
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$folder = "${Drive}:\flake-hunt-drive-load"
New-Item -ItemType Directory -Force $folder | Out-Null
$file = Join-Path $folder 'writes.bin'
$buffer = [byte[]]::new(4MB)
[System.Random]::new(1).NextBytes($buffer)
$written = 0L
$started = [System.Diagnostics.Stopwatch]::StartNew()
try {
    while (-not (Test-Path $StopFile)) {
        $stream = [System.IO.FileStream]::new($file, [System.IO.FileMode]::Create, [System.IO.FileAccess]::Write, [System.IO.FileShare]::None, 4096, [System.IO.FileOptions]::WriteThrough)
        try {
            for ($chunk = 0; $chunk -lt 64; $chunk++) {
                $stream.Write($buffer, 0, $buffer.Length)
                $written += $buffer.Length
            }
        }
        finally { $stream.Dispose() }
    }
}
finally {
    Remove-Item -Recurse -Force $folder
    $megabytes = $written / 1MB
    $seconds = [Math]::Max(1.0, $started.Elapsed.TotalSeconds)
    Write-Host ("Wrote {0:N0} MB to {1}: in {2:N0} s, {3:N0} MB a second." -f $megabytes, $Drive, $seconds, ($megabytes / $seconds))
}
