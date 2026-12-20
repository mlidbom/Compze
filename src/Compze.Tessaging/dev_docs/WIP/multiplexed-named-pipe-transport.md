# Many calls on one named pipe

> **Compze dropped its HTTP transport, Compze.Tessaging.Transport.AspNetCore, on 2026-12-05** (Magnus, topic
> `4a831db160a2428ea3f79264dad43fb2`). What this document says of HTTP and ASP.NET Core is history.

**Give each request an exchange id.** A client writes its next request as soon as the preceding frame has been
written. The server reads it even while earlier handlers are running. Whichever handler finishes first can send
its response first. The client delivers the response to the caller registered for that id.

Magnus approved topic 64 for implementation on 2026-12-02. The wire below is the contract for
the first version 2 implementation in increment 2. Its terminal outcomes, deadline and rejection during shutdown come from
the approved [remote call design](remote-call-outcomes.md). HTTP retains its request-scoped transport.

The wire is at version 3 since 2026-12-02: [the last section](#version-3-a-client-numbers-its-connections-and-a-deadline-travels-as-the-time-remaining)
says what changed, and holds where it differs from the sections before it. The transport-neutral classes are in
`Compze.Tessaging._private.Transport.FramedConnections`, and TCP speaks the same wire.

## What this buys

Today `NamedPipeClientConnectionPool` leases one of eight pipes through both the request write and the response
read. Eight two-minute handlers occupy all eight. A ninth call can time out waiting for a lease before its handler
gets a chance to run. The Java sidecar design calls out exactly this case. [Java participants](../TODO/java-participants-through-a-dotnet-sidecar.md)

Consider a long-running tommand, then a short tuery, then cancellation of the tommand. On the proposed pipe the
sequence can be `Request(1)`, `Request(2)`, `Response(2, Success)`, `Cancel(1)`, `Response(1, OutcomeUnknown)`.
The second caller gets its own result immediately. The first caller can abandon its wait as soon as it cancels.
Only complete frames take turns writing to the pipe. A large frame can delay the next frame for its transmission
time. A handler's execution time consumes one outstanding-request slot, never exclusive ownership of the pipe.

## Version 2 wire

Use the fresh `Compze.v2.<guid>` address and the `CPZE` major-version handshake. The client preface is four ASCII
bytes `CPZE`, byte 2, then a 16-byte client instance id (GUID in RFC 4122 byte order). The server accepts with
`CPZE`, byte 2 and a positive uint16 little-endian maximum number of outstanding requests. Complete the handshake
before sending application frames. A bad preface closes without dispatch. Legacy peers encounter the mixed-version
behavior in the remote call design. No lockstep flavor of version 2 ships first.

| Field in wire order | Encoding | Meaning |
|---|---|---|
| Remaining frame length | uint32 LE | Bytes following this field. Check the header, extensions and payload against this length before using them. |
| Frame kind | byte | 1 request, 2 response, 3 cancellation. |
| Code | byte | Existing request kind 1–7, approved response outcome 1–6, or 0 on cancellation. |
| Exchange id | uint64 LE | Nonzero and unique within this physical connection. The client assigns ids in write order. Responses and cancellations echo the request's id. |
| Extension length, then extension bytes | uint16 LE, then that many bytes | A typermedia request carries eight little-endian bytes of signed Unix milliseconds. Other version 2 extensions are empty. |
| Payload | Remainder of frame | Existing envelope and stream position on requests, outcome-specific data on responses, empty on cancellation. |

An id belongs to one attempt. Reconnecting starts another sequence on a different pipe. Retire a connection
before id exhaustion and drain it without wrapping the counter. The tessage's `TessageId`, sender's `EndpointId`
and delivery stream position retain their existing meanings. The client instance id identifies the lifetime of the
transport client across reconnects, including a pure client with no `EndpointId`. It grants no authority.

## Client

Maintain one lazily opened duplex connection per peer address. All callers share the opening task. A caller can
cancel its own wait for the connection without cancelling another caller's open. Give each connection one reader
and one writer. Neither runs consumer continuations inline.

1. **Wait for capacity.** Wait asynchronously on the peer's counting semaphore. Each caller's own cancellation and
   deadline remain active while it waits. Replace the ten-second busy-pool exception with an asynchronous wait. Prepare
   the serialized frame only once capacity has been acquired. A queued call whose budget expires has never been
   sent. The transport also accepts an ordinary stopping token for delivery and discovery.
2. **Claim the write.** Under one short synchronized update the writer claims a still-live request, assigns its
   id and registers its pending completion. That update is the transition to “may have executed”. It precedes the
   first possible application byte. A caller cancelling before the claim removes the request. A caller cancelling
   afterwards cannot undo the claim. A transport-owned token finishes the current frame or fails the connection.
   Cancelling one caller must never leave half its frame in front of someone else's.
3. **Match the reply.** The reader validates a complete response and settles exactly the entry for that id.
   Completion and local abandonment contend for one terminal transition visible to the caller. Success or a
   typed rejection already accepted by the reader wins over late cancellation. An abandoned caller gets its
   `RemoteCallCanceledException` or typed deadline outcome immediately. Reserve its id and capacity until the
   terminal response arrives or the pipe dies. Drop the late result, then release the slot once.
4. **Send cancellation.** Queue at most one `Cancel(id)` for a written or writer-claimed typermedia request.
   Finish its request frame first. Give cancellation precedence over queued request frames, with no second slot
   or credit to acquire. Cancellation needs no reply of its own. The original request still gets exactly one
   terminal response while the connection lives. Outgoing delivery and discovery can abandon their local waits
   without sending a typermedia cancellation into the receiver's work.

A writer or reader failure retires that connection exactly once. Complete writer-claimed requests still pending
as unknown. Work proven unsent can fail as not executed. A settled caller retains its original outcome. Move definitely unwritten waiters to one shared replacement under the original call budget. A failure to open
that replacement is reported before execution. No active post is replayed. A late read or close from
the retired connection can touch only its own pending table.

## Receiver, capacity and stop

The reader parses complete frames in wire order. It registers a request id before scheduling its execution and
immediately resumes reading. Handler execution, including a synchronous handler before its first await, takes
place off the reader. Each execution submits its complete terminal response to one writer when it finishes.
The writer serializes bytes in completion order. There is no waiting for a lower id to finish first.

Allow **64 outstanding requests per peer**, shared by all request kinds. This is an internal setting.
The client uses the smaller of its local limit and the server's advertised limit. For a conforming peer a full
window makes the next request wait at its sender. The reader always remains able to consume cancellations.
A duplicate request id, unsupported frame, over-window request, or response to an unknown id breaks that
connection. A late cancellation of an already finished id is harmless.

At the server, preserve each client instance's running-request count across reconnects. A replacement pipe acquires the peer's reader slot after the previous reader stops admitting requests. The slot is
released before waiting for its handlers. This also prevents a late handshake from displacing a live reader. Drop queued, unstarted requests
on the retired pipe and signal its running typermedia calls. Occupied execution slots return only when their
work actually exits. A new pipe may queue up to its negotiated window while old work winds down. Only free
execution slots may start that work. The reader never waits for a slot. Discard the per-client state once its
connection is gone and the last execution exits. This prevents a caller that times out and reconnects repeatedly
from accumulating handlers which ignore cancellation.

A `Cancel(id)` addresses only that connection's registered request. Signal the request's linked token outside
the reader and its lock. If the receiver still owns an unstarted request, withdraw it and respond with
`RefusedBeforeExecution`. An admitted handler that already started can finish, cooperate with cancellation or
ignore it. Its reply reports only what the receiver can prove. A cancel frame arriving after success cannot
change that success. A disconnect cancels outstanding typermedia calls on that pipe. Durable inbox receipt and
admitted best-effort work continue under their own ownership.

Endpoint stop closes the shared admission gate before retracting the address. It rejects newly decoded requests
and queued, unstarted requests it withdraws with `StoppingBeforeExecution`. It drains admitted executions
until it has passed their replies to the writer while the reader still accepts cancels. The retiring connection owns outstanding writes for up to two seconds, with immediate cancellation on forced stop.
Endpoint stop does not join that write tail. A partially transmitted rejection gives the caller an unknown
outcome. Endpoint resource release still waits for live writers to domain state under the approved stop policy.

## Why delivery order still holds

| Traffic | What owns its order |
|---|---|
| Exactly-once tevents and tommands | One `ExactlyOnceDeliveryStream` per sender–receiver pair still posts only its lowest outstanding sequence. It waits for the matching durable-admission acknowledgement and for `MarkAsReceivedAsync` before advancing. Other exchange ids may finish around it. None can acknowledge its head. |
| Exactly-once head rejected or awaiting a reply | Retain it in the outbox. On reconnect, retry the same receiver, id and sequence, recomputing the declared predecessor. The inbox accepts against its high-water mark or acknowledges the duplicate. Sender cancellation never counts a failed inbox handling attempt, marks an inbox row failed or unblocks the queue. |
| Best-effort tevents | One `BestEffortDeliveryStream` still sends one dequeued tevent at a time and awaits its own reply. Preserve the existing drop, pause, probe and opted-out queue policies. Across a broken pipe to the same receiver instance, let the next best-effort dispatch from that client instance wait for previously admitted best-effort work to finish. A discovery probe can establish reachability while that work is still running. |
| Typermedia and discovery | Independent calls can run and finish concurrently. A caller needing an order awaits the first call before making the second. An explicitly rejected post can be sent to a successor. An unknown post cannot be safely replayed on the strength of its exchange id. |

The ordering authority for durable delivery remains the outbox and inbox. In particular, increasing the pipe
window cannot start the next durable delivery while the sender awaits its current acknowledgement.

## Cost, alternatives and acceptance

- **One pipe per address** removes the pool of eight leased streams. It introduces per-connection reader/writer
  lifetimes, a pending table, a bounded window, and receiver execution ownership across reconnects. One broken
  pipe can make several calls unknown at once. Several pipes per peer would reduce that failure's reach, at the
  cost of scheduling calls across them and coordinating their windows.
- **A stable client instance id** costs 16 handshake bytes and receiver bookkeeping. A per-connection limit
  alone is simpler but reconnecting could repeatedly start another full window of uncooperative handlers. An
  endpoint-wide limit alone would make unrelated peers compete for every slot.
- **Estimated size**, from the six current named-pipe files (619 lines). Roughly 400–700 new or substantially
  rewritten production lines across framing, the duplex connection and receiver dispatch, plus 250–450 lines of
  transport and endpoint specifications. This is an engineering estimate before implementation. No public API
  additions are required specifically for multiplexing.
- **Black-box acceptance.** Hold the first handler, finish later tueries in reverse order, and assert their
  distinct results. Fill the window, cancel a waiter and prove zero handler entries. Cancel one running call with
  other calls still succeeding. Race a result with its cancel, lose a reply, and reconnect while the old handler
  ignores cancellation. Verify the execution bound and that a new connection can reuse an id safely. Interleave
  these cases with exactly-once and best-effort tevents. Restart at the durable-admission boundary and assert
  the receiver's recorded id sequence and committed effects. Exercise old/new version rejection in both directions.

## Decisions and pipe presence

On 2026-12-02 Magnus approved building multiplexing and delegated the choices to Compze's raigent. The raigent
confirmed one pipe per peer address, an internal shared window of 64, and the client instance id with accounting
across reconnects. Version 2 ships with multiplexing from its first release.

Magnus also approved checking a fresh GUID address before waiting for a connection (topic 45). Publish the
server address only after creating its listening pipe. On Windows, a missing named pipe fails immediately.
Enumerating the local named-pipe directory by its exact instance sname also sees a busy pipe. This check opens no
connection. The client waits to connect when the instance is present. [Win32 WaitNamedPipe](https://learn.microsoft.com/en-us/windows/win32/api/namedpipeapi/nf-namedpipeapi-waitnamedpipew)

On Unix, .NET uses a filesystem socket. A relative pipe sname resolves in the temporary directory with the
`CoreFxPipe_` prefix. A missing socket path proves there is currently no server at this instance address.
A socket file can survive a crashed process, so its presence alone proves nothing about liveness. Use the normal
bounded connect for a present path. A failure during connect or handshake proves that no request was sent.
[.NET pipe paths](https://github.com/dotnet/runtime/blob/release/11.0/src/libraries/System.IO.Pipes/src/System/IO/Pipes/PipeStream.Unix.cs) ·
[.NET Unix client](https://github.com/dotnet/runtime/blob/release/11.0/src/libraries/System.IO.Pipes/src/System/IO/Pipes/NamedPipeClientStream.Unix.cs)

## When to change the wire version

An addition that older peers can ignore preserves the wire version. A peer advertises an optional capability
through discovery. Its absence means the capability is unavailable, and a caller sends the new requests
only after the receiving peer has advertised support. Existing requests and results must work in both directions.
A change to the meaning or framing of an existing exchange that an older peer cannot interpret increments the
wire version across HTTP, TCP and named pipes together.

[Subscription notifications](../DONE/best-effort-delivery-signals.md) use this rule. Two processes running
the published 0.23.0-alpha Tessaging library and a notification-capable build exchanged tueries and tevents in
both directions on all three transports using version 3. Only a pair that both advertised the capability received
a delivery-start notification.

## Version 6: one request carries a run of a delivery stream's exactly-once tessages

Built 2026-12-14 on the branch delivering-a-pairs-waiting-tessages-in-batches, on Magnus's go on the topic
`872c58eabf324e46ab959e76e564a287`: [delivering a pair's waiting tessages in batches](delivering-a-pairs-waiting-tessages-in-batches.md).

- **A request of kind 1, exactly-once tessages,** replaces the kinds 1 and 2, an exactly-once tevent and an exactly-once
  tommand, which carried one tessage each. After its empty extension block come the sender's endpoint id, a
  length-prefixed UTF-8 string, and the tessages' count, an int32 of at least 1. Then, for each tessage: its id, its type's
  id and name and its body, each a length-prefixed UTF-8 string, and its sequence number and its declared predecessor,
  each an int64. The tessages are consecutive members of the sender's delivery stream to the receiver, in its order, and
  the inbox admits them as one. The response is as for the kinds it replaces. Kind 2 is no longer used.
- **A pipe's name** is `Compze.v6.<guid>`. Prefaces, introductions and every other frame are as in version 5.

## Version 5: a rejection for a mismatched predecessor reports what the receiver last admitted

Built 2026-12-14 on the branch a-refusal-tells-the-sender-what-the-receiver-admitted, decided by compze-owner-rep on
the topic `78de52a667cd4943b5f15a40e389341b`, where a receiver redeployed without a tessage's type could stop its
sender's exactly-once stream for good.

- **Outcome 7, rejection pending a predecessor,** applies to an exactly-once tessage whose declared
  predecessor isn't the last the receiver's inbox admitted from the sender. After its failure type and detail, as an
  outcome 5 response has them, comes the sequence number of that last admitted tessage, an int64. The inbox rejected
  such a tessage with outcome 5 before.
- **A pipe's name** is `Compze.v5.<guid>`. Prefaces, introductions and every other frame are as in version 4.

## Version 4: a best-effort tevent names its publisher instance

Built 2026-12-06 on the branch tessaging-best-effort-handover, decided by compze-owner-rep with Magnus's yes on the
topic `44e99068ea5e4882a2eaf473f626af2d`. A subscriber orders a publisher's instances by it:
[best-effort delivery across a publisher's instances](best-effort-delivery-across-a-publishers-instances.md).

- **A best-effort tevent request (kind 7)** ends, after its body, with two more length-prefixed UTF-8 strings: the
  publishing endpoint's id and its instance id, a version-7 GUID (`EndpointInstance`). The other kinds are as in
  version 3.
- **A pipe's name** is `Compze.v4.<guid>`. Prefaces, introductions and every other frame are as in version 3.

## Version 3: a client numbers its connections, and a deadline travels as the time remaining

Built 2026-12-02 on the branch tcp-protocol. Both changes were decided by compze-owner-rep on the tcp-protocol
aigent's proposals, with Magnus's go on the topics "TCP: the first call after a machine comes back waits ten
seconds" and "TCP: a deadline needs the two machines' clocks to agree". One version carries both, on named pipes,
TCP and HTTP.

### The wire

- **The client's preface** is `CPZE`, byte 3, the 16-byte client instance id, then **the connection number**: uint64
  little-endian, never zero, higher for each connection the client instance opens (`ExchangeFraming.ClientIntroduction`).
  The server's acceptance is as in version 2 but for the version byte.
- **A typermedia request's extension** is eight little-endian bytes of signed **milliseconds remaining** until the
  call's deadline, where version 2 had the deadline's Unix milliseconds.
- **A pipe's name** is `Compze.v3.<guid>`, made from the same constant as the version byte (`ExchangeFraming.Version`).
- **HTTP** has its routes under `/compze/v3/`, responds with `Compze-Protocol: 3`, and carries the milliseconds
  remaining in `Compze-Deadline-Remaining-Ms`, which replaces `Compze-Deadline-Unix-Ms`.

**Mixed versions.** 0.19.0-alpha shipped version 2, and a changed version 2 would have been unreadable to those peers.
A client connects only to pipes of its own version, so a version 2 and a version 3 peer never connect over a pipe.
HTTP responds to a request on a route of version 2 with the 426 problem document that the unversioned routes get. No TCP
transport was released with version 2. As first released, in 0.21.0-alpha, a server closed a connection at the first
byte of a preface that was not its own, without a word. See "How peers report protocol version mismatches" below for the subsequent behavior.

### The connection number

**The fault.** Over a pipe both ends of a connection end together. Over TCP one end can outlive the other: whenever
the server could not receive the client's close, because its machine was paused, cut off, or behind a firewall that
dropped it. Measured in the across-machines lab 2026-12-02 with version 2: a guest was paused for 22 s, and the
client's keepalive ended its connection meanwhile. After the resume the client's new connection reached the guest at
once, but the first tuery took 10.7 s: the server still held the client instance's old connection, and only its own
keepalive ended it. A connection's reader awaits the instance's reader slot (`ServerPeer.Reader`) before it writes
the handshake's acceptance, and the client waits for that acceptance under its 10-second budget for opening and
negotiating, so the run was a second from failing. ([The lab runs](../TODO/tcp-transport-and-discovery-across-machines.md))

**What the reader slot protects, all of which stays.** The server can't distinguish a replacement from a straggler by the
order they arrive in: a client can give a connection up while opening it and open another, and the first one's
introduction can reach the server last. Only the client knows which is newer. So "the newest arrival ends the older
connection" is unsafe. The slot protects:

- **(a) Never two readers admitting for one client instance at once.** What the old connection's reader admits, it
  admits before anything the new connection carries.
- **(b) Best-effort dispatch waits for admitted best-effort work** (`ServerPeer._bestEffortExecuting`).
- **(c) A straggler never displaces a live reader.**

**The server** tracks, for each client instance, the highest connection number it has seen
(`ServerPeer.TrySupersedeWith`).

- **A connection with a higher number supersedes.** The server closes the connection it supersedes, under its
  reader. That reader stops as it does when its client is gone: it signals the connection's running typermedia
  calls, and releases the slot once it has left its read loop. The new connection takes the slot only then, so (a)
  holds as before. The execution slots and (b) are not touched.
- **A connection whose number is not higher is a straggler.** It is closed without an acceptance, and neither the
  live connection nor the slot is touched: (c).
- **A superseded connection that was itself still waiting for the slot** gets it in its turn, fails to write its
  acceptance on its closed stream, and releases the slot to the one after it.
- **The server removes a client instance** when its last connection has ended and its last execution has exited, as
  before, and its highest number with it. A straggler that arrives after that is served as a first connection.
  Nothing live is displaced, and the client's next connection supersedes it.
- **One connection per client instance and server** is what the numbering assumes, as the slot always did. A client
  that reached one server through two addresses would have each of its connections supersede the other. An
  endpoint has one address.

**Exactly-once in order, walked through.** The inbox admits a tessage only when its high-water mark for the sender
equals the predecessor the tessage declares, and acknowledges one at or below the mark as a copy. So order and
deduplication never rested on which connection carried a tessage.

- **Sequence N is read on connection A and admitted, and its acknowledgement is lost. A is superseded, and B sends
  N again, then N+1.** The mark is at N: the second N is acknowledged as a copy and not handled again, and N+1 is
  admitted.
- **A is superseded in the middle of N's frame.** The reader never had a whole frame, so N was never admitted. B's
  N is the first, and N+1 follows it.

**Specified** on one machine, on named pipes and TCP, with a client played by hand that leaves the connection it
replaces open: `Given_a_client_instance_whose_connection_an_endpoint_is_serving` (a higher, a lower and the same
number, and two higher ones right after each other), `When_a_client_introduces_a_connection_that_an_endpoint_cannot_serve` (the preface of another version, connection
number zero), and `When_a_client_replaces_its_framed_connection_while_delivering_exactly_once_tommands` (the two
cases above).

### The deadline

**The fault.** Version 2 sent the UTC instant of a call's deadline, and the receiver compared it with its own clock
(`TransportRequestHandlerMap`, on every transport). A receiver whose clock was ahead of the caller's by more than a
call's budget rejected every such call as expired before it ran. One whose clock was behind signalled its handler
late. Magnus, 2026-12-02: "Clock skew is not a rare edge case I would not think, more like very common".

**What travels** is how many milliseconds remain until the deadline when the call is sent, rounded up, and zero once
it has passed (`RemoteCallDeadline.MillisecondsRemaining`).

- **A framed-connection transport reads it as it writes the frame** (`ExchangeFraming.EncodedFrame`), after any wait
  for capacity and for the writer, beside the exchange id it fills in at the same moment.
- **HTTP reads it as it builds the request**, before it connects. The time a connect takes is not counted.
- **The receiver makes its own instant of it when the call arrives** (`RemoteCallDeadline.OfACallArrivingWith`): the
  framed-connection transports when the reader has the whole frame, HTTP before it reads the body. A negative
  time is an invalid frame. A time that would pass the last instant .NET can express gives that instant.
- **Within a machine the deadline is still one instant.** A handler sees its own machine's instant
  (`IRemoteTypermediaCall.Deadline`), and a call it forwards sends what is left of it, so a route wait, a retry and a
  forwarded call still spend the one budget.

**What it costs.** The receiver does not count the time a call was on its way, so its instant is later than the
caller's by that much. Rounding up means it is never earlier. The caller enforces its own deadline as before.

**Specified** on every transport: `When_a_typermedia_call_arrives_saying_how_long_remained_until_its_deadline`, with
a caller played by hand, and `every_step_of_a_composed_navigation_receives_what_remains_of_the_one_budget_in_its_own_scope`.

### Looked at afterwards, not changed with this

The client's 10-second budget for opening and negotiating was within a second of failing in the lab with version 2.
With version 3 the acceptance no longer waits for the old connection. The budget still deserves a look.

## How peers report protocol version mismatches

Built 2026-12-03 on the branch tcp-protocol, on Magnus's go on compze-owner-rep's topic "Fail at once, naming both
versions, when a peer speaks another wire protocol?".

**The fault.** Cloyt moved its hub to 0.21.0-alpha, which speaks version 3. A client still on 0.19.0-alpha,
which speaks version 2, took the hub's version 3 pipe for no hub at all, and waited 30 seconds for one to appear.
Nothing said that the two spoke different versions. The released clients cannot be changed. What can be is how
version 3 handles every other version, so that the next break of the wire says what it is.

**What a client does.** When it finds that the endpoint speaks another version it fails the exchange at once, with
a `ProtocolVersionMismatchException`, and its connection is not replaced
(`ClientConnection.CanReconnect`). The caller gets a `TessageNotExecutedException` with that as its cause: nothing
was executed. The message names both versions and says which process to upgrade, the one that speaks the older
version. The exception is internal: no code can recover from what was deployed.

**How each transport reports its version.** Later versions must preserve this behavior. A version that changed any of this could not
be distinguished from a peer that is not there by the versions before it.

- **Named pipes: the name.** A pipe is named `Compze.v<version>.` and then what makes its name unique. A client
  reads the version from the name and does not connect to a pipe of another version, whether it exists or not
  (`NamedPipeAddress.VersionSpokenByTheServerOf`). The first version named its pipes `Compze.` and 32 hexadecimal
  digits, which is read as version 1.
- **A framed connection, over TCP or a pipe: the preface.** A preface is `CPZE` and one byte, the version. A client
  says its preface first. An endpoint responds with its own, also to a client whose version it does not speak
  (`ExchangeFraming.RefuseClientOfAnotherVersionAsync`), and a client reads the endpoint's version from that
  response (`ExchangeFraming.ReadPeersVersionAsync`).
  - The endpoint reads while it responds, and until the client closes the connection, for two seconds at most. A
    client says all its first words before it reads, and the endpoint does not know how many they are in another
    version. Over a pipe they reach the endpoint only as it reads them, so an endpoint that responded first waited
    for a client that waited for it: found by the specification, on named pipes. And an endpoint that closed first
    would close with words of the client's unread, which resets a TCP connection and can discard the response.
  - The endpoint logs a warning that names both versions, the address it listens at, and which process to upgrade.
- **HTTP: the response to a request.** A route begins with `compze/v<version>/`. An endpoint responds to a request on a
  route of any version but its own with 426, Upgrade Required, and its own version in the header `Compze-Protocol`,
  before it dispatches anything. A client that gets that response reads the endpoint's version from the header.

**What is not covered.** A peer that says nothing in any of these ways is handled as before: a version 2 endpoint
closes a TCP connection without a word, and returns 404 for a route of version 3. No version 2 TCP transport was
released. Every HTTP endpoint released before this returns 404 for a route of a later version, 0.21.0-alpha's
included.

**An endpoint that discovers such a peer** in its registry passes it over: it cannot query it for the types it serves.

- It logs the failure as a warning at each reconciliation pass, as it does for any peer it cannot reach, now with the
  versions in it. Nothing stops the retrying: left as it is.
- The router tracks each such address for as long as the registry lists it
  (`TessagingRouter.RegisteredEndpointsOfAnotherProtocolVersion`). A call that waited the full handler-availability
  timeout for a typermedia handler and found none names them in its `NoHandlerForTypermediaTypeException`, with
  both versions and which process to upgrade: the handler may be one of theirs. The call still waits for the timeout to expire,
  since the handler may as well be on an endpoint that has not come up yet.
- Not done for a tommand that finds no receiver (`NoHandlerForTessageTypeException`), nor for an endpoint awaiting
  readiness (`EndpointNotReadyException`): their failures say nothing of versions.

**Specified** on one machine, with an endpoint of version 4 simulated on each transport:
`When_a_pure_client_connects_to_an_endpoint_that_speaks_a_later_version_of_the_transport_protocol` and
`Given_an_endpoint_whose_registry_lists_an_endpoint_that_speaks_a_later_version_of_the_transport_protocol` (named
pipes, TCP and HTTP), `When_a_client_introduces_a_connection_that_an_endpoint_cannot_serve` (a client of version 2 and one
of version 4, on named pipes and TCP), and for HTTP a request on a route of version 2 and of version 4, in
`When_a_remote_endpoint_serves_concurrent_calls`.
