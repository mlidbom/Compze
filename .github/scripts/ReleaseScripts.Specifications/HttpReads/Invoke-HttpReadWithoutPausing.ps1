# Reads -Uri with the release scripts' lib/HttpReads.ps1's InvokeHttpRead, for HttpReadRun. It
# skips the pauses between the tries, which would have five tries take most of a minute: the warnings still say them.
# Prints a line for each warning, "warning: <the warning>", then "returned: <the content of the answer>", or
# "failed: <the error>". Exits with 1 when the read fails, with 0 otherwise.

param(
    # The path of lib/HttpReads.ps1.
    [Parameter(Mandatory)][string]$HttpReads,
    [Parameter(Mandatory)][uri]$Uri,
    [Parameter(Mandatory)][int]$ReadsAnsweredLate,
    [Parameter(Mandatory)][int]$TimeoutSec
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$PSStyle.OutputRendering = 'PlainText'
[Console]::OutputEncoding = [System.Text.UTF8Encoding]::new($false)

. $HttpReads
# InvokeHttpRead calls this rather than the cmdlet: PowerShell looks a command up among the functions before the cmdlets.
function Start-Sleep { }

# Give the real cmdlet a short deadline only for the reads the server answers late. On Windows CI even an
# immediate answer could miss that deadline. The successful retry has the whole scenario's time to finish.
$script:read = 0
$PSDefaultParameterValues['Invoke-WebRequest:ConnectionTimeoutSeconds'] = {
    $script:read++
    if ($script:read -le $ReadsAnsweredLate) { $TimeoutSec } else { 0 }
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
