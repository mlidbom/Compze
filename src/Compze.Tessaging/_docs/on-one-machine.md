# Processes on one machine

An application may be several processes on one machine: say a desktop application, a background indexer and a tray
helper, each hosting endpoints that converse with the others'. Tessaging connects them with no web server, no ports or
addresses to configure, and no database server: each process declares its endpoints and names the registry the
application's processes share.

## Named pipes, and an address for each start

The named-pipe transport is part of Compze.Tessaging, built on .NET's own pipes, so a process loads no web stack for
it. An endpoint declares it in its environment with `NamedPipeEndpointTransport()`.

- **A new address each time an endpoint starts.** Addresses are never configured, nor written down anywhere: the
  endpoint's `EndpointId` is what identifies it, and discovery finds where it listens now.
- **Only the same user.** A pipe accepts connections only from processes that run as the user that created it.
- **Windows, Linux and macOS.** On Linux and macOS, .NET's pipes are Unix domain sockets.

## The interprocess registry

Endpoints announce their addresses to an `InterprocessEndpointRegistry`, and find each other's there. Its state is a
file on the machine. Each complete announcement is visible at once to the other processes.

- **Its name and directory make the application.** The processes on the machine that open the registry of the same
  name, in the same directory, find each other's endpoints when they use the same discovery format, whichever user's
  and in whichever login session they are. During a
  format-changing upgrade, discovery resumes as endpoints reach the same format. Exactly-once delivery continues
  from the positions in their durable outboxes and inboxes. Another application opens a registry of its own.
- **`ParticipateIn(registry)` declares both sides,** finding the others through it and announcing the endpoint to it.
  `DiscoverEndpointsThrough` and `AnnounceAddressTo` declare one side each.
- **A crashed process's addresses disappear.** Each announcement records the process that made it, and an address
  whose process no longer runs is never listed.

An endpoint doesn't connect once and assume the result. It updates its connections to match what the registry lists
now: an endpoint that appears is connected to, one that leaves is dropped, and one that restarts at a new address is
reconnected, with what was waiting for it. An announcement wakes the other processes at once; a crash, which announces
nothing, is noticed within a second.

## An application of two processes

This application's indexer process reports its progress to its desktop process, with best-effort tevents: neither
process stores anything, so neither needs a database.

The tevents, and the identities of the two endpoints, are in a [tapi](~/docs/concepts.md#tapi) both processes
reference, an assembly that needs only Compze.Tessaging.Abstractions. An endpoint's identity is a type of its own here,
rather than its declaration, because the indexer refers to the desktop's endpoint, which only the desktop process
declares:

[!code-csharp[](on-one-machine.cs#tapi)]

Both processes run their endpoints in the same environment:

[!code-csharp[](on-one-machine.cs#environment)]

The desktop process handles the indexer's tevents:

[!code-csharp[](on-one-machine.cs#desktop_process)]

The indexer process publishes them:

[!code-csharp[](on-one-machine.cs#indexer_process)]

The two processes start in either order. The indexer requires the desktop's endpoint, so the tevents it publishes
before the two have found each other are held for the desktop, and delivered once they have. For tommands and tueries
sent before their handlers are found, see [Readiness and waiting sends](readiness-and-waiting-sends.md).

## Handing an endpoint over to its successor

An endpoint's process restarts, as when the application updates itself: the old process stops the endpoint, and a new
process starts it again. Between the two, the registry lists no address for the endpoint. Other endpoints ride that
out, as their sends wait for it and their tevents are held for it. A process that hosts no endpoint, such as a
short-lived tool that makes one call, would find none in those seconds.

- **The stopping process says that a successor is coming:** `HandOverToSuccessorAsync` stops the endpoint as
  `StopAsync` does, and leaves a mark of the handover in the registry in place of its address. The mark ends when the
  successor announces the endpoint, or once the time it has passed, also when the process that left it has exited.
- **An exactly-once endpoint that hands over between processes leaves the mark by itself** when its successor requests
  it, giving the successor the time its start waits for the endpoint: see
  [Endpoints](endpoints.md#the-lifecycle).

[!code-csharp[](on-one-machine.cs#handing_over)]

A process that hosts no endpoint looks an endpoint up by its `EndpointId`, with the registry's `GetAddressAsync`, and
connects to the address it gets, such as with a `TypermediaClient`, Compze.Tessaging's client for a process that
navigates endpoints' typermedia and hosts none:

[!code-csharp[](on-one-machine.cs#looking_up)]

- **During a handover, the look-up waits for the successor,** and returns its address, or with none once the
  successor's time has passed.
- **With no handover, it returns at once:** with the endpoint's address, or with none.
- **A call the stopping endpoint rejected is made again after a new look-up.** When an endpoint rejects a client's call
  with `EndpointStoppingBeforeExecutionException`, the next look-up waits for its successor. A call from one endpoint to
  another needs none of this: it
  [waits for the successor by itself](readiness-and-waiting-sends.md#calls-during-a-restart).

In a specification, open every instance of the registry with the same test clock, using
`InterprocessEndpointRegistry.OpenOrCreate(registryName, directory, clock)`. The registry stores the UTC instant
when the handover ends. Give the specification its own directory so that processes using system time cannot
misread that instant. An announcement still wakes a waiting client while the test clock stands still.

## Exactly-once across processes

Exactly-once endpoints need a domain database: the [environment on the Endpoints page](endpoints.md#the-environment)
declares one. An exactly-once endpoint runs in one process at a time, so two processes that share a domain database host
different endpoints of it.

## Across machines

Named pipes, `NamedPipeEndpointTransport()`, reach endpoints on the same machine. TCP, `TcpEndpointTransport(listenAddress)`,
reaches endpoints on other machines too.
