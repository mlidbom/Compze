# Fatal failures stop the endpoint

## Why

Magnus, 2026-11-28, on an endpoint that logged a warning and kept running after failing to record a peer's advertisement: "The
endpoint MUST shut down immediately upon this exception. To stay running is a blatant violation on our code standards."
He chose (topic 2 of the unmappable-advertised-types helper) that a fatal failure stops the endpoint, and that the
application owns the process.

Before this effort, no endpoint ever stopped itself:

- `TessagingRouter.ReconcileConnectionsAsync` caught every exception from connecting to a peer as topology churn, logged a
  warning and retried on the next pass. That included `ConnectAsync`'s own assertion that no other process runs under this
  endpoint's `EndpointId`, and the failure to record an advertisement from a peer that lists a type this endpoint can't map.
- `EndpointProcessLockSessionLostException`, whose message said "Shut this process down", was only collected and logged,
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
- **A fatal failure** is an error from which Compze's own machinery cannot recover: a loop or a background task that ends on
  an exception nothing in it expects, a reconciliation pass that fails for a reason other than a peer that can't be reached,
  the process lock lost under its holder. These go to `FatalFailures`, and stop the endpoint.

### What stopping on a fatal failure does

The endpoint stops at once, as `StopAsync` with a token already cancelled does:

1. Retracts its address, so its peers stop routing to it.
2. Stops sending: the router's reconcile loop and every delivery stream end.
3. Stops listening: nothing new arrives.
4. Stops handling without draining: the inbox dispatches nothing more, and the running handling attempts are cancelled through
   the token passed to their handlers, and roll back. What the inbox has received and not handled stays in its storage
   for the endpoint's next start.
5. Stops the administration tevents and drains the observation queues, as every stop does: the observation dispatcher
   discards no observation, so a drain left to the container's disposal could no longer give the observers their scopes.
6. Leaves its process lock to be released once the endpoint is disposed, after its container, so the endpoint's next
   process claims it once nothing of this one holds anything; a process that ends releases it too.

The application learns of it through `IEndpoint.Stopped`, a task that completes when the endpoint has stopped and faults
when a fatal failure stopped it. `StopAsync` throws it too; disposal doesn't throw it again. `EndpointHost` stops its other
endpoints when one of them stops on a fatal failure, and its own `Stopped` faults the same way. What happens to the process
is the application's decision.

Starting, stopping and the fatal stop pass through one gate, so a fatal failure reported while the endpoint starts or stops
waits for that to finish rather than racing it. The fatal stop interrupts a start under way first, as every stop does, and
the start throws once the endpoint has stopped: an exception that says a fatal failure of the endpoint ended its start, and
names the endpoint, whose inner exception is what `Stopped` faults with. Not the interruption's `OperationCanceledException`,
which the start's caller would read as its own cancellation, though nothing it did ended the start.

### What is retried, and what is fatal

Only what is observed to be churn is retried: the peer could not be reached, or the peer responded with a failure of its
own. Each transport client throws a `PeerUnreachableException` when an exchange fails on the wire, so that the router and
the delivery streams can distinguish a peer that is gone from a failure of their own. Every other exception is fatal.

## The walk through exactly-once in-order

A fatal stop is never worse than a crash of the process, which exactly-once in-order already survives:

- **The sending side:** undelivered outbox rows are durable and wait for the endpoint's next process, which loads them in
  delivery-stream order. A post in flight at the stop either reached the receiver, which deduplicates its re-send, or
  didn't, and is re-sent. `ITessageStorage.MarkAsReceivedAsync` not having run means only a re-send.
- **The receiving side:** a registered tessage is durable. A handling attempt running at the stop is cancelled and rolls back, its
  work and its success together. It, and what was queued behind it, are loaded again on the next start, in their order:
  the inbox's own cancellable stop, which a stop with a cancelled token already used before this effort.
- **The process lock** is released only once the inbox handles nothing more (`IInbox.DrainAndStopHandlingAsync` returns
  then) and no longer admits the tommands the endpoint sends itself (`CloseSelfSendAdmissionAsync`), as in
  every stop.
- **The best-effort tier** loses what its in-memory queues held, as in a crash, which is already that tier's loss surface.
- **Known peers:** recording an advertisement is its own act, so a stop in the middle of one is a crash in the middle of one.

## Increments

1. **Done:** the fatal path: `FatalFailures`, the endpoint's fatal stop and `IEndpoint.Stopped`. The task runner's loops
   and tasks, the reconcile loop and the lost process lock report to it. So an exception escaping a handling execution
   or the inbox's dispatch loop is fatal too, which stalled the inbox's ordered queue before.
2. **Done:** `PeerUnreachableException` in both transport clients, and the narrowed catches: connecting in the reconcile
   pass, both delivery streams and the best-effort probe. A failure to record a delivery, or its failure, is fatal. The
   named-thread loops end quietly only on their own stop.
3. **Done:** `EndpointHost` stops its other endpoints, and `IEndpointHost.Stopped`.
4. **Done:** the receiving side. A failure to register an arriving exactly-once tessage is fatal: see below.
5. **Done:** the transport listeners. The TCP listener's accept loop and each named-pipe listening instance's loop are tasks
   of the task runner, so a failure that ends one, other than the stop, is fatal. Before, the loop ended quietly: an
   endpoint over TCP accepted nothing more, and one over named pipes had a listening instance fewer, until the stop threw
   the failure. Magnus chose it on topic `3168a450d8ab416a82ff587b431724a5`, 2026-12-05.

## The receiving side: a failure to register an arriving tessage is fatal

`Inbox.IncomingTessageRegistration` saves an arriving exactly-once tessage, then queues it for the observers and takes
it into the handling order. Whatever fails there is a `TessageRegistrationFailedException`, reported to `FatalFailures`:

- **Saving fails,** as when the database fails. The save is one transaction: the admission high-water mark advances
  with the tessage's row, so a failure leaves the tessage either registered or not, never half. If its commit can't be
  distinguished from the failure, the restart reads which.
- **Anything fails after the save,** such as queuing a decoded tevent for the observers. Before this, the saved tessage
  was missing from the handling order; the inbox acknowledged the sender's retry, and the next tessage was handled
  first, the saved one only at the next start.

Once a registration has failed, the inbox rejects every arriving tessage
(`TessageRejectedAfterFailedRegistrationException`, reported as a rejection before execution). That holds the order by
construction, not by how fast the stop is: the sender's retry of the failed tessage can't receive an "already have it" response and
advance the stream. The next start's recovery scan takes a saved tessage into its place before the transport serves anything new,
and the sender, which retained the tessage at the head of its stream, delivers it again and receives the inbox's acknowledgement.

### No transient carve-out

compze-owner-rep agreed on 2026-12-03 that every failure to register is fatal, and that a transient failure is
retried only once a fatal stop shows it on this path, identified by error code. The evidence:

- **A database outage is already fatal on the server engines:** the session holding the endpoint's process lock dies,
  and `EndpointProcessLockSessionLostException` stops the endpoint. A carve-out would only put that stop off.
- **The sender's own storage failures are fatal, with no carve-out:** the predecessor read, `MarkAsReceivedAsync` and
  `RecordDeliveryFailureAsync` in `ExactlyOnceDeliveryStream.TrySend`.
- **The registration can't deadlock, by construction:** one ReadCommitted transaction, a conditional update of the
  sender's own admissions row, then an insert under a fresh key. A pair's stream has one attempt in flight at a time,
  and handling transactions lock only rows that exist.
- **None observed:** PostgreSQL logs every deadlock and serialization failure. The server logs of 87 PgSql CI test
  jobs, across the 39 CI runs before 2026-12-03 that ran the tests, have neither.

## Why the sender retries a failure reported by a peer

The swallowed-exceptions review (`dev_docs/swallowed-exceptions-review.md` on its branch) would retry, among peer
responses, only the expected rejection `TessageRejectedAwaitingPredecessorException`. The sender here retries every
failure the peer reports (`TessageDispatchingFailedException`): it is the peer's failure, not the sender's, and a
sender that stopped on it would let one receiver's bug stop every endpoint that sends to it. What the receiver can't
receive is the receiver's to handle, and fatal there: see the receiving side, above.

## Deserializing an arriving tevent

A best-effort subscriber prepares the tevent for dispatch and queues it for observers before executing the handlers.
A failure during preparation goes to `FatalFailures`. A failure in a handler still goes to `IBackgroundExceptionReporter`.

For an exactly-once tevent with matching observers, the inbox decodes it inside the admission transaction, only when
the high-water mark identifies a new tessage. Failure rolls back the row and the high-water mark together and stops
the endpoint. The sender retains the tevent at the head of its stream. Redelivery after repair gives the observers and
the handlers their first delivery. Duplicate and out-of-order deliveries need no deserialization.

## Recording a failed handling attempt or marking the tessage failed

A failed handler has already rolled back its unit of work. Recording that attempt, or marking the tessage failed once its
retries run out, uses another transaction. An exception from that write goes to the task runner's fatal path.
Dispatch stops before the execution relinquishes its place. The join at stop therefore sees the cause and no tessage
behind an `Ordered` head can start while its write is in doubt.

The next start's recovery scan waits for outstanding writers and reads the committed rows in admission order.

| Outcome of the previous write | What the next start does |
| --- | --- |
| The write recording the failed handling attempt rolled back | Handles the head with its earlier retry history, ahead of the following tessage. |
| The write recording the failed handling attempt committed but its acknowledgement was lost | Handles the head with the recorded attempt and failing duration. |
| The terminal mark rolled back | Handles the head first, retaining its already recorded failed handling attempt. |
| The terminal mark committed but its acknowledgement was lost | Leaves the head marked failed, republishes that mark to administration observers and continues with the next tessage. An explicit administrative retry takes its place at the tail. |

The storage specifications hold a writer's transaction open across the scan. Recovery waits for writers before choosing the backlog, so its retry history is current. The handling claim
also waits for a row lock taken after the scan. A write whose command reached the database late can still roll back,
leaving the head unhandled and first in the queue.
The original endpoint makes no attempt to infer commit or rollback from an exception.

## Open

- The swallowed-exceptions review's T11 and T12 are fixed: a failure that ends serving a connection is fatal, unless the
  connection itself ended (`ConnectionErrors.IsDisconnect`), and a typermedia tommand's handler is run again only after a deadlock.
- A container with the LocalTessagingEngine alone stops its engine on a fatal failure too, since the engine and the
  endpoint share one lifecycle: see [one lifecycle for the engine](../DONE/one-lifecycle-for-the-engine.md).
