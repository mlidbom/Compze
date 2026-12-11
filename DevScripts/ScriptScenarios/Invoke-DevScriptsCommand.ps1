# Runs a DevScripts command in a scenario's repository, from the repository's copy of DevScripts, as a person runs it in
# PowerShell. A scenario may replace functions of the module with stand-ins: -StandIns names a script that defines them, each
# as function script:<Name>, which runs in the module's scope, so that the module's commands call the stand-in.
# Prints what the command writes, as plain text, one line per line, in UTF-8. Exits with 1 when the command fails, with 0 otherwise.
# Run from the repository's root.

param(
    # The command, such as C-Rename-Project -Old Compze.Library -New Compze.Renamed.
    [Parameter(Mandatory)][string]$CommandLine,
    # A script, from the repository's root, that defines the stand-ins for functions of the module.
    [string]$StandIns
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$PSStyle.OutputRendering = 'PlainText'
[Console]::OutputEncoding = [System.Text.UTF8Encoding]::new($false)

Import-Module ./DevScripts/Compze.psm1 -DisableNameChecking
if ($StandIns) {
    & (Get-Module Compze) { param($Script) . $Script } (Resolve-Path -LiteralPath $StandIns).Path
}

try {
    & ([scriptblock]::Create($CommandLine)) *>&1 | ForEach-Object { "$_" }
    exit 0
} catch {
    "$_"
    exit 1
}
