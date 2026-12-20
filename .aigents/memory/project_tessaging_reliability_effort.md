---
name: tessaging-reliability-effort
description: "CI-flake investigation exposed real production holes in exactly-once tessaging; four 2026-07-21 pieces DONE + 2026-07-24 wave ALL FOUR INCREMENTS DONE (named-pipe client pool, decommission vertical deleted, stranding-never-destruction, SQLite peer-registry auxiliary database killing the first-contact deadlock, availability polling → condition waits); remaining: best-effort drop-window design question, 2 other flakes; the interner→auxiliary-pool-mechanism follow-up was DONE 2026-12-01 (aa946e012)"
metadata: 
  node_type: memory
  type: project
  originSessionId: e1e72217-2832-4b51-bd8c-4d58ae86624c
  modified: 2026-11-12T23:57:00.274Z
---

Investigating intermittent CI failures (2026-07-21) exposed that the flakes were **stress-testing gifts revealing production holes**, not test problems (Magnus's framing: tests must stay realistic; make the code reliable under any realistic conditions — never fix by tuning timeouts or flags).

**All four pieces are DONE and on main** (branch restructure-and-separation-of-internal was merged+pushed by Magnus; pieces 1–3 landed directly on main after that):

1. **Receiver-side ordering by construction — DONE, commit 99e1064d9.** Outbox save assigns each dispatching row a `DeliveryStreamSequenceNumber` from a per-receiver counter row (`OutboxDeliveryStreamCounters`) inside the save transaction — counter row lock serializes the pair's commits ⇒ sequence order == commit order; receivers locked in sorted EndpointId order (deadlock-free). Send queue is a `SortedDictionary` keyed by sequence (lowest first; double-enqueue collapses). **Load-bearing design correction found by the first test run:** strict `last+1` admission WEDGES the stream behind sender-side pruning holes (a discarded tevent after a renounced subscription, a stranded tommand) — the advertisement-shrink specs caught it immediately. Final design: the wire's `DeliveryStreamPosition` carries sender + sequence + **the attempt's declared predecessor** (largest lower still-deliverable-or-received sequence, computed fresh per delivery attempt from the dispatching rows, excluding unreceived stranded rows); the inbox door (`InboxDeliveryStreamAdmissions` high-water marks) admits iff mark == declared predecessor, `seq <= mark` ⇒ Duplicate, else `TessageRefusedAwaitingItsPredecessorException` back to the sender's retry which heals leading with the predecessor. First contact requires declared predecessor 0. MsSql MERGE HOLDLOCK finding died with the MERGE. NOTE for the future decommission/strand-resolution surface: a stranded tommand later resolved for redelivery MUST get a fresh sequence number — redelivering under its old one would misclassify as Duplicate and be lost.
2. **Row-level handling claim — DONE, commit 593110b67.** `TryClaimForHandlingAsync` inside the handling transaction (FOR UPDATE SKIP LOCKED / UPDLOCK+ROWLOCK+READPAST / sqlite same-value-write under the DB write lock), held to commit; unclaimable ⇒ clean skip before any handler runs.
3. **Inbox recovery scan — DONE, commit 3ab97b54c.** `Inbox.StartAsync` re-enqueues UnHandled rows in admission order, in the listening phase before the transport serves (lifecycle-ordered in `Endpoint.StartListeningAsync`). Observation deliberately not re-dispatched. Spec: `Given_a_domain_database_remembering_an_admitted_but_unhandled_inbox_tessage` (InternalSpecifications; scripts the crash through the inbox door itself). Fixed latent `TessagesInFlightTracker.DoneWith` KeyNotFound for tessages this process never sent (TryGetValue now).
4. **Process lease → process lock — DONE, commit b3ab3f5f0** (session locks on dedicated unpooled connections; `Pooling=false` is load-bearing; sqlite OS mutex; `IMutex.TryTakeLock` public + pinned).

Throughput note (accepted by design): concurrent transactions publishing to the same receiver serialize from their outbox save to commit on the pair's counter row — the price of sequence order == commit order.

**2026-11-12 — thread-pool starvation, ROOT-CAUSED and fixed; merged into main and pushed 2026-11-12 (merge 6517fb437); RELEASED
the same day: SystemCE 0.6.0-internal, Sql.Common 0.3.1-alpha, Tessaging 0.6.2-alpha, Tessaging.PostgreSql 0.3.1-alpha (hunted on `flake-hunt/recording-while-a-domain-transaction-is-open`).** `Given_an_open_transaction_that_wrote_the_domain_database`
timed out in CI (PgSql:LightInject:AspNetCore, Linux) but 0/~200 locally on Windows, `DOTNET_PROCESSOR_COUNT=1` included. The new
flake-hunt workflow reproduced it 18/160; dumps showed the pool's 4–5 workers all parked: the router's reconcile-loop registry wait
(`TaskCE.Run` → one pool thread per endpoint, permanently), test-code sync waits (`PollAwait`, `IThreadGate` awaits in async tests),
and the recording itself in a synchronous `NpgsqlCommand.Prepare()` socket read. Fixed: `TaskCE.RunOnDedicatedThread` (made public)
for the router wait; `ExecutePrepared*Async` for the 14 async PgSql inbox/outbox sites → 0/160, twice. `StopDelivery`'s Join
still open (tagged `performance:`). The test suite's sync waits in async tests: ALL FOUR STEPS DONE, merged, pushed and RELEASED 2026-11-12
(main 457e97bb0; CI 57/57 green; flake hunt 160/160 green): Threading 0.11.0-alpha, Threading.Interprocess 0.6.0-alpha,
Threading.Testing 0.6.0-alpha, InterprocessObject 0.8.0-alpha, Tessaging 0.6.3-alpha, Internals.SystemCE 0.7.0-internal,
Internals.Testing 0.2.0-alpha. Async condition waits on IAwaitableCriticalSection/IAwaitableShared, async gates, CA1849 72 -> 0
(enforced as a warning), and a Set-StrictMode crash in `.github/scripts/lib/PackageManifests.ps1` fixed on the way.
ALSO RELEASED 2026-11-12 (main c6f376727, CI 57/57): Tessaging 0.6.4-alpha + Tessaging.Hosting.Testing 0.5.1-alpha (lockstep: the
at-rest wait is internal API between them): StopDelivery/drop await send loops outside the router lock (the replacement path
deliberately still joins under the lock: ordering by construction), observation drain and the testing host's at-rest wait async.
ALSO RELEASED 2026-11-13 (main fc42b8ef7, CI 57/57): Compze.Tessaging 0.7.0-alpha: the inbox drain at endpoint stop and the
dispatch thread's end are awaited; tevent observers can be async (ITeventObservationRegistrar async core + overloads; the pump awaits each
observation, FIFO kept), mutation-verified specs. Only stop-time blocking wait left: the connection replacement path's join under the
router lock, by design (performance: comment).
Deferred by Magnus: making the gate's waiting side async-only. Follow-ups: rename IThreadGate/ThreadSnapshot; "Await" names on
blocking methods; tagged comments (refactor:/review:) at AsyncLockCE raw lock, TestingTaskRunner first-failure-only, no async
tuery registration without a dependency.
Diagnostics kept: `WaitAsyncDumpingTheProcessOnTimeout`, dump analysis in the CI log, PostgreSQL lock-wait logging.

**Other open flakes** (characterized only, NOT root-caused; suspect production holes, don't assume slow-CI): `AwaitingConditionTimeoutException` on gates `notQueuedForSubscriberBestEffortTeventHandler` (seen again locally 2026-07-21 during this work, green in isolation — best-effort tier) / `requiredSubscriberBestEffortTeventHandler`, outbox-retry 5s thread-join timeout, named-pipe connect timeout in `Navigator_specification`.

Sharper reading of the `notQueuedForSubscriberBestEffortTeventHandler` one, from a reproduction on 2026-07-23 (MsSql:Microsoft:Newtonsoft:NamedPipes, ~1 run in 3, code untouched): it fails at the spec's **first** await — `AwaitPassedThroughCountEqualTo(1)` on line 105 of `Given_a_met_distributed_tessaging_subscriber_the_publisher_does_not_queue_tevents_for`, *before* the down/up cycle the spec is about — with the gate at `Queued: 0, Passed: 0, Requested: 0`, i.e. the handler was never entered at all. `AwaitThePublisherRememberingTheSubscriber()` had already succeeded, so the peer WAS in the publisher's peer registry. That isolates the window to **met-but-not-yet-connected**: the peer is remembered, the router's connection is not up yet, and because this peer is declared `DoNotQueueTeventsFor` the tevent is dropped instead of queued. The spec's own comment ("Even a not-queued-for peer must be met before fan-out targets it at all") assumes meeting is sufficient; it is not. The design question for Magnus: should a met-but-unconnected peer drop, or should the drop-decision wait for the connection the way the queue-while-down peers do?

CI note: full 40-cell matrix verifies only on push; local `C-Test` runs the combinations in `TestUsingPluggableComponentCombinations` (MsSql:Microsoft:Newtonsoft:NamedPipes active locally during this work). GOTCHA learned 2026-07-24: that config file is copied to test bin at BUILD — after rewriting it, a `--no-build`/`-NoBuild` run still executes the PREVIOUS combination; always rebuild after switching.

**2026-07-24 wave — all committed on main (Magnus pushes himself):**
- `2194d25d8` Named-pipe client connection pool (connect-per-send died; Windows pipe ConnectAsync is sync-under-async → thread-pool starvation was the Windows CI failure).
- `f8cbddda7` The speculative decommission vertical deleted wholesale; honest roadmap at `src/Compze.Tessaging/dev_docs/WIP/peer-administration.md`, folded into `peers.md`, "Removing known peers", on 2026-12-20. Nothing forgets a peer now.
- `6a883cbe6` Exactly-once content is never destroyed: renounced tevents STRAND (like tommands) instead of discard; first contact ASSERTS nothing is bound (invariant, was a discard); Discard* members deleted from storage surface + all four engines; unreleased 0.5.0-alpha changelog cleaned of the never-released decommission API (latest released Tessaging tag is v0.4.0-alpha).
- `46964b2a4` **Fix B — the SQLite first-contact deadlock is dead.** DurablePeerRegistry.RecordAdvertisementAsync restructured consequences-first (observers reconcile → save in own transaction → mirror last; crash windows healed by the rerun-on-every-replacement doctrine); on SQLite the peer registry stores in auxiliary database `«domain».PeerRegistry` with its own write gate, wired through a NEW generic auxiliary-sqlite-database-pool mechanism in Compze.Sql.Sqlite (Tessaging vocabulary stays in Compze.Tessaging.Sqlite; since 2026-12-01, aa946e012, the interner uses the same mechanism, and every auxiliary database derives from the declared SqliteDomainDatabase: src/Compze.Sql.Sqlite/dev_docs/the-domain-database-owns-its-auxiliary-databases.md). Strand UPDATEs gained `AND IsReceived = 0`. Regression gate: `Given_an_open_transaction_that_wrote_the_domain_database` (InternalSpecifications) — verified to fail with the exact deadlock pre-fix. TRAP found the hard way: the auxiliary registrar's `TPool` inferred from the factory lambda binds to the CONCRETE Pool class, registering a service type nobody resolves — now asserted against (pass the interface type argument explicitly). DbPool cap 50→100 (sqlite endpoints reserve 3 pooled test databases now; exhaustion = 45s wait then throw = suite-wide unrelated-looking timeouts).
- Residual accepted wait (documented in Outbox..cs): a replacement that both adds an awaited type and renounces another queues its stranding behind an open domain transaction — lands at that transaction's end, worst case the send's own patience; retry heals.
- `5a1d433e7` **Availability polling dies — condition waits.** TessagingRouter's IMonitor → IAwaitableMonitor (mutations Update, lookups Read); new `ITessagingRouter.TryAwaitConnectionsOrPeerMemorySatisfyingAsync(condition, patience)` — condition evaluated under the router's state lock, re-evaluated on every update-lock release; peer-memory changes covered because the connect flow always follows a recording with a router state update. HandlerAvailability's three 50ms loops replaced; failure classification preserved via condition-captures-the-snapshot. Bridging: Compze.Threading `_internal` `IAwaitableCriticalSectionCE` — `TryAwaitOnDedicatedThreadAsync`/`TryAwaitOnThreadPoolThreadAsync` (names force the parking choice; dedicated used — 30s parks must not eat pool threads). NOTE: Compze.Internals.SystemCE is built ON TOP OF Compze.Threading, so TaskCE is unreachable from Threading — the bridges dispatch through the BCL directly, replicating TaskCE's factory options. InternalsVisibleTo Compze.Tessaging added to Compze.Threading.

**2026-12-12 — a TCP endpoint stopped fatally when a newer connection superseded the one it read from (released as Tessaging 0.52.1-alpha, main 23be6093b).**
Since ceff3a0b9 (0.36.0-alpha) a serving task's failure is fatal, and the server's own close was told apart from a failure by
the exception's shape. NetworkStream has a window, between ReadAsync's checks that it is open and its call to the socket,
where a close makes the read throw IOException wrapping Socket's ObjectDisposedException: a shape nobody listed. Fixed by
construction: ServerEndOfAConnection records the close before disposing, and any read/write failure after it becomes
ConnectionClosedByTheServerException. Lesson: our own close is recorded first, never inferred from the exception.
Deterministic reproduction of NetworkStream's window, reusable: a Stream decorator that holds the next read until the close,
and on the close disposes only `NetworkStream.Socket`, then lets the read go on into the still-open NetworkStream
(test/Compze.Tessaging.InternalSpecifications/FramedConnections/TcpConnectionClosedAsAReadBegins.cs).
