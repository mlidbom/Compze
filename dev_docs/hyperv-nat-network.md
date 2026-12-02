# Hyper-V networking for the across-machines lab

`Lab NAT` is an Internal Hyper-V switch. Each guest can reach its own host at a fixed address. WinNAT carries outbound traffic to the LAN, including DNS. The inbound Windows Firewall rule identifies guests by their source subnet, so a change to the Default Switch adapter at host startup no longer affects the lab.

| Setting | WORKSTATION and THREADRIPPER |
| --- | --- |
| Hyper-V switch and WinNAT network | `Lab NAT` on each host |
| Guest subnet | `10.77.42.0/24` |
| Host address and guest default gateway | `10.77.42.1` |
| Guest DNS server | `192.168.0.1` (the LAN router) |
| Address reserved for `Compze-Win11-24H2` | `10.77.42.10/24` |
| Address reserved for a disposable connectivity test | `10.77.42.254/24` |
| Inbound firewall rule | `LabNAT-Guests-To-Host`, any protocol and port, all profiles, source `10.77.42.0/24` |

The two switches are separate networks, so each host can use the same addresses. A guest needs its address, gateway and DNS set inside the guest. The internal switch and WinNAT provide no DHCP. The lab baseline must retain those settings when restored.

## Recreate the network on a host

Run these checks in an administrator PowerShell. Confirm that `10.77.42.0/24` is free across the host routes, HNS networks and any configured VPN, Docker or WSL address pools. Windows supports one WinNAT internal prefix per host. If `Get-NetNat` returns a network, inspect its use before proceeding. The Default Switch uses Internet Connection Sharing and can coexist with `Lab NAT`. [Microsoft's Hyper-V NAT guide](https://learn.microsoft.com/en-us/windows-server/virtualization/hyper-v/setup-nat-network)

```powershell
Get-VMSwitch
Get-NetIPAddress -AddressFamily IPv4 -IncludeAllCompartments
Get-NetRoute -AddressFamily IPv4 -IncludeAllCompartments
Get-HnsNetwork | Select-Object Name, Type, @{Name='Prefixes'; Expression={$_.Subnets.AddressPrefix}}
Get-NetNat
```

On a fresh host, create the four settings below. When restoring a partially configured host, check the existing settings first and run just the missing commands. These commands create the network independently of any VM.

```powershell
$ErrorActionPreference = 'Stop'
New-VMSwitch -Name 'Lab NAT' -SwitchType Internal
$adapter = Get-NetAdapter -Name 'vEthernet (Lab NAT)'
New-NetIPAddress -InterfaceIndex $adapter.ifIndex -IPAddress 10.77.42.1 -PrefixLength 24
New-NetNat -Name 'Lab NAT' -InternalIPInterfaceAddressPrefix '10.77.42.0/24'
New-NetFirewallRule -PolicyStore PersistentStore -Name 'LabNAT-Guests-To-Host' `
    -DisplayName 'Lab NAT guests may reach this computer' -Direction Inbound `
    -Action Allow -Profile Any -Protocol Any -RemoteAddress '10.77.42.0/24'
```

## Verify from a guest, including after a host restart

On the host, wait until the gateway's `AddressState` is `Preferred` before binding a listener. Immediately after `New-NetIPAddress`, Windows may still be checking for a duplicate address.

```powershell
Get-NetIPAddress -InterfaceAlias 'vEthernet (Lab NAT)' -IPAddress 10.77.42.1 |
    Select-Object IPAddress, AddressState
```

Start a temporary TCP listener bound to the gateway. It waits up to one minute and prints the address of the guest that connected.

```powershell
$listener = [Net.Sockets.TcpListener]::new([Net.IPAddress]::Parse('10.77.42.1'), 49197)
$listener.Start()
try {
    $connection = $listener.AcceptTcpClientAsync()
    if (-not $connection.Wait(60000)) { throw 'No guest connected within one minute.' }
    $client = $connection.Result
    try { $client.Client.RemoteEndPoint } finally { $client.Dispose() }
} finally { $listener.Stop() }
```

While the listener is waiting, run these checks inside a Windows guest on `Lab NAT`. Confirm that `TcpTestSucceeded` is true, the host saw the guest's fixed address, and the DNS server returned an address. The DNS query crosses the NAT to the LAN. Repeat both checks after the host restarts.

```powershell
Test-NetConnection 10.77.42.1 -Port 49197
Resolve-DnsName example.org -Type A -Server 192.168.0.1 -DnsOnly
```

When migrating from the Default Switch, remove the previous rule once its guests have moved or no longer need it and the new guest test passes.

```powershell
Get-NetFirewallRule -PolicyStore PersistentStore `
    -DisplayName 'Hyper-V guests on the Default Switch may reach this computer' |
    Remove-NetFirewallRule
```
