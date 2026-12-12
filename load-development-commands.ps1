# Imports this checkout's development commands, the C-* commands, into the PowerShell session that runs it.
# Each checkout loads its own module, so a worktree runs the commands of its own branch.
# C-Get-Commands lists them.
Import-Module (Join-Path $PSScriptRoot 'DevScripts/Compze.psm1') -Force -DisableNameChecking
