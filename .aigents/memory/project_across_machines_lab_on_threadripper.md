---
name: project-across-machines-lab-on-threadripper
description: The across-machines lab (C-VM-* commands, Compze-Win11-24H2) is on main since 2026-12-03, runs on threadripper's Hyper-V by default, and is on the switch Lab NAT since 2026-12-02; what a paused guest does to its host's neighbor cache.
metadata:
  type: project
  originSessionId: 0899c54a-2abc-4bfe-aeb7-65f979a906b9
  modified: 2026-12-03T07:04:13.677Z
---

The across-machines lab: the DevScripts `C-VM-*` commands and the lab machine `Compze-Win11-24H2` in `C:\CompzeVMLab`,
where Compze's endpoints are tried over TCP between a Hyper-V host and its guest. It is on main since 2026-12-03, when
the branch `tcp-protocol` was released (Compze.Tessaging 0.21.0-alpha, Compze.Hosting 0.9.0-alpha): a checkout that has
not merged main since then has no such commands. Its description is in `DevScripts/README.md`, "The across-machines lab".

Since 2026-11-16, Magnus wants the lab machine to run on threadripper (192.168.0.11) by default, so that it takes memory
from there, not from the machine he develops on: "if possible I would like for you to be able to run the virtual
machines on threadripper instead of here, and do so by default."

- `C:\CompzeVMLab\hyper-v-host.json` on the development machine names threadripper, with Compze's own credential
  file `%LOCALAPPDATA%\CompzeVMLab\threadripper-credential.xml` (since 2026-12-15; Deskmancer's copy was the source).
  Every `C-VM-*` command then runs whole on
  threadripper over WinRM, both sides of the conversation included: the development machine can't reach a guest there.
- `-OnThisMachine` uses the lab machine on the development machine, which was kept: "copy, not move".
- The two lab machines are separate: one re-created on one machine isn't on the other.
- Since 2026-12-15 Compze owns the machine it clones the lab machine from: Deskmancer gave it its threadripper VM, now
  `Compze-LabSource-Win11-24H2` under `C:\CompzeVMLab\source-machine`, with its guest credential at
  `C:\CompzeVMLab\source-guest-credential.json` there. The development machine has no source VM, so `-OnThisMachine`
  can't re-create the lab machine here.

**The network, since 2026-12-02:** both hosts have the Internal switch `Lab NAT`, subnet 10.77.42.0/24, host
10.77.42.1, translated to the host's network, with the firewall rule "Lab NAT guests may reach this computer", which
names the subnet. compze-owner-rep's haigent hyperv-nat-switch set it up, on Magnus's word, and it stays as it is when a
host restarts. The lab machine has 10.77.42.10 on each host, set in its Windows by `C-VM-CreateLabMachine`.

- Before that it was on the Default Switch, whose firewall rule stopped holding at each restart of the host. Magnus on
  my command switch that repaired the rule: "Is this the correct way to deal with this? Do hyper-v admins run scripts to
  restore firewall rules on every reboot as a matter of course?" The repair switch is gone.

**What costs time to find again:**

- **A paused guest and its host's neighbor cache** (measured 2026-12-03 with `pktmon` on threadripper): about ten
  seconds after a paused guest stops answering, the host's Windows marks it unreachable, sends what is meant for it to
  the default gateway, and finds it again only when the guest asks for the host, ten seconds or more after the resume.
  The host's connects go unanswered meanwhile, whatever Compze does.
  `C-VM-ConverseWhileTheLabMachineVanishes -KeepTheGuestInTheHostsNeighborCache` takes it out of a run.
- **No port can be named for good on a Hyper-V host:** it sets ranges of ports aside for itself at each start, other
  ones each time (`netsh interface ipv4 show excludedportrange protocol=tcp`). Listening in one fails with socket error
  10013. The registry server's port is one Windows picks.
- **`C-VM-RemoveLabMachine` asks for confirmation:** `-Confirm:$false` from a non-interactive shell.
- **A packet capture written out over WinRM line by line is very slow:** reduce it on the host first.

**Why:** the development machine runs several Riders and fprojs at once, and memory is its constraint.

**How to apply:** run the lab through the default path; reach for `-OnThisMachine` only when asked or when threadripper is
unreachable, and say so. Compze's lab uses the same Hyper-V host as Deskmancer's lab.
