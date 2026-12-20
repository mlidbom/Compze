function Get-LabMachine {
    <#
    .SYNOPSIS
    The lab machine: the Hyper-V virtual machine Compze's endpoints run in when they are tested across machines

    .DESCRIPTION
    Returns what the C-VM-* commands agree on about the lab machine, in one place so they cannot disagree:
    its name in Hyper-V, where its files are, where the credential of its guest's account is, the checkpoint every run
    starts from, the computer name of the Windows in it (its guest), and its place on the network it shares with its
    host: the virtual switch, and the guest's address there.

    That network is the same on every host: the Internal switch 'Lab NAT', whose subnet, 10.77.42.0/24, the host shares
    with its virtual machines and translates to its own network, so that they reach the internet through it. The host
    has the subnet's first address. No DHCP server assigns addresses there, so a virtual machine stores its address in its
    own Windows: 10.77.42.10 is reserved for the lab machine, and C-VM-CreateLabMachine sets it. The switch, the
    translation and the host's firewall rule for the subnet are set up once for each host, and stay as they are when
    it restarts (dev_docs/hyperv-nat-network.md).

    C-VM-CreateLabMachine creates it. The lab's folder is outside the repository: the machine's disk is tens of gigabytes,
    and the credential is no one's to commit.
    #>
    $labFolder = 'C:\CompzeVMLab'
    $name = 'Compze-Win11-24H2'
    [pscustomobject]@{
        Name                = $name
        LabFolder           = $labFolder
        MachineFolder       = Join-Path $labFolder "virtual-machines\$name"
        GuestCredentialPath = Join-Path $labFolder 'guest-credential.json'
        BaselineCheckpoint  = 'baseline'
        GuestComputerName   = 'COMPZE-W11-24H2'
        Switch              = 'Lab NAT'
        GuestAddress        = '10.77.42.10'
        SubnetPrefixLength  = 24
    }
}
