function Get-LabHostAddress {
    <#
    .SYNOPSIS
    The IPv4 address the host has on the network it shares with the lab machine's guest

    .DESCRIPTION
    The address the guest connects to for what the host serves, such as the lab's registry server, and the gateway the
    guest reaches every other network through. It is the host's address on the lab machine's virtual switch
    (Get-LabMachine), read from the switch's network adapter: a host whose switch is not set up has none, and says so.
    #>
    (Get-NetIPAddress -InterfaceAlias "vEthernet ($((Get-LabMachine).Switch))" -AddressFamily IPv4).IPAddress
}
