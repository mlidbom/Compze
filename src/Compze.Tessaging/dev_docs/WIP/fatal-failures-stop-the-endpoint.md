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

1. The fatal path: `FatalFailures`, the endpoint's fatal stop and `IEndpoint.Stopped`. The task runner's loops and tasks,
   the reconcile loop and the lost process lock report to it.
2. `PeerUnreachableException` in both transport clients, and the narrowed catches: connecting in the reconcile pass, and
   both delivery streams.
3. `EndpointHost` stops its other endpoints, and `IEndpointHost.Stopped`.

## Open

- A container with the LocalTessagingEngine alone has no lifecycle to stop: a fatal failure there is logged and collected.
- The review of all of Compze for swallowed exceptions (the helper swallowed-exceptions-review, started 2026-11-28 by
  compze-agent-rep at Magnus's request) will find more places that should report to the fatal path.
