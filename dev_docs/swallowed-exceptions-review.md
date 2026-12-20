# Review: improper swallowing of exceptions in Compze

2026-11-28, on Magnus's request (topic 2 of the session unmappable-advertised-types), measured against
`.claude-shared/rules/universal/code-standards/051-defensive-coding.md`. Scope: every project under `src/`, and the test
infrastructure that consumers use. Research only: no production code was changed.

## Status, 2026-12-03

The fatal path was built on the branch unmappable-advertised-types, which is merged into main. Its design and what
remains are in `src/Compze.Tessaging/dev_docs/WIP/fatal-failures-stop-the-endpoint.md`. What follows is from that
document and from what its aigent told me; I haven't read its code. On 2026-12-02 I checked on main that T7, T11, H1 and
I1 are still as this report describes them.

- **Fixed there:** T1, T2, T3, T4, T5 and T6 (except the probe's log level), T8, T9, and T13 for the delivery loops.
  Only `PeerUnreachableException` and failures the peer reports are retried. `BackgroundExceptionReporterRegistrar.BackgroundExceptionReporterCore` collects
  only handler and observer failures, and everything else goes to `FatalFailures`, which stops the endpoint.
- **One deliberate difference from T5:** the sender retries every failure the peer reports, not only
  `TessageRejectedAwaitingPredecessorException`. Otherwise one receiver's bug would stop every endpoint that sends to
  it. I agree: the bug is the receiver's, so the receiver is what should stop. Since 2026-12-01 a receiver stops on a
  tevent of a type it doesn't map (`ReceivedTessageTypes`).
- **T5's receiving side fixed on `receiver-that-cannot-store-stops`, 2026-12-03.** Every failure to register an
  arriving exactly-once tessage is fatal (`TessageRegistrationFailedException`), with no transient carve-out until a
  fatal stop shows one on this path, by error code. The evidence for that is in the WIP document on fatal failures. A
  failure after the save, which let the next tessage be handled first, is fatal too. Once a registration has failed,
  the inbox rejects every arriving tessage until the endpoint has stopped, which holds the order by construction.
- **Fixed on `tessaging-remaining-fatal-failures`:** failed best-effort probes log at Warning (T6). A subscriber
  stops when it cannot deserialize a best-effort tevent (T7). For an exactly-once observer, deserialization happens
  before admission commits so redelivery can reach it. A failure writing a failed handling attempt or terminal mark stops dispatch
  before the head leaves its place (T10). Recovery waits for the write and uses its committed state. The inbox
  dispatch loop treats cancellation and disposal as shutdown only while its stopping token is cancelled (T13).
- **Still open in Tessaging:** T11, T12, T13 for the named-pipe server, and the
  `LocalTessagingEngine` alone, which has no lifecycle to stop.
- **H1 and H2 fixed on `interprocess-state-survives-bad-reads`.** A failed decode reports its file and original error
  and preserves the committed bytes. An interrupted writer leaves a complete value. Registry formats have separate
  files. A damaged current-format registry stops the affected endpoint and gives the repair procedure. DbPool fails
  before reserving or resetting a database, and its v4 pools use separate databases from older pools.
  `Delete()` takes the shared mutex and surfaces a failure to delete.
- **H3 already fixed on main**, in `01ea26cce`. The cancellation filter covers the initial membership read and the wait.
- **I1 fixed on `interner-never-strands-data`, 2026-12-03.** Loading the interner skips a stored spelling only if
  `ITypeMap.TryGetId` returns false. A malformed spelling, assertion or assembly-load failure stops the caller before
  it can mint a second id. A present type with a missing dependency also reports its loader failure. The specification
  retries the failed interning operation after repair and reads the original id through a fresh interner.
  The router already uses `TryGetId` when resolving advertised types.
- **Overlapping deployments using different spellings**, found while verifying I1, are fixed on the same branch.
  A type-filtered read can find an id written since startup under another spelling. Before minting, the writer
  checks every persisted spelling on its locked connection and links the current spelling to the existing id.
  Topic `c2139d40abdb43e2a8366bb8f822e43b` records the public persistence contract change.
- **Untouched, outside Tessaging:** D1, D2, E1, and X1 to X3.

## Status, 2026-12-09

The branch catches-and-retries-that-hide-bugs took the six findings still open on main on 2026-12-08:

- **T11, what remained:** the listener loops were already fatal (601ff0e43). Each connection is now served by a task of the
  endpoint's task runner, so a failure that ends serving it is fatal. An `IOException` ends a conversation quietly only when
  `ConnectionErrors.IsDisconnect` recognizes its error code. The codes come from an instrument on the catches over the Tessaging
  specifications on both transports, and from what the operating systems document for a dead connection. The server's
  `OperationCanceledException` catch (T13) stays unfiltered: the instrument saw a pipe read cancelled by the server closing
  the connection itself, without the stop's token.
- **T12:** a typermedia tommand's handler is run again only when the domain database chose its unit of work as a deadlock's
  victim, by the database's own error code.
- **E1:** migrations are run again only after a deadlock, by the same per-engine classification.
- **X1:** the extractor checks the running test method for its `[PCT]` attribute instead of catching.
- **X3:** fixed in Compze.Utilities, where Compze.Threading.Testing moved: every failed actor's exception is thrown.
- **The LocalTessagingEngine alone:** a design is proposed on topic 75a97c7ab84e4c1a8f71ec067c4f88c6.

## Headline

- **Four findings can leave an endpoint running broken indefinitely, or break exactly-once:** the lost process lock
  (T1), a half-started connection that no reconciliation pass ever retries (T2), the reconciliation catch itself (T3),
  and an inbox whose ordered queue stops for good after one unexpected exception (T4). T2 and T4 are new; T1 and T3 were
  already known.
- **Most of the improper catches share three structural causes.** Fixing those makes the narrow catches possible
  (see [The three structural causes](#the-three-structural-causes)):
  1. The sender can't distinguish "the peer answered with a failure" from "the peer couldn't be reached": both arrive as
     `TessageDispatchingFailedException`.
  2. `ITypeMap` has no lookup by string that indicates "no mapping" without throwing, so its callers catch wide.
  3. `BackgroundExceptionReporterRegistrar.BackgroundExceptionReporterCore` holds two different things: application code that failed in one unit of a batch
     whose other units go on, and Compze's own machinery failing. The first needs a public hook. The second needs the
     fatal path.
- **Outside Tessaging, the code is mostly sound.** The memory image state store's `Environment.FailFast` on a failed
  commit, and its rejection of commits once its lock is lost, are the model for what Tessaging should do. The two findings
  of real weight outside Tessaging are the interprocess object's wipe-on-any-exception (H1) and the type id interner's
  wide filter (I1).

**Terms used here:**

- **The fatal path:** what unmappable-advertised-types is building. A fatal failure stops the endpoint at once, without
  draining, and surfaces through a public faulting task on `IEndpoint`. `StopAsync` and `DisposeAsync` rethrow it, and
  `EndpointHost` stops its other endpoints. "Once the fatal path exists" below means this.
- **Churn:** the router's own term ("topology churn"): a peer that crashed, or isn't reachable yet. It is the one
  failure that a reconciliation pass or a delivery retry is meant to wait out.
- **Severity:**
  - **Critical:** can duplicate or lose exactly-once work, or leaves an endpoint running broken until it's restarted.
  - **High:** loses deliveries or hides a bug for good, with only a log line to show for it.
  - **Medium:** hides or misattributes a bug, or lets a degraded state go on.
  - **Low:** delays a failure, loses diagnostics, or affects tests only.

## Compze.Tessaging

### T1. The lost endpoint process lock is only logged: two processes can run one endpoint (Critical, already known)

- **Where:** `_private/EndpointCatalog/EndpointProcessLock.cs:114` (`EndpointProcessLock.ReportLockLoss`) into
  `_private/SystemBX/ThreadingBX/BackgroundExceptionReporter.cs:20`.
- **What it swallows:** `EndpointProcessLockSessionLostException`. `DatabaseProcessLockSession` converts any keepalive
  failure into "lock lost", which is right. `BackgroundExceptionReporterRegistrar.BackgroundExceptionReporterCore` then only logs the exception and collects it
  until the endpoint is disposed.
- **What it hides:** the database server sees the session die and releases the lock. A second process (a restart
  someone triggered, or a deployment) takes it and starts the endpoint, while this process goes on running it. Both
  then handle the same inbox and deliver the same outbox. Exactly-once and in-order delivery are both broken.
- **Kind:** improper. The exception's own message said, before the fatal stop, "Shut this process down".
- **What should happen:** once the fatal path exists, losing the lock is fatal, at once and without draining, since
  draining writes to the domain database the lock no longer guards. The message's "or restore connectivity" should
  go: restoring connectivity doesn't give the lock back.
- **What already does it right:** the memory image state store (`TaggregateTableStorage.OnTablesLockLost`
  and `TaggregateTableStorage.AssertTablesLockHeld`) rejects all commits once its lock is lost.

### T2. A connection whose delivery fails to start stays registered, half started, and no pass retries it (Critical, new)

- **Where:** `_private/Routing/TessagingRouter.cs:243`. `connection.StartDelivery()` runs inside the monitor block of
  `ConnectAsync`, after `_connections.Add`, `RegisterRoutes` and, on the replace path, `existingConnection.Dispose()`.
  Its exception goes to the catch at `TessagingRouter.cs:160`, which logs "will retry on the next reconciliation pass".
- **What it swallows:** anything `StartDelivery` throws. For example:
  - `ExactlyOnceDeliveryStream.LoadUndeliveredTessages` (`TessagingConnection.ExactlyOnceDeliveryStream.cs:88-97`)
    failing to deserialize an undelivered outbox tessage, whose type was removed or renamed, or whose serialized form
    changed;
  - the backlog query failing on a momentary database error.
- **What it hides:** the next pass computes `connectedAddresses` from `_connections`, finds the peer's address there,
  and never connects to it again. The warning's promise of a retry is false. Even a transient database error at that
  moment therefore becomes permanent, for the life of the process:
  - **No send loops ever run:** the exactly-once stream threw before `_bestEffortStream.Start()`.
  - **Exactly-once tessages pile up:** the outbox's commit hooks find the connection, and enqueue onto a stream nobody
    drains. They stay undelivered in the outbox until a restart.
  - **Best-effort tevents for the peer are never drained:** its peer queue was never attached.
  - **Stopping the endpoint later throws a `NullReferenceException`:** `TessagingConnection.RequestDeliveryStop` sees
    `_deliveryRunning == true` and calls `BestEffortDeliveryStream.DetachFromPeerQueue`, whose `_peerQueue` was never set.
- **Kind:** improper. The swallowing catch is T3's. What makes this one critical is that the state left behind defeats
  that catch's own retry.
- **What should happen:**
  - Once the fatal path exists, a failure to start delivery is fatal: a backlog the endpoint can't load is a bug, or a
    database it can't read. A transient database failure there, if it is ever observed, is retried by the connect as
    a whole, not by leaving the connection registered.
  - Until then, the connection would have to be removed and disposed when `StartDelivery` throws, as `ConnectAsync`
    already does when recording the advertisement fails.

### T3. The reconciliation pass treats every connect failure as churn (Critical, already known)

- **Where:**
  - `_private/Routing/TessagingRouter.cs:160`: the per-address catch, which logs a Warning and goes on.
  - `TessagingRouter.cs:121`: the per-pass catch, which reports to `BackgroundExceptionReporterRegistrar.BackgroundExceptionReporterCore` and goes on.
- **What it swallows:**
  - an advertised type that can't be mapped (the case that started this review);
  - the `State.Assert` at `TessagingRouter.cs:197`, that no other process runs under this endpoint's `EndpointId`,
    which its own comment says "must fail loud";
  - a failure of `RecordAdvertisementAsync`;
  - every bug in `InitAsync`, `RegisterRoutes` and `RebuildRoutes`;
  - and T2.
- **What it hides:** the endpoint keeps running and never delivers to that peer, with a Warning every pass. For the
  identity assertion, two processes run as one endpoint (T1's consequence, reached another way).
- **Also:** `AwaitPossibleMembershipChange` (`TessagingRouter.cs:113`) is outside the try. If it throws, as the
  registry's corruption handling does (H1), `ReconcileLoopAsync` ends. Its task is observed only by `StopDeliveryAsync`,
  so the endpoint runs on and never reconciles again.
- **Kind:** improper. Only churn is a non-bug, and the catch doesn't narrow to it.
- **What should happen:** what unmappable-advertised-types is building. Only failures observed to be churn are retried:
  the transport failing to reach the peer, such as connection refused, a pipe not found or a timeout. Everything else
  is fatal, and so is the loop's own death.

### T4. One unexpected exception in a tessage's handling stops the inbox's ordered queue for good (Critical, new)

- **Where:** `TessageBus/_private/Inbox/Inbox.HandlerExecutionEngine.Coordinator.HandlerExecutionTask.cs:89-103`.
  `ExecuteCoreAsync` runs through `ITaskRunner.Run`, and catches only `OperationCanceledException` when stopping.
  Anything else escapes to `TaskRunner.cs:53`, which logs it and reports it to `BackgroundExceptionReporterRegistrar.BackgroundExceptionReporterCore`.
- **What it swallows:** any exception the retry loop doesn't expect, such as:
  - a `State.Assert` in the coordinator (`Succeeded`, `OnHandlingAttemptFailed`, `MarkFailedExclusivelyAsync`);
  - a failure in `AdministrationTeventDispatcher.PublishTessageHandlingAttemptFailed`, which runs after the failed handling attempt was recorded,
    outside the try.
- **What it hides:** the task never reaches `CoordinatorState.CompleteExecution`, so it stays in the coordinator's `_executing` set
  (`Inbox.HandlerExecutionEngine.Coordinator.cs:391`). If it is ordered (`HandlingOrder.Ordered`,
  the default ordering), `_aTessageKeepingItsPlaceExecutes` stays true, and `TryGetDispatchableTessage` never
  dispatches another in-order tessage. The endpoint keeps receiving and storing tessages, and handles none of them in
  order, ever. At stop, the drain times out and logs "a handler is likely hung".
- **Same shape:** `RunDispatchLoop` (`Inbox.HandlerExecutionEngine..cs:76-87`). An exception other
  than `OperationCanceledException` ends the dispatch thread, `RunOnNamedThreadAsync` reports it, and the inbox
  dispatches nothing more.
- **Kind:** improper. A `TaskRunner` that reports and moves on is not a boundary for machinery whose state the failure
  has left inconsistent.
- **What should happen:** once the fatal path exists, any exception escaping a handling execution, or the dispatch
  loop, is fatal. Handler failures are already caught where they belong, in `RunTransactionalHandlingAttemptAsync` (see the list of justified
  catches); what escapes beyond that is Compze's own bug.

### T5. `ExactlyOnceDeliveryStream.TrySend` retries every exception forever (High, already known)

- **Where:** `_private/Routing/TessagingConnection.ExactlyOnceDeliveryStream.cs:156`.
- **What it swallows:** everything. That includes a receiver-side bug, such as a payload type the receiver can't map
  or an inbox SQL failure that isn't transient, and a serialization failure on this side.
- **What it hides:** delivery to that peer is head-of-line blocked for good. Every later tessage in the pair's delivery
  stream waits behind the one that can never go, with a Warning per attempt and a backoff that tops out at 64 seconds.
- **Kind:** improper.
- **What should happen:**
  - Retry only what is observed to be a non-bug:
    - the receiver's expected rejection, `TessageRejectedAwaitingPredecessorException` (`Inbox.cs:129`), which the
      next attempt heals by redeclaring the predecessor;
    - the transport failing to reach the peer.
  - Everything else is fatal, once the fatal path exists.
  - This needs the sender to see the difference, which it can't today: structural cause 1.

### T6. The best-effort stream drops a tessage for any failure, and logs failed probes at Debug (High, new)

- **Where:** `_private/Routing/TessagingConnection.BestEffortDeliveryStream.cs:107` (the send) and `:165` (the probe).
- **What it swallows:**
  - **The send:** a receiver that rejects the tevent because it is wrong, not unreachable: it can't map the payload
    type, or can't deserialize the body. The tevent is dropped with a Warning. The probe then succeeds at once, since
    the peer is up, and the next tevent of that type is dropped the same way. Every tevent of that type is lost, for
    the life of the process.
  - **The probe:** every exception, logged at Debug only. A peer whose endpoint-information query fails for a reason
    that isn't churn leaves the stream paused indefinitely. Its queue fills until overflow drops it, and nothing above
    Debug says why.
- **Kind:** improper. The best-effort tier is allowed to lose a tessage at a delivery failure. It isn't allowed to turn
  a bug into silent, permanent loss.
- **What should happen:** churn is handled as now. A failure that isn't churn is fatal, as in T5. Failed probes are
  logged at Warning, at least once per pause.

### T7. `BestEffortTeventDirectDispatcher` reports and loses a tevent whose body can't be deserialized (Medium, new)

- **Where:** `TessageBus/_private/TessageHandling/Dispatching/BestEffortTeventDirectDispatcher.cs:57`.
- **What it swallows:** the catch exists for handler failures, which is a proper boundary: the best-effort tier has
  nothing to retry from. But it also catches `Incoming.GetOrDeserializeTessage`, and the queuing for observers.
  A body this endpoint can't deserialize, as when a property changed incompatibly between the publisher's version and
  the subscriber's, is reported (logged) and lost, while the sender sees success. The payload type itself is resolved
  earlier, when the `TransportTessage.Incoming` is built, so an unmappable type id goes back to the sender (T6).
- **Kind:** a proper boundary for handlers, improper for the deserialization.
- **What should happen:** deserialize outside the try. A failure there is fatal, or, if Magnus prefers, reported to the
  sender as an error. The catch covers only handler execution.

### T8. `BackgroundExceptionReporterRegistrar.BackgroundExceptionReporterCore` only logs, and its exceptions are often never thrown (High, already known in part)

- **Where:** `_private/SystemBX/ThreadingBX/BackgroundExceptionReporter.cs`, `IBackgroundExceptionReporter.Extensions.cs`,
  and `Endpoints/Endpoint.cs:256`.
- **What it swallows:** everything reported to it is logged, and thrown as an `AggregateException` only by
  `Endpoint.DisposeAsync`. Even that is skipped:
  - **When stopping or disposing throws first:** `ThrowIfAnyExceptions` follows a `try/finally`, so when `StopAsync`
    or the container's disposal throws, it is never reached. A background failure that made the stop fail, such as a
    send loop that won't end, is then lost except from the log.
  - **With the `LocalTessagingEngine` alone:** nothing ever throws them (the `refactor:` comment at
    `BackgroundExceptionReporter.cs:22` says so).
- **Who reports to it, by kind:**
  - **Application code that failed in one unit of a batch whose other units go on:** an observer
    (`TeventObservationDispatcher.ObserverDispatchQueue.cs:141`), an administration tevent observer
    (`DroppingDispatchQueue.cs:79`), and a best-effort handler (`BestEffortTeventDirectDispatcher.cs:57`). These are
    proper boundaries. What they lack is a public way for the application to learn of the failure as it happens (the
    existing `refactor:` comment).
  - **Compze's own machinery failing:**
    - the lost process lock (T1);
    - the reconciliation pass (T3);
    - whatever escapes `ITaskRunner.Run` (T4, `FailureNotificationRepublisher`, the observation pumps' own
      failures);
    - the death of any `RunOnNamedThreadAsync` thread: the two delivery send loops and the inbox's dispatch thread
      (T4). When one of them dies, the endpoint keeps running with no delivery to that peer, or no handling;
    - `RunSwallowingAndReportingAnyExceptions` (T9).
- **Kind:** improper for the second kind.
- **What should happen:**
  - Split the two kinds:
    - **The first kind:** reported through a public hook, as the existing `refactor:` comment proposes, and prevented from
      stopping the endpoint.
    - **The second kind:** the fatal path. `ITaskRunner` and `RunOnNamedThreadAsync` should then report a failure as
      fatal by default. A caller that runs application code catches that code's failures itself, at its own
      boundary, as the observer queue already does.
  - `RunSwallowingAndReportingAnyExceptions` should go.
  - `RunOnNamedThreadAsync`'s filter (`TaskRunner.cs:82`) ends a thread quietly, at Info, on any
    `OperationCanceledException`, not just its own stop's. It should check the stop's token.

### T9. A failure to mark an exactly-once tessage received is swallowed (Medium, new)

- **Where:** `TessagingConnection.ExactlyOnceDeliveryStream.cs:151` (`MarkAsReceivedAsync`) and `:164`
  (`RecordDeliveryFailureAsync`), both through `RunSwallowingAndReportingAnyExceptions`.
- **What it swallows:** a delivered tessage whose mark fails is still counted as sent, and leaves the queue. Its outbox
  row stays undelivered, so it is delivered again at the next start, and the receiver deduplicates it. Correctness
  holds. But a mark that always fails, from a bug in the SQL or a schema problem, silently grows the outbox, and every
  restart delivers the whole history again. The failure to record a delivery failure is diagnostics only.
- **Kind:** improper (the mark); merely lossy (the diagnostics).
- **What should happen:** a failed mark is fatal once the fatal path exists, unless a transient database failure is
  observed there. Then that one, narrowly, is retried. The diagnostic recording can stay best-effort, but should log
  at Warning, not through the reporter.

### T10. The inbox retries a failing record or mark forever, as "the endpoint failing" (Medium, new)

- **Where:** `Inbox.HandlerExecutionEngine.Coordinator.HandlerExecutionTask.cs:183` (`TryRecordFailedHandlingAttemptAsync`) and `:259`
  (`TryMarkFailedAsync`).
- **What it swallows:** every exception from `RecordFailedHandlingAttemptAsync` and `MarkAsFailedAsync`, read as "the endpoint is
  failing". The tessage is retried after the endpoint's backoff, forever, with an Error each time. A database
  outage is a fair reading. A bug in that SQL is not: the tessage then loops forever, and so does the ordered queue
  behind it.
- **Kind:** improper. A retry that can't distinguish a bug from a transient failure.
- **What should happen:** retry only the database failures observed to be transient, filtered by error code, as
  `SqliteConnectionPool` does. Everything else is fatal.

### T11. `NamedPipeTransportServer` loses a failed conversation's exception, and catches every `IOException` (Medium, new)

- **Where:** `_private/Transport/NamedPipes/NamedPipeTransportServer.cs:105-112`, `:165-167` and `:83`.
- **What it swallows:**
  - **A failed conversation's exception:** a serve task that fails with anything but `OperationCanceledException`,
    `ObjectDisposedException` or `IOException`, such as a malformed frame or a response that can't be written, is
    removed from `_connectionsBeingServed` by its own continuation (`:111`). Nothing ever observes its exception:
    the client sees its pipe close, and the server logs nothing.
  - **Every `IOException`:** `catch(IOException) {}` (`:167`) is meant for a client that vanished. It takes every
    I/O failure.
  - **A listener loop's death:** a listener loop that fails while not stopping (`:83` filters only on stopping) ends,
    and only `StopAsync` observes it. If every loop ends, the endpoint stops accepting connections while it runs.
- **Kind:** improper.
- **What should happen:**
  - Log, or make fatal, a serve task's unexpected exception in the continuation.
  - Narrow the `IOException` catch by HResult to a broken pipe (`ERROR_BROKEN_PIPE`, `ERROR_NO_DATA`, `EPIPE`).
  - Make a listener loop's death fatal.

### T12. `TypermediaHandlerExecutor` reruns any failing handler five times at once (Low, new)

- **Where:** `Typermedia/_private/TypermediaHandlerExecutor.cs:73`.
- **What it does:** not swallowing: the last failure propagates. But every exception except `NoHandlerException` gets
  five immediate attempts, with no backoff, for an `IAtMostOnceTypermediaTommand`. A bug runs five times, and the
  handler's non-transactional side effects, such as an HTTP call or a file written, happen up to five times. The code
  carries its own `Todo:review` asking for this.
- **What should happen:** retry only the failures observed to be transient, such as a deadlock or a serialization
  failure filtered by error code. Everything else propagates on the first attempt.

### T13. Small ones in Tessaging (Low)

- **Unfiltered stop catches:** `catch(OperationCanceledException) {}` and `catch(ObjectDisposedException) {}` that don't
  check the stopping token. In both send loops (`TessagingConnection.ExactlyOnceDeliveryStream.cs:132-133`,
  `TessagingConnection.BestEffortDeliveryStream.cs:119-120`), the dispatch thread (`Inbox.HandlerExecutionEngine..cs:86`) and the named-pipe
  server (`:165-166`). They would end a loop quietly on an exception that isn't the stop's. Each should filter on its
  token, as `Inbox.FailureNotificationRepublisher.cs:69` does.

## Compze.Hosting and Compze.Threading.Interprocess

### H1. The interprocess object treats any deserialization exception as corruption, and wipes the shared state (High, new)

- **Where:** `Compze.Threading.Interprocess/ResourceAccess/IInterprocessObject.Implementation.cs:163`, with
  `CorruptionAction.ReplaceContentWithDefaultAndThrow`. Used by `Compze.Hosting/SameMachine/InterprocessEndpointRegistry.cs:33`
  and `Compze.DbPool/_private/DbPoolMachineWideState.cs:55`.
- **What it swallows:** not swallowing in itself, since it throws. But it reads any exception from `Deserialize` as
  corruption, and responds by replacing the file every process shares with a default. It throws a plain `Exception`.
- **What it hides, for the endpoint registry:**
  - **Every process loses its announcements:** the wipe erases the announcement of every endpoint on the machine,
    from every process.
  - **Nobody announces again:** an endpoint announces its address only at start (`Endpoint.cs:113`).
  - **Every endpoint disconnects, silently:** every other endpoint's next pass reads an empty membership, drops all
    its connections, and runs on, disconnected.
  - **The throwing process stops reconciling:** if the throw comes through `AwaitPossibleMembershipChange`, its
    reconcile loop ends (T3).
  - **What triggers it:** the registry's format carries no version and its name is the application's. So two
    application versions with different formats trigger it. So does a process killed mid-write while holding the
    mutex, because `AbandonedMutexException` is taken as acquired and the reader finds a half-written file.
- **What it hides, for the DbPool:** other test runs' reservations vanish, and databases can be reset under a running
  test. The name carries `FormatVersion`, which limits this to rarer cases.
- **Kind:** a wide catch that looks narrow (any exception is called corruption), with a destructive recovery.
- **What should happen:**
  - Throw without replacing. Who then rebuilds the shared state is a design question: for the registry, each endpoint
    announcing again when it finds itself missing would heal it.
  - Version the registry's format.
  - Give the thrown exception a type of its own.

### H2. `Delete` silently doesn't delete when another mapping holds the file (Low, new)

- **Where:** `Compze.Threading.Interprocess/ResourceAccess/_private/MemoryMappedBinaryFile.cs:49`, `catch(IOException) {}`.
- **What it swallows:** the public `IInterprocessObject.Delete` says "Deletes the backing file from disk, destroying the
  shared state", and `InterprocessEndpointRegistry.Delete` passes it on. When another process maps the file, on
  Windows, nothing is deleted and nothing says so.
- **What should happen:** throw, or name the method for what it does, such as a best-effort delete that returns
  whether it deleted.

### H3. `InterprocessEndpointRegistry.AwaitPossibleMembershipChange` catches `OperationCanceledException` unfiltered (Low)

- **Where:** `Compze.Hosting/SameMachine/InterprocessEndpointRegistry.cs:53`.
- **What should happen:** filter on `cancellationToken.IsCancellationRequested`.

## Compze.TypeIdentifiers.Interning

### I1. `TypeIdInterner.ResolveSpelling` takes assertion failures and load failures for "this name no longer maps" (Medium, new)

- **Where:** `src/Compze.Internals.TypeIdentifiers.Interning/TypeIdInterner.cs:218`.
- **What it swallows:** `FormatException`, `InvalidOperationException`, `ArgumentException`, `TypeLoadException`,
  `FileNotFoundException` and `FileLoadException`, from `ITypeMap.GetId(string)`. The filter looks narrow and isn't:
  - `InvalidOperationException` takes in every `State.Assert` failure (`StateAssertionFailedException`).
  - `ArgumentException` takes in every `Argument` assertion and every `ArgumentNullException`.
  - `FileLoadException` takes in an assembly version conflict.
- **What it hides:** whatever the failure, the spelling contributes no type-to-id entry. `Mint` then inserts a new id
  for the type, whenever its current spelling isn't stored yet. The data stored under the old id is stranded, and
  surfaces only later, as `UnresolvableId`, with a message that blames a rename.
- **Kind:** improper. The intended case, a removed or renamed type, is real; the filter can't isolate it.
- **What should happen:** `ITypeMap` gets a lookup by string that indicates "no mapping" without throwing, a
  `TryGetId(string, out TypeId?)` (structural cause 2), and the catch goes. The same lookup would serve the router's
  advertised types.

## Compze.DbPool

### D1. A failed reset silently falls back to dropping and recreating the database (Low)

- **Where:** `src/Compze.DbPool/_internal/DbPool.cs:109`.
- **What it swallows:** every exception from `ResetDatabase`. A bug in a reset script, such as an object kind it doesn't
  drop, turns every reset into the slow drop-and-recreate, with a Warning. Tests stay correct, but get slower, and the
  bug stays hidden.
- **What should happen:** let it throw. If a specific failure is observed that drop-and-recreate fixes, catch that one.

### D2. `SqliteDbPoolSqlLayer.Delete` retries every exception for 10 seconds (Low)

- **Where:** `src/Compze.DbPool.Sqlite/_private/SqliteDbPoolSqlLayer.cs:82`.
- **What should happen:** narrow to a file held by another program, as `FileOperationRetry.RetryOnFileContention`
  does. Anything else throws at once.

## Compze.Teventive.TeventStore

### E1. Migrations retry any exception whose message mentions a timeout or a deadlock (Low)

- **Where:** `src/Compze.Teventive.TeventStore/TeventStore.PersistMigrations.cs:99` and `:236`.
- **What it swallows:** `IsRecoverableSqlException` matches the message text "TIMEOUT" or "DEADLOCK". That takes in
  Compze's own timeouts (`AwaitingConditionTimeoutException`, a transaction timeout), and misses localized server
  messages. The retries are bounded, and the failure then surfaces in the aggregate, so this only delays it.
- **What should happen:** filter by provider error code, per SQL layer.

## Test infrastructure

### X1. `TestCasePluggableComponentsExtractor.TryExtractPluggableComponents` replaces the real cause (Low)

- **Where:** `test/Compze.Tests.Infrastructure/XUnit/TestCasePluggableComponentsExtractor.cs:17`.
- **What it swallows:** every exception, as null, which `TestEnvPluggableComponents.GetComponents` then reports as
  "No components provider found any components". A test with a real configuration problem loses its cause.
- **What should happen:** identify "not a [PCT] test" by checking the attribute instead of catching an exception.

### X2. `FailExecutionOnProcessExitIfTestsThrewUncatchableExceptions` doesn't fail anything (Low)

- **Where:** `test/Compze.Tests.Infrastructure/FailExecutionOnProcessExitIfTestsThrewUncatchableExceptions.cs:21`.
- **What it does:** it logs and writes to stderr, and leaves the exit code as it was. `UniversalTestBase` throws them
  per test, so this is only a backstop. Its name promises more than it does.

### X3. `TestingTaskRunner` surfaces only the first failed actor's exception (Low, already tagged)

- **Where:** `src/Compze.Threading.Testing/TestingTaskRunner.cs:67`, already carries a `refactor:` comment.

## The three structural causes

1. **The transport doesn't distinguish "the peer answered with a failure" from "the peer couldn't be reached".**
   - **The overlap:** `HttpEndpointTransportClient` and `NamedPipeEndpointTransportClient` throw
     `TessageDispatchingFailedException` for a handler's failure on the peer. `NamedPipeClientConnectionPool` throws
     the same type for its own saturation and connect timeout.
   - **Who needs it:** a sender that is to retry only churn (T3, T5, T6) needs one type for "couldn't reach", and one
     for "reached, and refused", carrying the remote exception's type, so that
     `TessageRejectedAwaitingPredecessorException` can be recognized.
2. **`ITypeMap.GetId(string)` throws for "no mapping".** Callers that must handle a missing mapping, the interner (I1)
   and the router's advertised types (T3), catch wide. A `TryGetId(string, …)` lets them check for a mapping instead.
3. **`BackgroundExceptionReporterRegistrar.BackgroundExceptionReporterCore` holds two different things** (T8):
   - **Application code that failed in one unit of a batch whose other units go on:** a public hook.
   - **Compze's machinery failing:** the fatal path.

   With that split, `ITaskRunner` and `RunOnNamedThreadAsync` can make an escaped exception fatal by default.

## Looked at, and justified

So Magnus can see these were checked. Each either surfaces the failure or is filtered to an observed non-bug.

- **Boundaries that report to the caller:**
  - `TransportRequestController.DispatchAsync`, `NamedPipeTransportServer`'s per-request catch (`:154`), and
    `TypermediaLoopback.ExecuteAsync`. The loopback carries the original only as text, not as `InnerException`,
    mirroring what a remote caller gets.
  - `ProblemDetails.FromResponseAsync`, which wraps and rethrows.
- **Boundaries for application code, one unit of a batch:**
  - `TeventObservationDispatcher.ObserverDispatchQueue.DispatchToObserverAsync` and the `DroppingDispatchQueue` pump.
    Right in shape; where they report is T8.
  - `Inbox`'s `RunTransactionalHandlingAttemptAsync`: handler failures are retried by the retry policy, then marked failed and reported through
    administration tevents. It also counts a failure of Compze's own claim or mark SQL as the tessage failing, which
    then shows as tessages marked failed: visible, so not hidden.
  - `Inbox.FailureNotificationRepublisher.TryDeserialize`: one tessage of a walk, republished untyped, the
    failure logged.
  - `TeventStore.PersistMigrations`' per-taggregate catch, which aggregates and throws at the end.
  - `TessageTypeDesignRules.FindViolation`, `MatrixTheoryDiscoverer`, and `TestingEndpointHost.DisposeAsync`, which
    collect and throw.
  - `Compze.Must`'s `MustActions`: catching the expected exception is the assertion.
- **Converting a failure to its meaning, then surfacing it:** `DatabaseProcessLockSession`'s keepalive (any failure
  means the lock is presumed lost, and is reported: right; Tessaging's reaction to it is T1).
- **The model fatal path:** `PreparedFileWrite.Commit` and `PreparedFileWrite.WriteAndApplyJournal` (`Environment.FailFast` once
  the journal is written), and `DurableFileParticipant.SinglePhaseCommit` (aborts the transaction with the cause).
- **The `System.Transactions` enlistment protocol:** `DatabaseTransactionAsTheDecision.SinglePhaseCommit`
  (`Aborted`/`InDoubt` with the cause), `VolatileTransactionParticipant.Prepare` (`ForceRollback` with the cause), and
  `DatabaseTransactionAsTheDecision.Dispose`, filtered by the connection's state (SQLite back in autocommit mode).
- **Cleanup, then rethrow:**
  - Tessaging: `NamedPipeClientConnectionPool` (`:95`, `:134`) and `BestEffortTeventDeliveryLeg.ReserveASlotOnEverySubscribersQueue`.
  - Teventive: `StorageLock.PrepareWrite`, `TaggregateFileStorage.Write` and `Taggregate.Publish`.
  - Threading: `IAwaitableMutex.AwaitableMutex` (`:109`, `:121`), `MonitorCE` (`:109`) and `RunOnce`.
  - Sql: `DbConnectionPool.OpenConnection`/`OpenConnectionAsync`, `SqliteTransactionAsTheDecision.BeginWithTheGateTaken`
    and `DatabaseTransactionAsTheDecision.TakePartInTheAmbientTransaction`.
  - DbPool: the MsSql and PgSql reset's pool clearing.
  - Logging: `LevelLoggerExtensions.ExecutionTime*`.
- **Wrapped with context, then rethrown:** `TessagesInFlightTracker.AwaitNoTessagesInFlightAsync`,
  `TaggregateFileStorage.Load` and `TaggregateFileStorage.OpenLoadCache`, `TaggregateTableStorage.RestoreSnapshot`, `ExpressionUtil`,
  `MatrixCombination.NameToEnum`, `TransactionScopeBX.CompleteAndDispose`, `IThreadGate`'s timeouts, and
  `CompzeMsSqlConnection.Open`, which turns `NotSupportedException` into `DurableResourceAlreadyInTheTransactionException`.
- **Filtered by error code:**
  - the primary-key violations in the DocumentDb and tevent store SQL layers, four each;
  - `SqliteConnectionPool`'s transient lock retry, bounded at 10 seconds;
  - `WindowsProcessLockFile` and `UnixProcessLockFile`, by HResult;
  - `FileOperationRetry.RetryOnFileContention`, bounded at about 2 seconds. Its unfiltered
    `UnauthorizedAccessException` is what Windows gives for a file a scanner holds.
- **Documented BCL behavior:** `ProcessIdentity` and `ReservingProcess` (`ArgumentException`: no such process),
  `ProcessBX.Identity` (`InvalidOperationException`: the process exited), and `MutexCE`'s `AbandonedMutexException`
  (the mutex is acquired).
- **A finalizer:** `StrictlyManagedResource`'s `catch {}`, after registering with `UncatchableExceptionsGatherer`, which
  the test base classes throw.
- **`ConfigureAwaitOptions.SuppressThrowing` on tasks that can only time out or be cancelled:**
  `DatabaseProcessLockSession`, `MonitorCE`'s async waits, `InterprocessSignal` and `ProcessLockWait`.
- **Moving an exception into a task, or unwrapping one:** `Task.RunOnThreadPoolAsync`, `TaskBX.SyncShim.cs` and
  `TaskBXExceptionHandling.WithAggregateExceptionsAsync`.
- **Stop catches filtered on the stopping token:** `Inbox.FailureNotificationRepublisher.cs:69`, `HandlerExecutionTask`
  `:98`, and `Coordinator.TryDrainAsync`.
