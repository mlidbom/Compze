# A TCP transport and discovery across machines — todo (both are built; what is left is listed)

> **Compze dropped its HTTP transport, Compze.Tessaging.Transport.AspNetCore, on 2026-12-05** (Magnus, topic
> `4a831db160a2428ea3f79264dad43fb2`). What this document says of HTTP and ASP.NET Core is history.

## Status

Investigated 2026-11-13 by reading the code, plus two measurements. Since then, on the branch `tcp-protocol`,
which is on main and released since 2026-12-03:

- **Built:** the TCP transport, as a third leg of the specification matrix, running on loopback.
- **Built and tested across machines (2026-11-14):** discovery across machines, as a registry server. See "What
  is built" and "Tested across machines" under "Piece 3".
- **Rebuilt (2026-12-02):** main replaced the pooled named-pipe transport the TCP transport shared with one that
  carries many calls on one connection. The TCP transport is built again on that one, and tested across machines
  again. See "Rebuilt on main's multiplexed transport", which says what holds now.
- **Version 3 of the wire (2026-12-02, tested across machines 2026-12-03):** a client numbers its connections, so
  that a replacement is served at once, and a call's deadline travels as the time remaining, so that the two
  machines' clocks need not agree. See "Tested across machines with version 3 of the wire".
- **Not built:** the parts listed under "What is left of the transport" and "What is left of the registry".
- **Decided (Magnus, 2026-11-13):** build TCP and retain HTTP beside it for now, since hosting where only HTTP is
  routed inbound is a real use of it. What is still open is listed under "Open decisions".
- **Released 2026-12-03:** Compze.Tessaging 0.21.0-alpha has the TCP transport and version 3 of the wire,
  Compze.Hosting 0.9.0-alpha the registry across machines, and Compze.Tessaging.Transport.AspNetCore 0.8.0-alpha
  the routes of version 3. The across-machines lab is on main with them.

## Rebuilt on main's multiplexed transport (2026-12-02)

On 2026-12-02 main replaced the named-pipe transport: one connection to each peer carries many exchanges, each
with an id, and a call has a deadline, a cancellation and one of a fixed set of outcomes
([multiplexed-named-pipe-transport](../WIP/multiplexed-named-pipe-transport.md),
[remote-call-outcomes](../WIP/remote-call-outcomes.md)). The branch's TCP transport was the pooled transport
with another way to connect, so it was built again:

- **The transport-neutral part has a home of its own again,** `Compze.Tessaging._private.Transport.FramedConnections`:
  `ExchangeFraming` (the wire, at version 3 since the same day), `ClientConnection`, `ServerConnection`, `ServerPeer`,
  `FramedConnectionServer`, and the endpoint's `FramedConnectionEndpointTransportClient` and
  `FramedConnectionEndpointTransportServer`. A transport supplies an `IConnectionOpener` and an
  `IConnectionListener`: `NamedPipeConnectionOpener` and `NamedPipeConnectionListener`, `TcpConnectionOpener` and
  `TcpConnectionListener`.
- **What the pooled transport needed and this one does not:** the pool, the leasing, and finding a connection that
  ended while it sat idle. Each connection has a reader that always reads, so a peer that closed, reset or went
  silent is noticed at once.
- **The branch's two exceptions are gone,** never released: `EndpointUnreachableException` and
  `EndpointBusyException`. Main's outcomes say what they said: `TessageNotExecutedException` when nothing was
  sent, `TessageOutcomeUnknownException` when a call was sent and no response arrived. A call waits for capacity under
  its deadline, where it failed after ten seconds.
- **How TCP finds that no server is at an address** (`TcpConnectionOpener`): the connect is refused, or no peer
  responds within 5 seconds. The call then fails as never executed, and no second connection is attempted.
- **Keepalive is as before** (`TcpConnection`): a connection that has been silent for 5 seconds is probed each
  second, and ends after 5 unanswered probes.

### Tested across machines (2026-12-02)

On threadripper, between the host and the lab machine, whose only .NET is the base runtime (.NET 11.0.0).

- **Through the registry, with the lab program killed and started again 12 s later**
  (`C-VM-ConverseWhileTheLabMachineVanishes -ThroughRegistry -Vanish RestartLabProgram`): 103 tueries completed,
  none failed. A tuery took 2 to 4 ms. The conversing endpoint stopped delivering to the lab endpoint 20 ms
  before the command reported the kill done: the registry server notified it. The tuery issued meanwhile waited 24 s
  for a response from the new address.
- **A pure client, with the machine paused for 22 s** (`-Vanish Pause`): 14 completed, 3 failed.
  - The tuery that was on the connection failed after 9.5 s with `TessageOutcomeUnknownException`: keepalive
    ended the connection.
  - The next two failed after 5.0 s each with `TessageNotExecutedException`: no response to the connection request.
  - **The first tuery after the machine was back waited 10.7 s for its response.** The server still had the
    client's old connection, which only its own keepalive ended, and a client instance's new connection waits
    for the reader of its old one (`ServerPeer.Reader`). Over a pipe both ends of a connection end together.
    Over TCP one end can outlive the other.
  - How the 10.7 s came about is inferred, not measured: the client's connection has 10 s to open and negotiate,
    so the first replacement most likely gave up at 10 s, and the one retry the transport makes was accepted when
    the server's keepalive ended the old connection, which a later capture showed happens 10 s after a resume.

### Tested across machines with version 3 of the wire (2026-12-03)

On threadripper again, with the lab machine on the switch `Lab NAT` (`DevScripts/README.md`, "The across-machines
lab"). The logs and the packet captures are not tracked in the repository.

- **A replacement connection is served at once, while the server still holds the old one.** A pure client, the
  machine paused for 22 s, `-KeepTheGuestInTheHostsNeighborCache` (below). From a packet capture on the host:
  the client's introduction reached the resumed guest, the guest closed the old connection 2 ms later, and its
  acceptance of the new one left 10 ms after the introduction. The tuery in progress across the resume
  received a response 1.0 s after it was issued, one second being the wait before its connect was sent again, and the
  next in 4 ms. With version 2 this was the 10.7 s above.
- **Without that switch the first connects after the resume still go unanswered, for ten seconds or more, and
  Compze has no part in it.** Seven runs. In six, the two tueries issued in the ten seconds after the resume
  failed after 5.0 s each with `TessageNotExecutedException`, "Nothing responded", and the next received a response in
  5 ms. In one a third failed too, and the run ended 15 s after the resume with no responses. From a capture
  of one of the six, and the host's neighbor cache during it:
  - About ten seconds into the pause the host's Windows marked the guest unreachable: it had received no response to the traffic
    it sent or to its ARP requests.
  - From then on it sent what was meant for the guest to its default gateway, from its address on the other
    network, where it is lost. It sent no further ARP request for the guest, also after the resume.
  - It found the guest when the guest sent an ARP request for the host, 8.5 s after the resume: the guest's keepalive
    probes on the old connection had gone unanswered, so its Windows checked that the host was there.
  - So this is how Windows treats a neighbor on its own network that stops responding while it is being sent to.
    A machine beyond a router is not such a neighbor: the router is. And a machine that restarts, wakes or has
    its cable put back announces itself, where a paused virtual machine does not know it was away. Why the run
    of 2026-12-02, on the Default Switch, did not show it is not known.
- **The clocks may disagree.** The lab machine started with its clock 10 minutes ahead of its host's
  (`C-VM-StartLabMachineFromBaseline -GuestClockAheadByMinutes 10`), and each tuery given 5 s
  (`-ConversationOptions '--deadline', '5000'`): 11 completed, none failed. With version 2 the lab endpoint would
  have rejected each as expired before running it. That is from the code: version 2 was not run so.
- **Through the registry, with the lab program killed and started again 12 s later:** 42 completed, none failed.
  The tuery issued meanwhile waited 20 s for a response from the new address.
- **A port for the registry server cannot be named for good.** The run through the registry first failed: the
  server may not listen at 50505, which was the command's port. Hyper-V sets ranges of ports aside for itself
  each time its host starts, other ones each time, and 50505 was in one after threadripper's restart. The command
  now takes a port that Windows picks as free.

### What a transport for one machine did not have to consider

Each of these was a question put to Magnus on a topic of its own, 2026-12-02.

- **A deadline was an absolute UTC instant on the wire.** A receiver whose clock ran ahead rejected a call as
  expired before it ran. Settled with version 3 of the wire: a call carries the time remaining.
- **A frame may claim up to 2 GB,** and the server buffers what arrives of it. Over a pipe only the same user can
  send that. Over TCP anything that can connect can. The registry server's `RegistryConnection` allocates what a
  length field says in the same way.
  Deferred by Magnus, 2026-12-02, on the topic "TCP: how large a frame a peer nobody authenticated may claim":
  "We'll look at this when we get around to looking at security."
- **One connection to a peer:** when it breaks, every call in flight on it ends unknown at once, up to 64. A
  network breaks more often than a pipe.
- **A client's new connection waited for the server to give up its old one,** as measured above. Settled with
  version 3 of the wire: a client numbers its connections, and the server serves the newest.

## Why

Deskmancer is going to run its specifications from a process on a Hyper-V host against endpoints inside a
guest: the Deskmancer worker's observation endpoint and a test driver's endpoint. Host and guest share a
network that reaches nothing else. Today the same conversation runs on one machine, over the named-pipe
transport and `InterprocessEndpointRegistry` (see
[same-machine hosting](../../../Compze.Hosting/dev_docs/wip/same-machine-hosting.md)).

- The endpoints are best-effort endpoints: observed tevents (`ObserveTevents`, `RequirePeers`), tueries and
  tommands.
- The conversation goes both ways. The worker requires the observer and publishes tevents to it; the observer
  sends tueries to the worker. Every endpoint runs a transport server, so each machine must accept connections
  from the other.
- The worker is a desktop application whose shipped form must not need the ASP.NET Core runtime.

Two things are missing: a transport that crosses machines without a web stack, and a registry that crosses
machines.

## What exists today

- **The named-pipe transport** (when investigated: `Compze.Tessaging._private.Transport.NamedPipes`, 662 lines
  in 8 files, its registrars included): length-prefixed framing over a stream, one request frame followed by
  one response frame. Both ends create their pipes `PipeOptions.CurrentUserOnly`. An address is
  `compze.pipe://localhost/<pipe name>`, the name fresh for every server start.
- **The HTTP transport.** Its client (`HttpEndpointTransportClient`) lives in `Compze.Tessaging` and needs only
  the base runtime. Its server (`AspNetCoreEndpointTransportServer`, in `Compze.Tessaging.Transport.AspNetCore`)
  needs the `Microsoft.AspNetCore.App` shared framework, listens on `http://127.0.0.1:0` and announces that
  address.
- **`InterprocessEndpointRegistry`** is the only `IEndpointRegistry`. It uses a versioned file, and it lists
  only the addresses whose announcing process still runs (`ProcessIdentity.IsCurrentlyRunning`): a check that
  works on one machine only.
- **A transport is one seam.** It is an `IEndpointTransportClient` (send one `TransportRequest` to an
  `EndpointAddress`, get the response payload back) and an `IEndpointTransportServer` (listen at one address,
  dispatch through the endpoint's `TransportRequestHandlerMap`). Everything above the seam is the same for
  every transport: the router, the delivery streams, Typermedia.

## Piece 1: the TCP transport

From here to "What is left of the transport", this describes the transport as it was built 2026-11-13, on the
pooled named-pipe transport that main replaced 2026-12-02: the reasoning and the measurements still hold, the
types and the timings of the pooled transport do not. "Rebuilt on main's multiplexed transport" says what holds
now.

### Most of the named-pipe transport needs only a stream (done 2026-11-13)

A **framed-connection transport** is one whose connections are plain duplex byte streams, over which requests
and responses travel as frames, one request frame followed by one response frame: an exchange. The named-pipe
transport is one, and a TCP transport is another. What they share lives in
`Compze.Tessaging._private.Transport.FramedConnections`, and was the named-pipe transport's own until
2026-11-13:

| Type | What it is | It was |
|---|---|---|
| `ExchangeFraming`, `ExchangeResponse` | The wire format | `NamedPipeFraming`, `NamedPipeTransportResponse` |
| `FramedConnectionServer` | Serves every accepted connection: the request loop and the error responses | Most of `NamedPipeTransportServer` |
| `FramedConnectionPool` | The client's bounded pool of persistent connections to one peer | Most of `NamedPipeClientConnectionPool` |
| `FramedConnectionEndpointTransportClient`, `FramedConnectionEndpointTransportServer` | The `IEndpointTransportClient` and the `IEndpointTransportServer` | `NamedPipeEndpointTransportClient`, `NamedPipeEndpointTransportServer` |
| `IConnectionListener`, `IConnectionOpener` | What a framed-connection transport supplies of its own: how a connection is listened for, and how one is opened | New |

What is left that is specific to pipes: `NamedPipeConnectionListener` (the listening instances,
`CurrentUserOnly`), `NamedPipeConnectionOpener`, `NamedPipeAddress` and the registrars. A TCP transport is its
own listener, opener, address and registrars.

### What is new for TCP

- **The address it listens on and announces** (built: `TcpEndpointTransport(listenAddress)`). Listen on one named
  local IP address, the machine's address on the shared network, never on all interfaces, with a port the
  operating system picks. The server's `Address` is then `compze.tcp://<that address>:<port>`, and it is
  announced as it is. An address that stands for every network interface is rejected when the endpoint is built.
  - The announced address must equal the server's `Address`, because the router removes its own address from
    the registry's list by value (`TessagingRouter.ReconcileConnectionsAsync`). If they differ, the endpoint
    connects to itself, and the assertion that an endpoint never discovers its own instance fails on every pass.
- **Nothing replaces `CurrentUserOnly`.** TCP knows no caller identity. In the lab the protection is the
  isolated network and listening on one address only. What would be missing for production, named and not
  designed: peer authentication and authorization, encryption and integrity, a frame-size limit
  (`NamedPipeFraming.ReadStringAsync` allocates whatever the length prefix says), and a registry that only
  trusted parties can write to.
- **A lost connection shows differently**, see below.

### How a lost connection shows

Call a peer machine that disappears without closing its connections a **silent-vanish**: the virtual machine
is paused, saved or turned off, or the network is cut.

| Event | Named pipes today | TCP |
|---|---|---|
| The peer process ends while its machine stays up. This includes a sign-out. | The kernel breaks the pipe at once. | The same signal: an exchange in flight fails at once, and an idle pooled connection is found ended when it is next needed, and replaced. |
| Silent-vanish | Cannot happen. | Nothing arrives. The pool has no exchange timeout, only its 10-second waits for a free connection and for a connect. TCP keepalive on every connection, at both ends, bounds an exchange without bounding how long a handler may run. |
| Nothing listens at the address. | `TimeoutException` after 10 seconds. | The same 10 seconds, also when the machine is up: its firewall drops the connect instead of refusing it. A TCP connect is asynchronous, so it doesn't block a thread. |

What each of these looks like to a conversation was observed, not only reasoned: see "Tested across machines".

### What is hard

- **Connection death.** The kernel gives it to pipes for free. On TCP it is ours to handle, as above.
- **The reconciliation pass connects to one address after another, with no cancellation**
  (`TessagingRouter.ReconcileConnectionsAsync`, `TessagingConnection.InitAsync`). One unreachable address
  delays the rest of the pass, and the endpoint's stop, by the connect timeout.
- **Small writes** (handled). The framing wrote each field with a call of its own, which on a socket is a send
  per field. A frame is now one write, and Nagle's algorithm is off. What the small writes would have cost was
  not measured.
- **Specifying it.** The matrix runs on loopback, where none of the above happens. A peer process's death can be
  specified with the endpoint host process (`test/Compze.Tests.SameMachine.EndpointHostProcess`). A
  silent-vanish cannot be produced on one machine without filtering packets: the across-machines lab produces
  it, with a person or an agent reading the outcome. See "Tested across machines".

### What is built (2026-11-13)

- **The transport**, in `Compze.Tessaging` beside the named-pipe transport, with no new package and no new
  dependency: `TcpEndpointTransport(listenAddress)` (public, `Compze.Tessaging.Transport.Tcp`), and behind it
  `TcpConnectionListener`, `TcpConnectionOpener`, `TcpConnection`, `TcpAddress` and the registrars.
- **A frame is one write** (`ExchangeFraming`), for named pipes too, so that on a socket a frame is one send.
- **Every connection, at both ends, has Nagle's algorithm off and TCP keepalive on** (`TcpConnection`): a
  connection whose peer vanished is failed after about ten seconds of silence. Verified against a real
  silent-vanish in the lab.
- **A connect has a timeout of its own,** the pool's 10 seconds.
- **A request that waits in vain for a free pooled connection throws `EndpointBusyException`** (2026-11-14):
  the peer is reached, and its handlers don't keep up with what is sent to it. Until then it threw a
  `TessageDispatchingFailedException` whose message spoke of a remote exception. Specified by
  `Given_a_pure_client_whose_endpoint_is_busy`, and seen with the lab program on loopback: of nine tueries at
  once, each with a response due after 13 seconds, the ninth failed after 10 and the other eight completed.
- **An idle connection that has ended is discarded, not used** (`ClientConnection.HasEndedWhileIdle`, called by
  `FramedConnectionPool` before it uses an idle connection again). Before this, each connection that had died
  idle failed one exchange after the peer was back: 6 of 8 tueries in the lab.
- **A pure client can declare the transport's client side:** `TcpEndpointTransportClient()`, and
  `NamedPipeEndpointTransportClient()` for named pipes. Only the HTTP transport offered that before.
- **The Tcp leg of the matrix:** `Tcp` in the `Transport` enum, a case in `MatrixTransportRegistrations.RegisterMatrixEndpointTransport` and in
  `MatrixTransportRegistrations.RegisterMatrixClientTransport`, the `.example` and `.github-ci` combination files, and both matrices
  of `ci.yml`, which at the full cross product makes 60 Linux jobs (from 40) and 24 Windows jobs (from 16). On
  the matrix the transport listens on loopback, with the testing host's `InterprocessEndpointRegistry`
  unchanged: the registry stores address URIs and doesn't care which transport they belong to.
- **Specified:** the whole suite passes on `SqliteMemory:Microsoft:Newtonsoft:Tcp`, and
  `An_endpoint_declaring_the_TCP_transport` specifies the address the declaration gives an endpoint.
- **`C-Test -Combinations`** (DevScripts) runs the built tests against combinations named on the command line,
  from temporary copies, so a change can be checked on another transport without touching the local
  combinations file.

### Tested across machines (2026-11-13)

**The across-machines lab** tests the transport between two machines:

- **The lab machine** is a Hyper-V virtual machine on the development computer, `Compze-Win11-24H2`, in
  `C:\CompzeVMLab`: a clone of the baseline of Deskmancer's Windows 11 24H2 machine, connected to Hyper-V's
  Default Switch. Its Windows has the host's .NET runtime and no ASP.NET Core runtime. DevScripts' `C-VM-*`
  commands create it, start it from its `baseline` checkpoint, start the lab endpoint in it, and hold a
  conversation while it is made to vanish (`C-VM-ConverseWhileTheLabMachineVanishes`, which repeats the runs
  behind the table below).
- **The network between the two** was the Default Switch then: the guest got an address there that the host
  could connect to, and reached the internet through it. Since 2026-12-02 it is the switch `Lab NAT`, the same on
  every host, where the guest retains the address reserved for it: `DevScripts/README.md`, "The across-machines
  lab". Each side's firewall has a rule for the other:
  - The guest's lets in TCP from that network. `C-VM-CreateLabMachine` adds the rule.
  - The host's let in everything that arrived through the Default Switch, from 2026-11-14: the rule "Hyper-V
    guests on the Default Switch may reach this computer", added by hand from an elevated process. It was as wide
    as Magnus wants it: "Guests have 100% network access to my workstation, any protocol, port etc." A registry
    server on the host needs it. Before it a TCP connect from the guest to the host received no response; with it the
    guest connected in 15 ms. The rule named the switch's network adapter by its id, which Windows changes each
    time the host starts, so it held until the next restart. The rule for `Lab NAT` names the subnet.
- **The lab program** (`test/Compze.Tests.AcrossMachines.Lab`) is both sides. `serve` hosts the lab endpoint, a
  best-effort endpoint over TCP that handles one tuery, in the lab machine. `converse` holds a conversation with
  it from the host: a pure client issues the tuery repeatedly and logs each response time or the time and cause
  of failure. Each tuery specifies the size of its result and the delay before the response.

**What a conversation experienced** (a Debug build, one run of each):

| What was done to the lab machine | A tuery on an open connection | A tuery that needs a new connection | Once the machine is back |
|---|---|---|---|
| Nothing | Response in 1–2 ms | The first one: 60 ms | |
| Paused | Fails after 9.5 s: the connection ended before the response arrived (the operating system: "connected host has failed to respond") | Fails after 10 s: no connection was made in time | The next tuery completes in 2 ms |
| Disconnected from the network | The same | The same | The same; the guest retains its address |
| Turned off | The same | The same | |
| The lab program killed | Fails at once: the connection ended ("forcibly closed by the remote host") | Fails after 10 s, as for a machine that is gone: the guest's firewall drops a connect to a port nothing listens at | |

Every failure in the table is an `EndpointUnreachableException` since later the same day, when the first two
rows were run again. When the table was made the failures were a raw `IOException` on an open connection and a
`TessageDispatchingFailedException` for a connect.

- **Keepalive does what it is there for.** A tuery with a response requested after 40 s was in flight, its
  connection silent, when the machine was paused: it failed 6.7 s after the pause, 10.1 s after it was issued.
  Without keepalive nothing would have ended it.
- **Large responses work:** eight responses of 5 million characters at once in 60–100 ms each, and one of 100
  million characters in 0.7 s.
- **No ASP.NET Core runtime is needed:** the guest has none, and the lab endpoint runs there.

**What the lab found that the suite could not:**

- **A pure client composed as an application composes it could not connect,** over any transport: fixed, and
  the suite's pure test client is now composed that way, so it would catch it. See the changelog of
  Compze.Tessaging 0.10.0-alpha.
- **Connections that died idle each failed one exchange:** fixed, above.
- **A failure to reach the endpoint was thrown as unrelated exceptions:** fixed, with `EndpointUnreachableException`.

**What the lab is not:** a specification. Nothing asserts; someone reads the lines. See "Open decisions".

**Noticed about the lab machine itself:**

- Its first start of a program after a boot takes about 70 s, later starts a second or two.
  `C-VM-StartLabEndpoint` waits for it.
- The guest reaches the internet. One download stalled in it on 2026-11-13, around 03:15 at night, during a
  fresh clone's first boot: `https://dot.net/v1/dotnet-install.ps1`, on which `Invoke-WebRequest` waited for
  nine minutes and curl then gave up after one ("server closed abruptly"). No other site was tried then, nor
  the same download from the host, so nothing indicates where it stalled. The day after it could not be made to
  stall: the same download took half a second from the baseline guest, and each of 38 times through the first
  12 minutes of a fresh clone's first boot, with curl and with `Invoke-WebRequest`, and 48 MB came in a second.
  `C-VM-TestLabNetwork` is what to run if it happens again: it downloads from the host and the guest side by side.
- The lab downloads nothing either way. Its guest gets the host's own .NET runtime, copied in, so it runs what
  the build's tests ran on, and has no ASP.NET Core runtime because none was copied: that is the design, not a
  consequence of the stall.

### What is left of the transport

- **HTTP across machines, tested.** HTTP notices a vanished machine as TCP does since 2026-12-03, on main: see
  "Timeouts" under "Piece 2". That keepalive ends an HTTP request so has not been run between two machines.
  Tagged `todo:` in `HttpClientFactoryCE`.
- **Specifications of a peer process's death.** The endpoint host process hard-codes
  `NamedPipeEndpointTransport()`, and the three SameMachine specifications skip AspNetCore and Tcp. Passing the
  transport as an argument would run the multi-process specifications on TCP too.
- **The four questions under "What a transport for one machine did not have to consider".**
- **An accept that fails while the listener is not stopping** ends the accept loop. A connection reset before it was
  accepted is skipped since 2026-12-05 (Compze.Tessaging 0.27.2-alpha). Any other such failure stops the endpoint as a
  fatal failure since the release after 0.27.4-alpha: see
  [fatal failures stop the endpoint](../WIP/fatal-failures-stop-the-endpoint.md). Compze.Hosting's registry server stops on
  such a failure too, as a whole, and its `Stopped` task fails with it, since the release after Compze.Hosting 0.11.4-alpha.

## Piece 2: what the HTTP transport would need across machines

Besides the address it listens on:

- **The announced address.** With a wildcard bind Kestrel reports `http://0.0.0.0:port` or `http://[::]:port`,
  which no other machine can use. Listening on one named IP address solves both. (Known Kestrel behavior, not
  run in the investigation.)
- **Timeouts.** Since 2026-12-02 a call with a deadline has no `HttpClient.Timeout`: its deadline bounds it, five
  minutes by default. Until 2026-12-03 `HttpClientFactoryCE` set no `ConnectTimeout` and no keepalive, so a
  machine that vanished was noticed only when the deadline ran out, where TCP notices in 5 to 10 seconds.
  - **Done on main, 2026-12-03** (Compze.Tessaging 0.20.0-alpha, not by this branch): `HttpClientFactoryCE`'s
    `SocketsHttpHandler` has a `ConnectTimeout` of 5 seconds and turns TCP keepalive on for each connection,
    through a `ConnectCallback`. Both transports take the numbers from `VanishedMachineDetection`, which
    `TcpConnection` and `TcpConnectionOpener` use since the merge of main that brought it. So does the registry
    across machines, whose connect to its registry server had 10 seconds of its own until then.
  - Specified on one machine for both transports: a pure client's connect to an address no peer responds to
    fails with `TessageNotExecutedException` within the five seconds
    (`When_a_pure_client_connects_to_an_address_where_nothing_responds_to_the_connection_attempt`). Keepalive cannot be
    specified on one machine, whose operating system responds to the probes.
  - Run 2026-11-14 on .NET 10, against a server that accepts and never responds, and an address where no peer responds:
    both `HttpClient.Timeout` and `ConnectTimeout` end the request in a `TaskCanceledException` whose
    `InnerException` is a `TimeoutException`. Only the messages distinguish the two. A caller's own cancellation
    has no `TimeoutException` inside.
  - Not run: that keepalive ends an HTTP request to a vanished machine. The lab can't serve HTTP: its program
    serves over TCP only, and its machine has no ASP.NET Core runtime, by design. What it would take: the lab
    program serving over HTTP too, and a guest given the host's ASP.NET Core runtime for that run, copied in as
    the .NET runtime is (`C-VM-CreateLabMachine`). The baseline stays without it, so a TCP run goes on proving
    that it needs none.
  - On Windows a request written to a vanished machine fails sooner than its deadline: the operating system
    gives up resending it after about 10 seconds. (Reasoned from the TCP rows of "Tested across machines", not run
    over HTTP.) The deadline is met when the machine vanishes after it received the request.
- **The proxy.** `SocketsHttpHandler` uses the system proxy unless configured otherwise. Whether that affects requests
  to the guest depends on the host's settings, which were not checked.

Size: 3 types changed (`AspNetCoreEndpointTransportServer`, `AspNetCoreEndpointTransportRegistrar`,
`HttpClientFactoryCE`) and 1 added, under 100 lines. But a process that serves over it needs
`Microsoft.AspNetCore.App`, so the worker would either ship with it or be tested in a form that doesn't ship.

**Considered and set aside: an HTTP server on `System.Net.HttpListener`,** which is in the base runtime. It
would preserve the HTTP wire format, with the existing client unchanged, for about one new server type. On Windows it sits
on http.sys, where listening on anything but localhost needs a URL reservation made by an administrator, and it
gets no new features from Microsoft. It also brings none of ASP.NET Core's pipeline. Not verified by running.

## Piece 3: discovery across machines

### What the router's reconciliation needs from a registry

- **A cheap read from memory.** `ServerEndpointAddresses` is read synchronously on every pass, at least once a
  second, from async code. It must never do network I/O.
- **Liveness is entirely the registry's job.** The router never drops a connection because sends fail. An
  address that stays listed retains its routes: `HasLiveConnectionTo` returns true, request/response sends go to
  the address and fail at the wire instead of waiting within the handler-availability timeout, and
  `AwaitReadinessAsync` reports ready.
- **One address per `EndpointId`,** replaced when the endpoint announces again. An address that leaves, and a new
  one that appears, is how the router sees a restart and fetches the advertisement afresh.
- **A change signal is optional.** `AwaitPossibleMembershipChange` defaults to waiting out its timeout, which
  the router sets to one second.
- **Announcing must not do network I/O inline.** `AnnounceEndpointAddress` and `RetractEndpointAddress` are
  called once each, synchronously, inside the endpoint's start and stop, and an exception there fails the start.
  A network announcer has to maintain the announcement in the background.

### Forms the registry could take

| Form | What is configured | How liveness is known | Size (estimate) | Main cost |
|---|---|---|---|---|
| A fixed address list | Every endpoint's address, on the other machine | It isn't | 1 type, about 20 lines | Fails the sign-out case, below |
| Fixed addresses, each listed while a watch connection to it stays open (TCP only) | The same | Exactly for a process's death; by keepalive for a silent-vanish | 2 types, 150–250 lines | Fixed ports. It gives up "addresses are ephemeral and never configured", the one design rule of same-machine hosting. |
| A registry server, where an announcement lives as long as the announcer's connection to it | Only the registry server's address | The same | 4–5 types, 400–600 lines | The registry server's process must be up for anyone to find anyone |
| Broadcast beacons that expire | Nothing | It lags by the expiry time | 3 types, 250–350 lines | A second protocol, UDP firewall rules, uncertain on CI runners |

Sharing `InterprocessEndpointRegistry`'s state file is not a form: its liveness check and its
synchronization are per machine.

**The fixed address list is the simple version, and it fails the sign-out case.** After the guest signs out,
the worker's address stays listed, so its route stays. The observer's tueries then fail at the wire at once
instead of waiting, `AwaitReadinessAsync` reports ready for a worker that is gone, and a restart at the same
address never fetches the advertisement afresh.

**The registry server form is the recommended one.** It is `InterprocessEndpointRegistry`'s own concept,
"addresses whose announcing process is no longer running are invisible", said over a network:

- **It sees that a process on the other machine ended,** because the operating system closes that process's
  connection. Keepalive covers a silent-vanish.
- **A sign-out removes every entry of the guest at once.** The router drops the connections, and sends wait
  within the handler-availability timeout. Its default is 30 seconds, likely shorter than a sign-in, so the
  specifications would declare a longer one.
- **After the next sign-in the new processes announce new addresses,** which replace the old ones by
  `EndpointId`. Tevents the worker published meanwhile are held by `RequirePeers` until first contact.
- The specification process on the host is the natural home of the registry server. The guest's endpoints start
  before it exists, so their announcers must keep retrying.

### An alternative: let the router see liveness itself

The forms above preserve the model in which the registry reports "who is up, and where". The alternative is to
move "who is up" to where it can be observed: the connection. The router would hold a connection to each peer
and drop the peer's routes when that connection ends, as it does today when an address leaves the registry,
and connect again while the address stays listed, as it does today for a failed connect.

- A fixed address list would then be a correct registry, and a registry server could be a plain address book.
- It needs a way for a transport client to report that a peer is gone. Named pipes and TCP can say so at once;
  HTTP could only probe.
- It changes what `IEndpointRegistry` means, and it touches the router's delivery machinery, so it must be
  walked through the exactly-once in-order guarantee before anything is built.

### What Deskmancer needs of it

Read from Deskmancer's code on 2026-11-14:

- **Deskmancer has two channels, each with a registry of its own,** two registry files in one directory that the
  specification process makes for the run:
  - the observation channel (registry `Deskmancer.ExternalObservation`): the worker's `ExternalObservationEndpoint`
    and the specification process's `ExternalObservationObserver`;
  - the real-Windows driver's channel (registry `Deskmancer.RealWindowsDriver`): the driver process's
    `RealWindowsDriverEndpoint` and the specification process's `RealWindowsDriverClient`.
- **The worker and the driver do not converse with each other.** The driver starts Deskmancer as a process, with
  launch arguments, and each of the two converses only with the specification process. `RealWindowsDriverChannel`
  says it: "the two channels share a directory and nothing else: Deskmancer's worker never meets the driver's
  tessages."
- **So nothing in the guest needs the local registry beside the one across machines:** every conversation there
  crosses to the host. An endpoint discovering through exactly one registry is enough.
- **And it needs two registries across machines that stay apart,** as the two files do today: two registry
  servers, or one that separates registries by name.

### The suite boundary

Today the registry's name and directory are the suite boundary, which is what lets Deskmancer's fixed
`EndpointId`s coexist across concurrent runs. Across machines the boundary becomes the registry server's
address, or the configured address list. That matters if several guests run at once.

### What is built (2026-11-14)

Magnus chose the registry server form: "it is alpha, we are not promising api stability, and it is what you
recommend."

- **`EndpointRegistryServer` and `NetworkEndpointRegistry`,** in Compze.Hosting's `Compze.Hosting.AcrossMachines`,
  beside `InterprocessEndpointRegistry`: 2 public types and 5 private ones, about 450 lines. A process opens a
  registry on the server by name, and an endpoint participates in it as in any registry.
- **Registries of different names share nothing but the server,** which is what Deskmancer's two channels need.
- **An announcement is in the registry for as long as its announcer's connection to the server lasts.** The
  connection is set up as the TCP transport's are, keepalive included (`TcpConnection`, now shared with
  Compze.Hosting).
- **Each end sends the other its whole state whenever it changes,** never a change to it: what the process
  announces one way, the registry's membership the other. A reconnect needs nothing but to send again.
- **Without a connection to the server a registry lists nothing,** and tries to connect every second. So it can
  be opened, and announced to, before the server exists.
- **What the router's reconciliation needs** holds: membership is read from memory,
  `AwaitPossibleMembershipChange` wakes when the server reports a change, and announcing does no network I/O
  inline.
- **Specified** by the 16 specifications in `test/Compze.Tests.Integration/AcrossMachines`: registry against
  registry through a server on loopback, the server's absence and return, and two endpoints in hosts of their
  own that find each other through it, over every transport of the matrix.

### Tested across machines (2026-11-14)

The lab program has a second way to converse, `converse-through-registry`: a conversing endpoint on the host
that receives no address. It hosts the registry server, as a specification process would, and finds the lab
endpoint through the lab registry. The lab endpoint in the guest receives only the server's listening address, and
is started before the server exists. `C-VM-ConverseWhileTheLabMachineVanishes -ThroughRegistry` runs it.

**What a conversation through the registry experienced** (a Debug build, one run of each):

| What was done to the lab machine | The host's router dropped its route to the lab endpoint | A tuery in flight | A tuery issued while it was away | Once it was back |
|---|---|---|---|---|
| Nothing | | | | Found 0.5–0.7 s after the registry server started. The first tuery 110–370 ms, then 1–2 ms |
| The lab program killed, and started again 12 s later | Within 0.8 s of the kill | | Received a response after 16.6 s, at the endpoint's new address | The next tuery in 2 ms |
| Paused for 22 s | 5.6 s after the pause | Failed after 8 s: `EndpointUnreachableException` | Received a response after 16.9 s: 6.6 s after the resume | The next tuery in 2 ms |
| Disconnected from the network for 22 s | 5.5 s after | Failed after 8 s, the same | Received a response after 12 s: 1.3 s after it was connected again | The next tuery in 2 ms |
| The lab program killed, and not started again | Within 0.8 s of the kill | | Failed after 30 s: `NoHandlerForTypermediaTypeException`, which names the handler-availability timeout | |

- **The sign-out case behaves as wanted.** A tuery issued while the endpoint is away waits, where a client given
  the address failed at the wire. The returning endpoint responds from its new address.
- **A resumed guest takes about 6 s to rejoin:** its connection to the server ended while it was paused, which
  it learns from keepalive after 5 s of silence. It then connects again within a second.
- **A route is dropped faster than keepalive's 10 s** when the connection had already been silent for some
  seconds: the silence before the first probe counts from the last frame.

### What is left of the registry

- **Deskmancer's use of it:** an environment for its two channels that participates in a `NetworkEndpointRegistry`
  over the TCP transport, and how the guest's processes receive the server's address. On the switch `Lab NAT` the
  host's address is the same on every host and after every restart.
- **Specifications across processes.** A participant's end is specified by disposing its registry in the same
  process, and tested for real only in the lab.
- **No limit on the size of what is received, and no security,** as for the transport.
- **The server maintains its registries in memory.** One that starts again knows nothing until the participants
  have connected again, which takes them up to a second.

## TCP compared with HTTP

### Measured

Both measured 2026-11-13 with `RemoteTueryPerformanceTests`: a Debug build, loopback, a tuery with an empty
result, five alternating rounds with the machine otherwise at 4–10% load. Named pipes stand in for TCP, which
was not measured.

| | HTTP | Named pipes |
|---|---|---|
| One tuery after another, per tuery | about 0.31 ms | about 0.21 ms |
| 100 tueries at once, per tuery | about 0.03 ms | about 0.03 ms |
| The specification process's peak working set | about 144 MB | about 111 MB |

- So the framed protocol completes a single round trip about 1.5 times faster, and a burst no faster.
- Most of a round trip is spent above the transport, in both. A Debug build slows Compze's own code more than
  Kestrel's, and a real payload shrinks the transport's share further.
- To repeat it, run the performance specifications' executable with `-class` naming the specification class and
  `-showLiveOutput`, with `GITHUB_ACTIONS=true` set, which makes the fixture send the timing summaries to the
  test output. Change the copy of `TestUsingPluggableComponentCombinations` beside the executable to choose the
  transport.

### What each is good for

- **TCP would be the protocol Compze already owns, on a second carrier.** The framing, the pool and the serving
  loop exist and are maintained for named pipes, which desktop suites need whatever is decided here. What TCP
  adds to maintain is the listener, the connection opener and the handling of connection death.
- **Under the transport seam as it is, TCP can do nothing HTTP cannot.** The seam is one request followed by
  one response, so every transport is used as that. What TCP has over HTTP there: no ASP.NET Core in the
  process, the faster single round trip, and a connection whose end notifies its holder at once that the peer
  process ended, which is what a registry across machines needs.
- **The HTTP transport uses almost nothing of what HTTP offers.** It is seven POST routes with custom headers
  and a string body, with no middleware, no authentication and no encryption, and a tuery sent as a POST can't
  be cached by anything. What HTTP has that a protocol of our own never will is reach: browsers, clients not
  written in .NET, proxies, gateways, the web's caches, platforms that route only HTTP, and tools such as curl.
  All of that concerns parties outside the conversation between two endpoints.
- **A pipeline belongs above the seam, where it serves every transport.** Every server dispatches through
  `TransportRequestHandlerMap`, and every send goes through `IEndpointTransportClient`. Authorization by tessage
  type, tracing and metrics placed there see tessages, where ASP.NET Core middleware would see seven routes.
- **Security on TCP is small to wire and long to harden.** Encryption and certificate authentication of both
  ends are `SslStream` around the connection, about 100–200 lines; Kestrel uses the same class. Distributing and
  renewing the certificates is the larger work, under HTTP too. What ASP.NET Core has and TCP would not: years
  of hardening against misbehaving peers, and its ready-made authentication handlers.
- **Where a protocol of our own would be worth being proud of** is a connection-oriented one, which this todo
  does not include: the connection as the peer relationship, both directions over one connection so that only
  one side must accept connections, and delivery streams sent ahead with acknowledgements instead of one round
  trip per tessage. That needs a different transport seam.

## Open decisions

1. **How a process learns its address on the shared network.** `TcpEndpointTransport` takes the `IPAddress`
   today; what finds it is open: a literal, a subnet to match, or an adapter's name.
2. **Ports.** Ports the operating system picks preserve the design rule and need firewall rules per program; fixed
   ports allow rules per port. Only picked ports are built.
3. **Which registry form:** decided and built, a registry server (Magnus, 2026-11-14). Which process hosts it is
   the application's choice; for Deskmancer the specification process is the natural one.
4. **The suite boundary across machines:** the registry's name on a registry server, as built.
5. **The shape of the CI matrix.** Decided for now 2026-11-14: one job for each persistence layer and transport,
   with the four DI containers inside it. `Tcp` is a transport of it. Which combinations CI has to run is a
   `todo:` in `ci.yml`.
6. **Whether the HTTP transport stays in the long run.** Most likely it does (Magnus, 2026-11-14): the only
   major argument against it is the run time of the full matrix, which is no good argument for removing a
   protocol. So what HTTP lacks across machines ("Piece 2") is work to do, not work that may never be needed.
   Its time limits are done since 2026-12-03.
7. **The CA2000 suppression in `TcpConnectionOpener`:** the analyzer cannot follow a socket's ownership into
   the `NetworkStream` that closes it. The alternative is an analyzer option for the whole repository
   (`dispose_ownership_transfer_at_constructor`).
8. **Whether the across-machines lab becomes specifications.** They would run only where the lab machine
    exists, so outside `C-Test` and CI, as Deskmancer's Hyper-V matrix does. Fixed ports (decision 2) would let
    the normal suite specify an endpoint that comes back at the same address, which today only the lab can produce.

## Recommended order of what is left

1. Deskmancer's use of the TCP transport and the registry across machines: see "What is left of the registry".
2. The multi-process specifications on TCP and through a registry server, with specifications for a peer
   process's death.

## How the branch came to main (2026-12-03)

Main fast-forwarded to the branch at 1b502fd80, which was its release. The merge of main into the branch on
2026-12-02 took main's source as it is, and the commits after it brought the branch's work back onto it, one part
each: the framed-connection transports, the TCP transport, `AspNetCoreEndpointTransport()` on `EndpointBuilder`,
the registry across machines, and the lab's program. The merges after that needed nothing of the kind.

- **Three packages have entries of the branch's:** Compze.Tessaging, Compze.Tessaging.Transport.AspNetCore and
  Compze.Hosting. The entries are in each changelog's top section, as on main, and the versions are as main has
  them: `C-Prepare-Release` splits the sections and gives the versions when the release is prepared.
- **The two testing packages have none any more:** the test matrix the branch changed in them lives in
  `test/Compze.Tests.Infrastructure` on main.
- **Verified:** the build has no warnings, and the full suite passes over the TCP, named-pipe and HTTP
  transports.
- **Tested across machines:** see "Tested across machines (2026-12-02)", and for version 3 of the wire the section
  after it.

## Not verified

- The cost of small writes, and how TCP's timings compare with HTTP's across machines.
- The .NET behaviors named above (Kestrel's reported address, the HTTP defaults, `HttpListener`'s URL
  reservations) are from knowledge, not run.
- How Deskmancer's Hyper-V runs will assign addresses. (Whether the worker and the test driver converse inside
  the guest is answered under "What Deskmancer needs of it": they don't.)
- Whether a specification exists that kills a peer process in the middle of a conversation. The harness can
  kill the process (`EndpointHostProcessHandle`).

## Noticed while investigating, not changed

- **The host's firewall rule for the lab stopped holding each time the host restarted:** it named the Default
  Switch's adapter by an id that Windows changes at each start. Settled 2026-12-02: the lab machine is on the
  switch `Lab NAT`, whose subnet, addresses and firewall rule stay as they are when the host restarts
  (`DevScripts/README.md`, "The across-machines lab").
