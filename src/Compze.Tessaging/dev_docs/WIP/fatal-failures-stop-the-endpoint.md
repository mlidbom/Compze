# Fatal failures stop the endpoint

## Why

Magnus, 2026-11-28, on an endpoint that logged a warning and kept running after failing to remember a peer: "The
endpoint MUST shut down immediately upon this exception. To stay running is a blatant violation on our code standards."
He chose (topic 2 of the unmappable-advertised-types helper) that a fatal failure stops the endpoint, and that the
application owns the process.

Before this effort, no endpoint ever stopped itself:

- `TessagingRouter.ReconcileConnectionsAsync` caught every exception from connecting to a peer as topology churn, logged a
  warning and retried on the next pass. That included `ConnectAsync`'s own assertion that no other process runs under this
  endpoint's `EndpointId`, and the failure to remember a peer whose advertisement names a type this endpoint can't map.
- `EndpointProcessLockSessionLostException`, whose message says "Shut this process down", was only collected and logged,
  while the endpoint went on handling exactly-once tessages.
- A dispatch loop, a delivery loop or a background task that died of an unexpected exception was collected and logged by
  `BackgroundExceptionReporter` and thrown only when the endpoint was disposed, while the rest of the endpoint ran on
  without it.
- The delivery streams treated every exception as a failed delivery and retried it, so a bug retried forever.

## The design

### Two kinds of background failure

- **A handler's or an observer's failure** is the application's code failing, with its own policy: the inbox retries an
  exactly-once handler, and a best-effort handler's or an observer's failure is reported and the next tevent goes on. These
  stay with `IBackgroundExceptionReporter`: logged, and thrown when the endpoint is disposed.
- **A fatal failure** is Compze's own machinery meeting what it can't go on from: a loop or a background task that ends on
  an exception nothing in it expects, a reconciliation pass that fails for a reason other than a peer that can't be reached,
  the process lock lost under its holder. These go to `FatalFailures`, and stop the endpoint.

### What stopping on a fatal failure does

The endpoint stops at once, as `StopAsync` with a token already cancelled does:

1. Retracts its address, so its peers stop routing to it.
2. Stops sending: the router's reconcile loop and every delivery stream end.
3. Stops listening: nothing new arrives.
4. Stops handling without draining: the inbox dispatches nothing more, and the tries still running are cancelled, through
   the token their handlers were handed, and roll back. What the inbox has received and not handled stays in its storage
   for the endpoint's next start.
5. Stops the administration tevents and drains the observation queues, as every stop does: the observation dispatcher
   discards no observation, so a drain left to the container's disposal could no longer give the observers their scopes.
6. Releases its process lock, so the endpoint's next process can claim it.

The application learns of it through `IEndpoint.Stopped`, a task that completes when the endpoint has stopped and faults
when a fatal failure stopped it. `StopAsync` and `DisposeAsync` throw it too. `EndpointHost` stops its other endpoints when
one of them stops on a fatal failure, and its own `Stopped` faults the same way. What happens to the process is the
application's decision.

Starting, stopping and the fatal stop pass through one gate, so a fatal failure reported while the endpoint starts or stops
waits for that to finish rather than racing it.

### What is retried, and what is fatal

Only what is observed to be churn is retried: the peer could not be reached, or the peer answered with a failure of its
own. Each transport client throws a `PeerUnreachableException` when an exchange fails on the wire, so that the router and
the delivery streams can tell a peer that is gone from a failure of their own. Every other exception is fatal.

## The walk through exactly-once in-order

A fatal stop is never worse than a crash of the process, which exactly-once in-order already survives:

- **The sending side:** undelivered outbox rows are durable and wait for the endpoint's next process, which loads them in
  delivery-stream order. A post in flight at the stop either reached the receiver, which deduplicates its re-send, or
  didn't, and is re-sent. `MarkAsReceived` not having run means only a re-send.
- **The receiving side:** a registered tessage is durable. A try running at the stop is cancelled and rolls back, its
  work and its success together. It, and what was queued behind it, are loaded again on the next start, in their order:
  the inbox's own cancellable stop, which a stop with a cancelled token already used before this effort.
- **The process lock** is released only once the inbox handles nothing more (`IInbox.DrainAndStopHandlingAsync` returns
  then) and no longer admits the tommands the endpoint sends itself (`StopAdmittingTessagesSentToItselfAsync`), as in
  every stop.
- **The best-effort tier** loses what its in-memory queues held, as in a crash, which is already that tier's loss surface.
- **Peer memory:** recording an advertisement is its own act, so a stop in the middle of one is a crash in the middle of one.

## Increments

1. **Done:** the fatal path: `FatalFailures`, the endpoint's fatal stop and `IEndpoint.Stopped`. The task runner's loops
   and tasks, the reconcile loop and the lost process lock report to it. So an exception escaping a handling execution
   or the inbox's dispatch loop is fatal too, which stalled the inbox's in-order line before.
2. **Done:** `PeerUnreachableException` in both transport clients, and the narrowed catches: connecting in the reconcile
   pass, both delivery streams and the best-effort probe. A failure to record a delivery, or its failure, is fatal. The
   named-thread loops end quietly only on their own stop.
3. **Done:** `EndpointHost` stops its other endpoints, and `IEndpointHost.Stopped`.
4. **Done:** the receiving side. A failure to register an arriving exactly-once tessage is fatal: see below.

## The receiving side: a failure to register an arriving tessage is fatal

`Inbox.RegistrationOfArrivingTessages` saves an arriving exactly-once tessage, then queues it for the observers and takes
it into the handling order. Whatever fails there is a `TessageRegistrationFailedException`, reported to `FatalFailures`:

- **Saving fails,** as when the database fails. The save is one transaction: the admission high-water mark advances
  with the tessage's row, so a failure leaves the tessage either registered or not, never half. If its commit can't be
  told from the failure, the restart reads which.
- **Anything fails after the save,** such as deserializing a tevent for the observers. Before this, the saved tessage
  was missing from the handling order; the sender's retry was told the inbox had it, and the next tessage was handled
  first, the saved one only at the next start.

Once a registration has failed, the inbox refuses every arriving tessage
(`TessageRefusedAfterAFailedRegistrationException`, answered as a refusal before execution). That holds the order by
construction, not by how fast the stop is: the sender's retry of the failed tessage can't be told "already have it" and
move on. The next start's recovery scan takes a saved tessage into its place before the transport serves anything new,
and the sender, which kept the tessage at the head of its stream, delivers it again and is told the inbox has it.

### No transient carve-out

compze-owner-rep agreed on 2026-12-03 that every failure to register is fatal, and that a transient failure is
retried only once a fatal stop shows it on this path, identified by error code. The evidence:

- **A database outage is already fatal on the server engines:** the session holding the endpoint's process lock dies,
  and `EndpointProcessLockSessionLostException` stops the endpoint. A carve-out would only put that stop off.
- **The sender's own storage failures are fatal, with no carve-out:** the predecessor read, `MarkAsReceivedAsync` and
  `RecordDeliveryFailureAsync` in `ExactlyOnceDeliveryStream.TrySend`.
- **The registration can't deadlock, by construction:** one ReadCommitted transaction, a conditional update of the
  sender's own admissions row, then an insert under a fresh key. A pair's stream has one attempt in flight at a time,
  and handling transactions lock only rows that exist. On SQLite, BEGIN IMMEDIATE and `SqliteWriteGate` take the write
  lock first, and a busy wait at BEGIN is retried already.
- **None observed:** PostgreSQL logs every deadlock and serialization failure. The server logs of 87 PgSql CI test
  jobs, across the 39 CI runs before 2026-12-03 that ran the tests, have neither.

## Why a failure the peer answers with is retried, not fatal

The swallowed-exceptions review (`dev_docs/swallowed-exceptions-review.md` on its branch) would retry, of what a peer
answers, only the designed refusal `TessageRefusedAwaitingItsPredecessorException`. The sender here retries every
failure the peer answers with (`TessageDispatchingFailedException`): it is the peer's failure, not the sender's, and a
sender that stopped on it would let one receiver's bug stop every endpoint that sends to it. What the receiver can't
receive is the receiver's to handle, and fatal there: see the receiving side, above.

## Open

- **The receiving side, whether a body this endpoint can't deserialize stops it:** topic
  5b08a3db47664fc989b38bc3fddbd2f4 asks Magnus for best-effort tevents (T7). Its answer decides too whether the inbox
  deserializes an exactly-once tevent for its observers before saving it, where a failure stops the endpoint before
  anything is saved, as a tevent of a type the receiver doesn't map does since 2026-12-01 (`ReceivedTessageTypes`; see
  [advertised types an endpoint doesn't map](../advertised-types-an-endpoint-does-not-map.md)).
- **From the review, still to do:** T7 (a best-effort tevent whose body can't be deserialized is reported and lost), T10
  (the inbox retries a failing record or mark forever), T11 (the named-pipe server loses a failed conversation's
  exception and catches every `IOException`), T12 (typermedia handlers rerun five times at once), and logging failed
  best-effort probes above Debug (T6).
- A container with the LocalTessagingEngine alone has no lifecycle to stop: a fatal failure there is logged and collected.
