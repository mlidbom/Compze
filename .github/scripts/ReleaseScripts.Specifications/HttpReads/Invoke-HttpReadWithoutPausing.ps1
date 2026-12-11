# Reads -Uri with the release scripts' lib/HttpReads.ps1's InvokeHttpRead, giving each try -TimeoutSec, for HttpReadRun. It
# skips the pauses between the tries, which would have five tries take most of a minute: the warnings still say them.
# Prints a line for each warning, "warning: <the warning>", then "returned: <the content of the answer>", or
# "failed: <the error>". Exits with 1 when the read fails, with 0 otherwise.

param(
    # The path of lib/HttpReads.ps1.
    [Parameter(Mandatory)][string]$HttpReads,
    [Parameter(Mandatory)][uri]$Uri,
    [Parameter(Mandatory)][int]$TimeoutSec
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$PSStyle.OutputRendering = 'PlainText'
[Console]::OutputEncoding = [System.Text.UTF8Encoding]::new($false)

. $HttpReads
# InvokeHttpRead calls this rather than the cmdlet: PowerShell looks a command up among the functions before the cmdlets.
function Start-Sleep { }

# The hunt's probe: when each read started and ended, in the probe's folder.
$probeLog = Join-Path $env:SCRIPT_SCENARIOS_PROBE_FOLDER "pwsh-$PID.log"
"$(Get-Date -Format HH:mm:ss.fff) Invoke-HttpReadWithoutPausing started: $Uri" | Add-Content $probeLog
function Invoke-WebRequest {
    "$(Get-Date -Format HH:mm:ss.fff) Invoke-WebRequest started: $Uri" | Add-Content $probeLog
    try { Microsoft.PowerShell.Utility\Invoke-WebRequest @args }
    finally { "$(Get-Date -Format HH:mm:ss.fff) Invoke-WebRequest ended: $Uri" | Add-Content $probeLog }
}

try {
    InvokeHttpRead -Uri $Uri -TimeoutSec $TimeoutSec 3>&1 | ForEach-Object {
        if ($_ -is [System.Management.Automation.WarningRecord]) { "warning: $($_.Message)" } else { "returned: $($_.Content)" }
    }
    exit 0
} catch {
    "failed: $_"
    exit 1
}
