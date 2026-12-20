# Reads -Uri with the release scripts' lib/HttpReads.ps1's InvokeHttpRead, for HttpReadRun. It
# skips the delays between attempts. Five attempts would take most of a minute. Warnings still report the delays.
# Prints a line for each warning, "warning: <the warning>", then "returned: <the response body>", or
# "failed: <the error>". Exits with 1 when the read fails, with 0 otherwise.

param(
    # The path of lib/HttpReads.ps1.
    [Parameter(Mandatory)][string]$HttpReads,
    [Parameter(Mandatory)][uri]$Uri,
    [Parameter(Mandatory)][int]$DelayedResponseCount,
    [Parameter(Mandatory)][int]$TimeoutSec
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$PSStyle.OutputRendering = 'PlainText'
[Console]::OutputEncoding = [System.Text.UTF8Encoding]::new($false)

. $HttpReads
# InvokeHttpRead calls this rather than the cmdlet: PowerShell looks a command up among the functions before the cmdlets.
function Start-Sleep { }

# Give the real cmdlet a short deadline only for reads with delayed responses. On Windows CI even an
# immediate response could miss that deadline. The successful retry has the whole scenario's time to finish.
$script:read = 0
$PSDefaultParameterValues['Invoke-WebRequest:ConnectionTimeoutSeconds'] = {
    $script:read++
    if ($script:read -le $DelayedResponseCount) { $TimeoutSec } else { 0 }
}

try {
    InvokeHttpRead -Uri $Uri 3>&1 | ForEach-Object {
        if ($_ -is [System.Management.Automation.WarningRecord]) { "warning: $($_.Message)" } else { "returned: $($_.Content)" }
    }
    exit 0
} catch {
    "failed: $_"
    exit 1
}
