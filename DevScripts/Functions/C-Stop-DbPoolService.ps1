# NOTE: Scripts that make changes should NOT log everything they do. They should only write output if something goes wrong.
function C-Stop-DbPoolService {
    <#
    .SYNOPSIS
    Stops the DbPool service C-Start-DbPoolService started from this checkout

    .DESCRIPTION
    Ends the service's process, and with it the locks it held on the SQL instances. The reservations stay in the instances'
    tables, for the next service to own them to honour. Its helpers are in C-Start-DbPoolService.ps1.
    #>
    [CmdletBinding()]
    [Diagnostics.CodeAnalysis.SuppressMessageAttribute('PSUseApprovedVerbs', '')]
    [Diagnostics.CodeAnalysis.SuppressMessageAttribute('PSUseShouldProcessForStateChangingFunctions', '', Justification = 'Stops the development process C-Start-DbPoolService started')]
    param()

    $service = Get-DbPoolServiceOfThisCheckout
    if (-not (Test-Path $service.ProcessIdFile)) { return }
    $processId = Get-Content $service.ProcessIdFile
    Get-CimInstance Win32_Process -Filter "ParentProcessId = $processId" -ErrorAction SilentlyContinue | ForEach-Object { Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue }
    Stop-Process -Id $processId -Force -ErrorAction SilentlyContinue
    Remove-Item $service.ProcessIdFile
}
