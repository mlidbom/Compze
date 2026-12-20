# NOTE: Scripts that make changes should NOT log everything they do. They should only write output if something goes wrong.
function C-VM-StartLabMachineFromBaseline {
    <#
    .SYNOPSIS
    Starts the lab machine from its baseline checkpoint, and waits until its guest is up

    .DESCRIPTION
    Restores the 'baseline' checkpoint C-VM-CreateLabMachine took, of the prepared guest shut down, boots it, and waits
    until the guest responds over PowerShell Direct and has its address on the network it shares with the host. A lab
    machine that runs is turned off first, and whatever was in its guest is discarded: every run starts from the same guest.

    .PARAMETER GuestClockAheadByMinutes
    Sets the guest's clock this many minutes ahead of the host's, or behind it when negative, for testing Compze between
    machines whose clocks disagree. The guest's clock then stays apart: neither Hyper-V nor the guest's Windows sets it
    back. Without the parameter the guest's clock follows the host's, as a Hyper-V guest's does.

    .PARAMETER OnThisMachine
    Use the lab machine on this machine's Hyper-V, even when the lab's folder names a Hyper-V host to run it on
    (Get-ConfiguredHyperVHost).

    .EXAMPLE
    C-VM-StartLabMachineFromBaseline

    .EXAMPLE
    C-VM-StartLabMachineFromBaseline -GuestClockAheadByMinutes 10
    #>
    [CmdletBinding()]
    [Diagnostics.CodeAnalysis.SuppressMessageAttribute('PSUseApprovedVerbs', '')]
    param(
        [int]$GuestClockAheadByMinutes,
        [switch]$OnThisMachine
    )

    $ErrorActionPreference = 'Stop'
    $hyperVHost = if (-not $OnThisMachine) { Get-ConfiguredHyperVHost }
    if ($hyperVHost) { return Invoke-LabCommandOnHyperVHost -HyperVHost $hyperVHost -Command $PSCmdlet }
    $machine = Get-LabMachine

    if ((Get-VM -Name $machine.Name).State -ne 'Off') { Stop-VM -Name $machine.Name -TurnOff -Force }
    # Hyper-V sets a guest's clock by its host's through this service. A checkpoint holds the machine's settings too,
    # so each start says whether the service runs.
    function Set-GuestClockFollowsTheHosts([bool]$follows) {
        if ($follows) { Enable-VMIntegrationService -VMName $machine.Name -Name 'Time Synchronization' }
        else { Disable-VMIntegrationService -VMName $machine.Name -Name 'Time Synchronization' }
    }

    # The guest's Windows would set its clock by the internet's, which it reaches through the host: its time service is
    # stopped first. What the guest's clock then shows is compared with the host's, since a clock that was set back
    # unnoticed would make a run prove nothing.
    function Set-GuestClockAheadOfTheHosts {
        Invoke-InLabGuest -ArgumentList $GuestClockAheadByMinutes -ScriptBlock {
            param($minutes)
            $ErrorActionPreference = 'Stop'
            Stop-Service w32time -Force
            Set-Service w32time -StartupType Disabled
            Set-Date -Adjust ([timespan]::FromMinutes($minutes)) | Out-Null
        }
        $minutesAhead = ((Invoke-InLabGuest { [DateTime]::UtcNow }) - [DateTime]::UtcNow).TotalMinutes
        if ([math]::Abs($minutesAhead - $GuestClockAheadByMinutes) -gt 0.5) {
            throw "The guest's clock should be $GuestClockAheadByMinutes minutes ahead of the host's. It is $([math]::Round($minutesAhead, 1))."
        }
    }

    Restore-VMSnapshot -VMName $machine.Name -Name $machine.BaselineCheckpoint -Confirm:$false
    Set-GuestClockFollowsTheHosts ($GuestClockAheadByMinutes -eq 0)
    Start-VM -Name $machine.Name
    Wait-LabGuestIsUp -Timeout ([timespan]::FromMinutes(5))
    if ($GuestClockAheadByMinutes -ne 0) { Set-GuestClockAheadOfTheHosts }
    $global:LASTEXITCODE = 0
}
