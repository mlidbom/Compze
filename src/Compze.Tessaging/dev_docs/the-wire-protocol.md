# The wire protocol

Compze's transports, named pipes and TCP, speak one wire, at version 7 (`ExchangeFraming.Version`). A connection carries
many calls at once: each request has an exchange id, a client writes its next request as soon as the preceding frame has
been written, the server reads it even while earlier handlers run, and whichever handler finishes first sends its response
first. The transport-neutral classes are in `Compze.Tessaging._private.Transport.FramedConnections`.

## A connection

- **The client's preface:** the four ASCII bytes `CPZE`, the version byte, the 16-byte client instance id (a GUID in
  RFC 4122 byte order), then the connection number: uint64 little-endian, never zero, higher for each connection the
  client instance opens (`ExchangeFraming.ClientIntroduction`).
- **The server's acceptance:** `CPZE`, its version byte and a positive uint16 little-endian maximum number of
  outstanding requests. The handshake completes before any application frame. A bad preface closes the connection without
  dispatch.
- **A named pipe's name** is `Compze.v7.` and a GUID, made from the same constant as the version byte.
- **The client instance id** identifies the lifetime of the transport client across reconnects, including a pure client
  with no `EndpointId`. It grants no authority.

## A frame

| Field in wire order | Encoding | Meaning |
|---|---|---|
| Remaining frame length | uint32 LE | Bytes following this field. The header, extensions and payload are checked against this length before they are used. |
| Frame kind | byte | 1 request, 2 response, 3 cancellation. |
| Code | byte | A request's kind (`TransportRequestKind`), a response's outcome (`TransportOutcome`), or 0 on a cancellation. |
| Exchange id | uint64 LE | Nonzero and unique within this connection. The client assigns ids in write order. Responses and cancellations echo the request's id. |
| Extension length, then extension bytes | uint16 LE, then that many bytes | A typermedia request carries eight little-endian bytes of signed milliseconds remaining until the call's deadline. Other extensions are empty. |
| Payload | The rest of the frame | The request's envelope, the outcome's data on a response, empty on a cancellation. |

An id belongs to one attempt. Reconnecting starts another sequence on another connection. A connection is retired before
its ids run out, and drained, without wrapping the counter.

- **Exactly-once tessages, kind 1:** after the empty extension block come the sender's endpoint id, a length-prefixed
  UTF-8 string, and the tessages' count, an int32 of at least 1. Then, for each tessage: its id, its type's id and name
  and its body, each a length-prefixed UTF-8 string, and its sequence number and its declared predecessor, each an int64.
  The tessages are consecutive members of the sender's delivery stream to the receiver, in its order, and the inbox admits
  them as one. Kind 2 is no longer used.
- **A best-effort tevent, kind 7,** ends, after its body, with two more length-prefixed UTF-8 strings: the publishing
  endpoint's id and its instance id, a version-7 GUID (`EndpointInstance`). A subscriber orders a publisher's instances by
  it: [best-effort delivery across a publisher's instances](best-effort-delivery-across-a-publishers-instances.md).
- **Outcome 2, the handler's failure,** carries, after its failure type and detail as an outcome 5 response has them, the
  message of the exception that failed the call, a length-prefixed UTF-8 string.
- **Outcome 7, a rejection pending a predecessor,** carries, after its failure type and detail as an outcome 5 response
  has them, the sequence number of the last tessage the receiver's inbox admitted from the sender, an int64.

## The deadline

What travels is how many milliseconds remain until the call's deadline when it is sent, rounded up, and zero once it has
passed (`RemoteCallBudget.MillisecondsRemaining`), never the deadline's instant: the two machines' clocks needn't agree.

- **The sender reads it as it writes the frame** (`ExchangeFraming.EncodedFrame`), after any wait for capacity and for
  the writer, beside the exchange id it fills in at the same moment.
- **The receiver makes its own instant of it** when its reader has the whole frame
  (`RemoteCallBudget.FromRemainingMilliseconds`). A negative time is an invalid frame. A time that would pass the last
  instant .NET can express gives that instant.
- **Within a machine the deadline is one instant.** A handler sees its own machine's instant
  (`IRemoteTypermediaCall.Deadline`), and a call it forwards sends what is left of it, so a route wait, a retry and a
  forwarded call spend the one budget.
- **The receiver doesn't count the time a call was on its way,** so its instant is later than the caller's by that much.
  Rounding up means it is never earlier. The caller enforces its own deadline.

## The client

One duplex connection per peer address, opened lazily. All callers share the opening task, and a caller can cancel its
own wait for the connection without cancelling another caller's open. Each connection has one reader and one writer, and
neither runs consumer continuations inline.

1. **Wait for capacity.** A caller waits asynchronously on the peer's counting semaphore, with its own cancellation and
   deadline active while it waits. The serialized frame is prepared only once capacity has been acquired, so a queued
   call whose budget expires has never been sent.
2. **Claim the write.** Under one short synchronized update the writer claims a still-live request, assigns its id and
   registers its pending completion. That update is the transition to "may have executed", and precedes the first
   possible application byte. A caller cancelling before the claim removes the request; one cancelling afterwards
   can't undo it. Cancelling one caller never leaves half its frame in front of someone else's.
3. **Match the reply.** The reader validates a complete response and settles exactly the entry for that id. Completion
   and local abandonment contend for one terminal transition: success, or a typed rejection the reader already accepted,
   wins over late cancellation. An abandoned caller gets its `RemoteCallCanceledException` or its typed deadline outcome
   at once. Its id and capacity stay reserved until the terminal response arrives or the connection dies; the late result
   is dropped and the slot released once.
4. **Send cancellation.** At most one `Cancel(id)` is queued for a written or writer-claimed typermedia request, after its
   request frame, ahead of queued request frames, with no second slot or credit to acquire. It needs no reply of its own:
   the original request still gets exactly one terminal response while the connection lives. Outgoing delivery and
   discovery abandon their local waits without sending a typermedia cancellation into the receiver's work.

A writer or reader failure retires that connection exactly once. Writer-claimed requests still pending complete as
unknown; work proven unsent fails as not executed; a settled caller keeps its outcome. Definitely unwritten waiters move
to one shared replacement under their original call budget, and a failure to open it is reported before execution. No
post is replayed. A late read or close from the retired connection touches only its own pending table.

## The receiver, its capacity and its stop

The reader parses complete frames in wire order. It registers a request's id before scheduling its execution and
resumes reading at once. Handler execution, including a synchronous handler before its first await, takes place off the
reader. Each execution submits its complete terminal response to the one writer when it finishes, and the writer writes
in completion order.

- **64 outstanding requests per peer,** shared by all request kinds, an internal setting. The client uses the smaller of
  its own limit and the server's advertised one, so for a conforming peer a full window makes the next request wait at
  its sender. The reader always stays able to consume cancellations. A duplicate request id, an unsupported frame, a
  request over the window, or a response to an unknown id breaks the connection. A late cancellation of a finished id is
  harmless.
- **The running-request count is kept per client instance across reconnects.** A replacement connection takes the
  peer's reader slot after the previous reader stops admitting requests, and the slot is released before waiting for
  that reader's handlers. Queued, unstarted requests on the retired connection are dropped, and its running typermedia
  calls signalled. Execution slots return only when their work actually exits, so a caller that times out and reconnects
  again and again can't pile up handlers that ignore cancellation. The per-client state is discarded once its connection
  is gone and its last execution exits.
- **A `Cancel(id)`** addresses only that connection's registered request, and signals its linked token outside the reader
  and its lock. A request the receiver still holds unstarted is withdrawn with `RejectedBeforeExecution`. A handler
  that has started can finish, cooperate or ignore it, and its reply reports only what the receiver can prove. A
  disconnect cancels the outstanding typermedia calls on that connection. Durable inbox receipt and admitted best-effort
  work continue under their own ownership.
- **An endpoint's stop** closes the shared admission gate before retracting its address, rejecting newly decoded
  requests, and queued unstarted ones it withdraws, with `StoppingBeforeExecution`. It drains admitted executions until
  their replies are with the writer, while the reader still accepts cancellations. The retiring connection owns its
  outstanding writes for up to two seconds, with immediate cancellation on a forced stop, and the stop doesn't join that
  write tail: a partly transmitted rejection gives the caller an unknown outcome.

## Connection numbers: which connection of a client instance is served

Over TCP one end of a connection can outlive the other, as when the server's machine was paused or cut off and never
received the client's close. The server can't tell a replacement from a straggler by the order they arrive in, since a
client can give up a connection while opening it and open another, and only the client knows which is newer. So the
server tracks, for each client instance, the highest connection number it has seen (`ServerPeer.TrySupersedeWith`).

- **A connection with a higher number supersedes.** The server closes the connection it supersedes, under its reader. That
  reader stops as it does when its client is gone, and releases the reader slot once it has left its read loop. The new
  connection takes the slot only then, so never two readers admit for one client instance at once, and what the old
  connection admitted comes before anything the new one carries. The execution slots, and best-effort dispatch's wait for
  admitted best-effort work (`ServerPeer._bestEffortExecuting`), are not touched.
- **A connection whose number is not higher is a straggler.** It is closed without an acceptance, and neither the live
  connection nor the slot is touched.
- **A superseded connection that was still waiting for the slot** gets it in its turn, fails to write its acceptance on
  its closed stream, and releases the slot to the one after it.
- **The server removes a client instance** when its last connection has ended and its last execution has exited, and its
  highest number with it. A straggler that arrives after that is served as a first connection, and the client's next
  connection supersedes it.
- **One connection per client instance and server** is what the numbering assumes. An endpoint has one address.

Exactly-once order never rested on which connection carried a tessage: the inbox admits a tessage only when its
high-water mark for the sender equals the predecessor the tessage declares, and acknowledges one at or below the mark as a
copy. So a tessage admitted on a superseded connection whose acknowledgement was lost is acknowledged as a copy when the
new connection sends it again, and one superseded in the middle of its frame was never admitted.

## Why delivery order holds on a shared connection

| Traffic | What owns its order |
|---|---|
| Exactly-once tevents and tommands | One `ExactlyOnceDeliveryStream` per sender and receiver pair posts only its lowest outstanding sequence numbers, and waits for the durable admission's acknowledgement and for `MarkAsReceivedAsync` before advancing. Other exchanges may finish around it; none can acknowledge its head. |
| An exactly-once head rejected or awaiting a reply | It stays in the outbox. On reconnect the same receiver gets the same id and sequence, with the declared predecessor computed again. The inbox accepts against its high-water mark or acknowledges the duplicate. A sender's cancellation never counts a failed handling attempt, marks an inbox row failed or unblocks the queue. |
| Best-effort tevents | One `BestEffortDeliveryStream` sends one dequeued tevent at a time and awaits its reply. Across a broken connection to the same receiver instance, the next best-effort dispatch from that client instance waits for previously admitted best-effort work to finish. |
| Typermedia and discovery | Independent calls can run and finish concurrently. A caller needing an order awaits the first call before making the second. An explicitly rejected post can be sent to a successor; an unknown one can't be replayed on the strength of its exchange id. |

The ordering authority for durable delivery is the outbox and the inbox, so a larger window can't start the next
durable delivery while the sender awaits its current acknowledgement.

## Finding a named pipe

A server publishes its address only after creating its listening pipe, and a client checks a fresh GUID address before it
waits for a connection.

- **On Windows** a missing named pipe fails at once. Enumerating the local named-pipe directory by the exact instance name
  also sees a busy pipe, and opens no connection. The client waits to connect when the instance is present.
- **On Unix** .NET uses a filesystem socket: a relative pipe name resolves in the temporary directory with the
  `CoreFxPipe_` prefix. A missing socket path proves that no server is at the address now. A socket file can survive a
  crashed process, so its presence alone proves nothing: a present path gets the normal bounded connect, and a failure
  during connect or handshake proves that no request was sent.

## When to change the wire version

An addition that older peers can ignore keeps the wire version. A peer advertises an optional capability through
discovery; its absence means the capability is unavailable, and a caller sends the new requests only to a peer that has
advertised it. Existing requests and results must work in both directions. A change to the meaning or framing of an
existing exchange that an older peer can't interpret raises the wire version, on every transport together.
[Subscription notifications](DONE/best-effort-delivery-signals.md) follow this rule.

## How peers report protocol version mismatches

Every later version must keep reporting a mismatch the way below. A version that changed it couldn't be told from a peer
that isn't there by the versions before it.

- **A client that finds an endpoint speaking another version** fails the exchange at once, with a
  `ProtocolVersionMismatchException`, and doesn't replace its connection (`ClientConnection.CanReconnect`). The caller gets
  a `TessageNotExecutedException` with that as its cause: nothing was executed. The message names both versions and says
  which process to upgrade, the one that speaks the older version.
- **Named pipes: the name.** A pipe is named `Compze.v<version>.` and then what makes its name unique. A client reads the
  version from the name and doesn't connect to a pipe of another version (`NamedPipeAddress.FindServerProtocolVersion`).
  The first version named its pipes `Compze.` and 32 hexadecimal digits, which is read as version 1.
- **A framed connection, over TCP or a pipe: the preface.** A client says its preface first. An endpoint responds with its
  own, also to a client whose version it doesn't speak (`ExchangeFraming.RejectIncompatibleClientAsync`), and the client
  reads the endpoint's version from that response (`ExchangeFraming.ReadPeerProtocolVersionAsync`).
  - The endpoint reads while it responds, and until the client closes the connection, for two seconds at most. A client
    says all its first words before it reads, and the endpoint doesn't know how many they are in another version. An
    endpoint that responded first would wait for a client that waits for it; one that closed first would close with the
    client's words unread, which resets a TCP connection and can discard the response.
  - The endpoint logs a warning that names both versions, the address it listens at, and which process to upgrade.
- **An endpoint that discovers such a peer** in its registry passes it over, logging the failure as a warning at each
  reconciliation pass, with the versions. The router tracks each such address for as long as the registry lists it
  (`TessagingRouter.ProtocolIncompatibleEndpoints`). A call that waited the full handler-availability timeout for a
  typermedia handler and found none names them in its `NoHandlerForTypermediaTypeException`, with both versions and which
  process to upgrade.
- **Not covered:** a version 2 endpoint closes a TCP connection without a word. No version 2 TCP transport was released.
