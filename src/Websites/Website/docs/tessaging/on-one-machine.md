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

The tessages, and the identities of the two endpoints, are in a [tapi](~/docs/concepts.md#tapi) both processes
reference, an assembly that needs only Compze.Tessaging.Abstractions. An endpoint's identity is a type of its own here,
rather than its declaration, because the indexer refers to the desktop's endpoint, which only the desktop process
declares:

[!code-csharp[](on-one-machine.cs#tapi)]

Both processes run their endpoints in the same environment:

[!code-csharp[](on-one-machine.cs#environment)]

The desktop process handles the indexer's tevents, and a tommand that shows its window:

[!code-csharp[](on-one-machine.cs#desktop_process)]

The indexer process publishes them:

[!code-csharp[](on-one-machine.cs#indexer_process)]

The two processes start in either order. The indexer requires the desktop's endpoint, so the tevents it publishes
before the two have found each other are held for the desktop, and delivered once they have. For tommands and tueries
sent before their handlers are found, see [Readiness and waiting sends](readiness-and-waiting-sends.md).

## Handing an endpoint over to its successor

An endpoint's process restarts, as when the application updates itself: the old process stops the endpoint, and a new
process starts it again. Between the two, the registry lists no address for the endpoint. Other endpoints ride that
out: [none of their calls is lost](readiness-and-waiting-sends.md#calls-during-a-restart), as they wait for it, and their
tevents are held for it. But a program that [looks the endpoint up](#calling-endpoints-from-a-process-that-hosts-none), to
start it if it doesn't run, would find none in those seconds, and start one too many.

- **The stopping process says that a successor is coming:** `HandOverToSuccessorAsync` stops the endpoint as
  `StopAsync` does, and leaves a mark of the handover in the registry in place of its address. The mark ends when the
  successor announces the endpoint, or once the time it has passed, also when the process that left it has exited.
- **An exactly-once endpoint that hands over between processes leaves the mark by itself** when its successor requests
  it, giving the successor the time its start waits for the endpoint: see
  [Endpoints](endpoints.md#the-lifecycle).

[!code-csharp[](on-one-machine.cs#handing_over)]

In a specification, open every instance of the registry with the same test clock, using
`InterprocessEndpointRegistry.OpenOrCreate(registryName, directory, clock)`. The registry stores the UTC instant
when the handover ends. Give the specification its own directory so that processes using system time cannot
misread that instant. An announcement still wakes a waiting look-up while the test clock stands still.

## Calling endpoints from a process that hosts none

A process that only calls endpoints, such as a command-line tool or a user interface, needs no endpoint of its own. It
calls them with a `TypermediaClient`, which finds them through the registry they announce themselves in. This tool has
the desktop show its window:

[!code-csharp[](on-one-machine.cs#client_process)]

- **Its `Navigator` behaves as an endpoint's.** A call waits until the endpoint it goes to is found, also while a
  successor replaces that endpoint's process: see
  [Readiness and waiting sends](readiness-and-waiting-sends.md#waiting-sends) and
  [Navigating a typermedia API](~/docs/typermedia/navigating.md).
- **The registry must stay open until the client is disposed.** The client looks for endpoints in it for as long as it
  lives, and doesn't dispose it. So an application that uses one client for as long as it runs disposes both as it
  stops, the client first.
- **A client goes on when its registry can't be read.** It calls the endpoints it knows, and reads the registry again. When a
  call [finds no endpoint](readiness-and-waiting-sends.md#when-no-handler-comes-in-time) meanwhile, the exception's message
  says why the registry couldn't be read.

A program that must know whether an endpoint runs, such as one that starts it when it doesn't, looks it up by its
`EndpointId`, with the registry's `GetAddressAsync`:

[!code-csharp[](on-one-machine.cs#looking_up)]

- **During a handover, the look-up waits for the successor,** and returns its address, or null once the successor's time
  has passed.
- **With no handover, it returns at once:** the endpoint's address, or null.

A call made right after the desktop was started waits until its endpoint can be called.

## Exactly-once across processes

Exactly-once endpoints need a domain database: the [environment on the Endpoints page](endpoints.md#the-environment)
declares one. An exactly-once endpoint runs in one process at a time, so two processes that share a domain database host
different endpoints of it.

## Across machines

Named pipes, `NamedPipeEndpointTransport()`, reach endpoints on the same machine. TCP, `TcpEndpointTransport(listenAddress)`,
reaches endpoints on other machines too.

The interprocess registry lists the endpoints of one machine. For endpoints at addresses that you know, such as a server's,
`IEndpointRegistry.FromAddresses(...)` is a registry that always lists the addresses it is given. A `TypermediaClient` or
an endpoint, with `DiscoverEndpointsThrough`, finds them through it, also those that start later.
