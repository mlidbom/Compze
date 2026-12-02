function Wait-LabGuestIsUp {
    <#
    .SYNOPSIS
    Waits until the lab machine's guest is up: it answers over PowerShell Direct and has its address on the network it shares with the host

    .DESCRIPTION
    Neither holds while the guest boots. PowerShell Direct throws until Windows is far enough along, and the guest's
    address is its own to use some seconds after that: Windows first makes sure nothing else on the network has it.
    Every error is taken for "not up yet" and tried again each second, since what a booting guest throws varies; at the
    timeout the last error is thrown, so a guest that refuses for good, such as on a wrong credential, says why.

    .PARAMETER Timeout
    How long to wait before throwing.

    .PARAMETER BeforeItHasItsAddress
    Wait only until the guest answers over PowerShell Direct: for the first boot of a lab machine that is being created,
    whose Windows has not been given the lab machine's address yet.
    #>
    param(
        [Parameter(Mandatory)]
        [timespan]$Timeout,

        [switch]$BeforeItHasItsAddress
    )

    $machine = Get-LabMachine
    $deadline = (Get-Date) + $Timeout
    while ($true) {
        try {
            $hasItsAddress = Invoke-InLabGuest -ArgumentList $machine.GuestAddress -ScriptBlock {
                param($address)
                [bool](Get-NetIPAddress -IPAddress $address -ErrorAction SilentlyContinue | Where-Object AddressState -eq 'Preferred')
            }
            if ($hasItsAddress -or $BeforeItHasItsAddress) { return }
            $whyNotUp = "it answers over PowerShell Direct, but its address $($machine.GuestAddress) is not its own to use yet"
        } catch {
            $whyNotUp = $_.Exception.Message
        }
        if ((Get-Date) -gt $deadline) {
            throw "The guest of '$($machine.Name)' was not up within $([int]$Timeout.TotalSeconds) s: $whyNotUp"
        }
        Start-Sleep -Seconds 1
    }
}
