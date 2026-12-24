# NonTransactionalAtLeastOnceTommandHandler

**Make the outside action repeatable and its committed outcome singular.** A unit of work sends a tommand. The
receiver's inbox records that an attempt began, commits, then runs the handler with no ambient transaction, pooled
connection, row lock or ordinary inbox handling slot. A short completion transaction delivers the returned tessages
through normal Tessaging and marks the original tommand succeeded. If automatic retries are exhausted, the
failure tessages and the failed mark commit together instead.

The guarantee begins at **completion commit**. The process can die after the delegate returns and before that
commit. Its successor then sees an attempt that began with no committed outcome and can run the tommand again.
Compze can prove that the earlier delegate has ended. Only the application can establish what a host, Git or a
harness already did. Independent short units of work committed by the handler survive such a crash too.

Implementation of Magnus's handler registration on `8af19babb6f64cf1a21602a7a59dd802`. The current deferred
handler design explains why putting a long action inside today's handling transaction ties up the connection.
[Current delivery guarantees](https://compze.net/docs/tessaging/delivery-guarantees.html) · [Deferred handlers and self-admission](durable-multi-step-work-on-one-endpoint.md)

## What the two ends declare

On this branch `IExactlyOnceTommand` inherits `IMustBeHandledTransactionally` through `IExactlyOnceTessage`.
Giving that tommand to a delegate that can commit several independent units of work would break a promise its
sender can see. Introduce **one weaker tommand marker**. Widen `Send` and `SendAsync` on the existing unit-of-work
and independent tommand senders. Existing exactly-once tommands still require a transactional registration.

```csharp
public interface IAtLeastOnceTommand : IRemotableTommand, IAtLeastOnceTessage, IMustBeSentTransactionally;
public interface IExactlyOnceTommand : IAtLeastOnceTommand, IExactlyOnceTessage;

// IUnitOfWorkTommandSender
void Send(IAtLeastOnceTommand tommand, CancellationToken cancellationToken = default);
Task SendAsync(IAtLeastOnceTommand tommand, CancellationToken cancellationToken = default);
```

The new registration accepts a tommand declaring the weaker contract. Reject a type also requiring transactional
handling, duplicate registrations across the three handler kinds, and a send that cannot bind a compatible
receiver. Check the concrete tessage contract when routing as well as when registering. Advertise the contract
with the handled type. An endpoint claiming a type cannot silently weaken its delivery. Existing inline and
deferred transactional handlers continue to take `IExactlyOnceTommand`.

### The domain registers a method and its execution policy

Magnus accepted this shape in entry 16 of `8af19babb6f64cf1a21602a7a59dd802`. In entry 17
tessaging-and-taggregates confirmed that it fits all eight of Cloyt's operations. The exactly-once endpoint builder
hands the registrar to the domain type. The declaration also exposes `RegisterNonTransactionalAtLeastOnceTommandHandlers`
alongside `RegisterDeferredTommandHandlers`.

```csharp
endpoint.RegisterNonTransactionalAtLeastOnceTommandHandlers(Worktree.RegisterTommandHandlers);

class Worktree
{
    internal static void RegisterTommandHandlers(INonTransactionalAtLeastOnceTommandHandlerRegistrar registrar) =>
        registrar.ForTommand<DeleteWorktree, IGitWorktrees>(
            Delete,
            new TommandExecutionPolicy<DeleteWorktree>
            {
                CancelTryAfter = 2.Minutes(),
                MaximumConcurrentTries = 4,
                RetryPolicy = RetryPolicy.GiveUpAfter(1.Hours()),
                OnGivingUp = (tommand, failure) =>
                    new TommandHandlerResult(new WorktreeDeletionFailed(tommand.Id, failure.Message))
            });

    static TommandHandlerResult Delete(DeleteWorktree tommand, IGitWorktrees worktrees)
    {
        worktrees.Delete(tommand.Path);
        return new TommandHandlerResult(new WorktreeDeleted(tommand.Id));
    }
}
```

Here `IGitWorktrees.Delete` must recognize a deletion that an earlier try already performed. If the step needs
to reconcile a particular previous try, it requests `ITommandAttempt` as another dependency. Each of Cloyt's
step classes can itself be the handler's one dependency.

**Registration and execution.** The `ForTommand` overloads take exactly two arguments, the handler method and a
`TommandExecutionPolicy<TTommand>`. Follow the existing registrar's typed-dependency overloads, including the
tommand-only form. Resolve the requested dependencies in the try's fresh, nontransactional scope. A synchronous
handler returns `TommandHandlerResult` and runs on a dedicated thread for its entire call. A typing step takes
and releases its thread-owned claim there. Resume inbox completion on its worker after the call has joined.
An asynchronous handler returns `Task<TommandHandlerResult>` and the inbox awaits it. The try keeps its scope
alive until all work the handler owns has ended. A process it intentionally started can survive it and needs a
receipt. [Existing registrar overloads](../../TessageBus/IExactlyOnceTommandHandlerRegistrarMI.cs)

**The execution policy** is set once at registration. Its four properties describe different decisions.

| Property on `TommandExecutionPolicy<TTommand>` | Contract |
|---|---|
| `TimeSpan CancelTryAfter` | Positive, finite execution time for one try. At the limit Compze requests cancellation. A live handler retains its place against the concurrency limit until it actually ends. |
| `int MaximumConcurrentTries` | Positive, registration-wide limit across tommands. Take capacity before claiming a row. A full registration leaves unrelated registrations and ordinary inbox traffic free to progress. A retry delay or a parent waiting for a child uses no place. |
| `IRetryPolicy<TTommand> RetryPolicy` | Examines the tommand and its recorded failed try. Chooses a delay before another try or gives up. Consumers may implement the interface. `RetryPolicy.GiveUpAfter(1.Hours())` supplies the usual growing delays and failing-time budget. |
| `Func<TTommand, HandlingFailure, TommandHandlerResult>? OnGivingUp` | Constructs the terminal domain result from the tommand and the recorded failure. Called only when the retry policy gives up. An omitted callback means an empty result. |

`HandlingOrder.None` is intrinsic to the registration. The retry interface accepts the tommand and the recorded failure.

```csharp
public interface IRetryPolicy<in TTommand> where TTommand : IAtLeastOnceTommand
{
    ITommandRetryDecision AfterFailure(TTommand tommand, IFailedTommandAttempt failedTry);
}
```

The built-in `RetryPolicy` can implement `IRetryPolicy<IAtLeastOnceTommand>` once, and a consumer can write
an `IRetryPolicy<DeleteWorktree>` for that tommand alone. The policy decision has two forms, `ITommandRetryDecision.RetryAfter(delay)` and
`ITommandRetryDecision.GiveUp`. The latter hands terminal result construction to `OnGivingUp`. A failed try
exposes its number, failed-try count, failing time, timeout indication and persisted `HandlingFailure` so policy
code can make the same decision after a restart. Today's sealed `RetryPolicy` supplies the time budget and the
inbox implements the growing delay. Expose that existing behavior behind the interface so a consumer can replace
it without duplicating it in the framework. [Current retry policy](../../Endpoints/ExactlyOnce/RetryPolicy.cs)

**The result.** A `TommandHandlerResult` holds zero or more `IExactlyOnceTevent`s to publish and
`IAtLeastOnceTommand`s to send. Its constructor accepts these in order, as in the one-tevent example. They share
`IAtLeastOnceTessage`. Validate that each item belongs to exactly one supported kind and has an identity before
dispatch. The caller hands the result to Compze on return. Compze traverses it in the supplied order, and an
output tommand's own contract governs its handling. The same result type serves success and `OnGivingUp`.

**The optional attempt dependency.** A handler that takes `ITommandAttempt` can read its current identity,
the identity of the previous try that began without a recorded outcome, and the token cancelled by stop or timeout.
A try's identity consists of the tommand's stable `TessageId` and its try number, starting at one. Use the stable
tommand identity if an outside host deduplicates a request across tries. Use the specific try identity if the
host looks up a receipt for that try. A retry still checks what happened when an earlier try *reported* failure
after making its outside change.

```csharp
public interface ITommandAttempt
{
    TommandAttemptId Id { get; } // Id.TommandId and Id.Number
    TommandAttemptId? PreviousAttemptWithoutOutcome { get; }
    CancellationToken CancellationToken { get; }
    void RecordAtOnce(IStrictlyLocalTommand record);
    Task RecordAtOnceAsync(IStrictlyLocalTommand record);
}
```

For example, immediately before asking a host to start an aigent, the step can call
`attempt.RecordAtOnce(new NoteThatItsRequestBegins(start.Id))` under its typing claim. The call executes the
recording tommand in its own short unit of work, using the endpoint's independent local navigator and the try's
token. The commit is confirmed before control returns to the step. An exception or cancellation propagates to
the step. The record survives a later crash independently of the final result. Code with other short units of
work can use its ordinary domain dependencies. A unit of work opened for evidence must end before the step
waits on outside work. [Independent local navigator](../../Typermedia/IIndependentLocalTypermediaNavigator.cs)

## What commits

Today's `TryHandleAsync` calls `TryClaimForHandlingAsync`, writes a provisional `MarkAsSucceededAsync`, and invokes
the handler inside one unit of work. On PostgreSQL the claim is a `SELECT … FOR UPDATE` on the unhandled row.
The new handler needs two separate commits on a successful run. Merely moving the invoke after today's success
mark would lose the work on a crash. [Current inbox handling](../../TessageBus/_private/Inbox/Inbox.HandlerExecutionEngine.Coordinator.QueuedTessage.cs)

| Durable state or transition | Who can do what next |
|---|---|
| Admitted, optionally awaiting a retry instant | The receiver has the original body, sender and identity. An eligible row whose registration has capacity can start. |
| Attempt began | Under proven ownership, lock the eligible row, check its state, advance the attempt number, record owner generation and start, then commit. Invoke only after confirming the commit. This records permission to run even if a crash precedes the first instruction. |
| Success | In a new unit of work, lock and match the original row, generation and attempt. Route every tessage in the returned `TommandHandlerResult` and mark succeeded atomically. A conditional update affecting no matching attempt cannot publish anything. |
| A try failed | After an exception, store `HandlingFailure`, the attempt number, failure time, timeout indication and incremented `FailedTries` once. The durable state now awaits a policy decision. A timed-out invocation must also be quiescent before work can resume. |
| Retry | Run the registered policy on the committed failure. For `RetryAfter`, store failure time plus the nonnegative delay and the decision against that attempt. On recovery an already-past instant is eligible immediately. The next claim advances the number. |
| Give up | `OnGivingUp` constructs the `TommandHandlerResult`. In one new unit of work conditionally consume the pending decision, route the result's tessages and mark the original failed. An empty result still records the failure. No automatic replay follows. |

Use the ordinary scoped publisher and sender in the completion unit of work. For a remote recipient the result
is a bound outbox row. A local ordinary tommand or tevent can run transactionally inline. A local deferred or
nontransactional tommand gets a durable self-admission. “Write the outputs to the outbox” alone would skip
participation and send local work down the wrong path. Participation belongs to the short completion and must
itself be short. Its failure rolls back **all** effects and the mark, including rows written for earlier outputs.
Today's terminal failure writer opens its own transaction. Introduce a write that joins this completion unit of
work. An administration notice fired after a separate failed mark cannot provide the guarantee.
[Existing outbox](../../TessageBus/_private/Outbox/Outbox..cs) · [Existing storage transactions](../../TessageBus/_private/Inbox/Inbox.TessageStorage.cs)

**Uncertain database acknowledgement.** Reacquire the specific row under a locking read after the old write has
settled. Match attempt and durable state. If success or failure committed, its outputs committed with it. If a
failed try or retry decision committed, resume at that phase without counting it again. If a live runner still
has the result of a rolled-back completion, retry that completion. If the process lost the result, recovery of
“attempt began” may require another outside run. A crash before any claim committed leaves a normal first try.
Endpoint/storage errors do not consume the handler's retry budget. Surface a broken completion or invalid policy
as an endpoint failure with the row recoverable. Never mark the input completed just to get past a failing output.

**Custom policy.** Call the retry policy and, on give-up, the terminal result factory outside a transaction, with
persisted failure information. Both must be repeatable and side-effect free. A crash before the decision commits
can repeat either call. Store the next eligible time or atomically commit the failed mark and the result from
`OnGivingUp`. A broken policy or result factory leaves the recorded failure recoverable after repair. Use
`ITessageTryFailed` to log tries and `ITessageMarkedFailed` for administration. These observations can be missed
or repeated and do not advance a taggregate. This registration owns its policy. The existing endpoint-wide
`RetryPolicy` continues to govern ordered/transactional handlers, including the default five minutes of failing
time while the endpoint can reach its database. An explicit `RetryAfter` here records an absolute UTC due time
on the original tommand. The inbox uses the same private wait that the publishing endpoint uses for a scheduled
tevent. On waking, the inbox retries this tommand without publishing anything. [Shared inbox clock and wait](tevents-at-a-set-time.md)

## Proving the previous run ended

**On one machine, a successor cannot start a try of a tommand while the old process may still be running its
previous try.** During a normal publish the new hub starts its endpoint only after the old one releases its
endpoint process lock. The old hub also waits for its steps before exiting. Those are two separate moments.
If the old process can still type between them, the new endpoint must wait for proof that the old try has
ended. The existing endpoint process lock uses a database session on server engines. That session can disappear
while live application code still types on its machine. An expired heartbeat, an elapsed timeout, a new SQL
generation or a cancelled token cannot prove the
old delegate has returned. A generation prevents stale database writes. It cannot stop a keystroke.

One OS-owned `IProcessLock` covers the active delegates on the endpoint. Its key includes the endpoint id and the
permanent id of its runner row in the domain database. The default directory is `Compze/TommandRunners` under the
account's local application data. A persistent random identifier distinguishes lock domains. Windows supplies its
MachineGuid and Linux supplies its machine id when available. A different machine id or domain on an unclosed
generation fails startup with the prior owner and recovery instructions. The OS lock proves exclusion on one machine.
A restored copy of the directory, or a cloned machine running concurrently with the original, is unsupported. A
container needs the original persistent volume to recover automatically. A configurable shared directory stays out
until a consumer needs it. [Deploying and restarting a worker](https://compze.net/docs/tessaging/tommand-handling-attempts.html#deploying-and-restarting-a-worker)

1. A process must own the endpoint, then acquire the OS hold before opening a durable generation for these
   registrations. In a short transaction record its lock-domain identifier and fresh generation. When recovering
   an unclosed generation in the **same** lock domain, possession of that same OS lock proves the previous
   process died or joined all of its delegates and released it. Serialize a generation change with the generation
   check in each claim and completion, in their database transactions. A stale generation cannot issue another
   claim or commit a late result. Registering another generation requires a clean close or proof from the same
   OS lock. Every process that uses the store must observe this rule.
2. Stop admissions to the old runner before cancelling it. Drain or join every invocation and child task it owns,
   keep its scopes alive, and settle uncertain database writes. A clean close records that the generation is
   quiescent before releasing the OS hold. On process death the OS releases it. A successor that gets database
   ownership early must still wait for the OS hold. Keep this wait off the inbox dispatch path. Existing endpoint
   shutdown rules still govern when the rest of the endpoint can hand over.
3. If an **unclosed generation belongs to another lock domain**, withhold the run and surface the owner and
   affected work. Clean hand-over can move machines. Automatic crash recovery on another machine requires
   independent proof that the old host/process has been fenced from the outside resource. A database partition
   supplies no such proof. For a first release, recover an unclean generation on its original lock domain.
   A permanently lost host requires an explicitly verified recovery procedure. Never turn its absence into an
   automatic timeout takeover. This availability trade is material for general Compze consumers.

One noncooperative delegate can therefore hold up this endpoint's next set of nontransactional runs at hand-over.
Per-attempt OS locks could narrow that wait, at the price of extra files, cross-process concurrency accounting and
more reclamation rules. Prefer the one hold. After takeover pass the exact `PreviousAttemptWithoutOutcome` for an
unfinished run. A detached Git process, a host's accepted request or a remote job can still be active. A step
must find or await that job, use an idempotent request, or return an uncertain result for human attention.

### A stopped run and a timed-out run

* **Stop cuts the run short.** When stop wins, cancel the try's token and disarm its `CancelTryAfter` timer.
  Disregard a late return and keep “began” recoverable until the run actually ends. Charge no failed try or retry
  budget. The successor gets the previous try's identity to reconcile, a new try number and the **full**
  `CancelTryAfter` interval from its own invocation. Time spent in the interrupted try or in shutdown is never
  carried into that interval. A hard crash with no durable outcome is likewise uncertain and does not manufacture
  a failed try. Repeated process deaths can therefore advance
  the attempt number without exhausting a policy based on failed tries. The step can stop on repeated uncertainty.
* **The attempt timeout wins.** Start measuring elapsed time at invocation, after claiming capacity and confirming
  the claim. Cancel at the limit. Record one timeout failure for this attempt and exclude a late success, even if
  the synchronous handler ignores cancellation and eventually returns normally. Retain ownership and its slot
  until the code has joined or its process has died. An uncooperative handler can block recovery indefinitely.
  Surface the timed-out, still-running attempt. A hard execution bound for arbitrary code needs process isolation.
* **One winner.** Serialize stop, timeout and delegate completion per attempt. Check elapsed time on return too,
  so a delayed timer callback cannot accept late success. Persist the winning transition conditionally. A later
  stop cannot erase a committed timeout. A machine crash before a reason became durable leaves an uncertain run.
  The time limit governs user execution, independently of SQL transaction timeouts and retry delays. Use elapsed
  time for live production timeouts and the movable testing time source to drive their expiry in specifications.

## A reload, from request to outcome

1. An exactly-once handler creates the reload taggregate, records the stage and child identity, sends the start
   step through `IUnitOfWorkTommandSender`, and schedules a plain deadline tevent in the publishing endpoint's
   own inbox. These writes commit together. Once due, a separate unit of work publishes the deadline to the
   subscribers known then. If the publisher is down, publication waits for its return. The parent holds no
   connection, typing claim or inbox slot while it waits.
2. The start's synchronous handler obtains the typing claim. In a short independent unit of work it records
   `ItsRequestBegins` immediately before asking the place. If the host accepts and the hub dies before recording
   the answer, this marker proves it *might* have asked. On takeover the new delegate reads the marker and checks
   the host. A stable request key/receipt lets it adopt an existing run. With an authoritative absence and
   idempotent reissue it can start one. A busy place alone establishes neither identity nor success.
3. Cloyt's aigent confirmed that today's places accept no idempotency key and offer no lookup by exact request.
   A host permits at most one live run. The watcher can recognize a known conversation, but attribution for a new
   aigent's first run after a lost reply is uncertain. In that case return a domain outcome asking for human
   attention rather than starting again on an assumption. Git can often answer a different question conclusively,
   such as whether the intended worktree still exists. Keep these decisions in the steps.
4. On success the handler returns a `TommandHandlerResult` containing the success tevent. On a safe transient
   block the retry policy chooses a delay. A permanent domain refusal can be returned as a domain outcome at
   once. When retries are exhausted, `OnGivingUp` returns the failure tevent in a `TommandHandlerResult`.
   Its guaranteed delivery stops the operation for Magnus, even across a crash immediately after the failed mark.
5. A transactional handler loads the parent for update and matches the expected child and step. If still waiting,
   it records the outcome and sends the next step, or records a stopped operation, reason and the actions Magnus
   can take. A deadline or stale result finding another stage has no effect. Magnus can resume the stopped step
   by sending a **new tommand with a new identity** in the transaction that resumes the taggregate, or call off the
   operation. Keep the stable business key for any outside action that still needs reconciliation. The original
   failure and its domain outcome remain facts.

**Terminal outcomes.** `FailedTessageResource.Retry` is absent on a terminally failed nontransactional tommand.
The receiver also refuses to reopen it. The domain can resume by sending a fresh request. Transactional failures
retain their retry action. [Failed resource](../../Administration/FailedTessageResource.cs)

## Delivery order, cost and alternatives

The sending transaction binds a remote tommand to one receiver and assigns the ordinary per-receiver sequence
number. The inbox admits it against its declared predecessor and high-water mark, with the original identity.
A lost admission acknowledgement redelivers that same position. A self-send advances the self counter and stores
the row in the sending transaction. Rollback leaves no obligation in either case. A different endpoint taking
over the type cannot inherit that row, before or after a lost acknowledgement. The same `EndpointId` reopening
the same database recovers the recorded state. Removing an incompatible registration must surface the outstanding
obligation. Never reinterpret its attempts as transactional or bind them to another endpoint.

The run gives up its place in **handling** order. If a peer sends an ordered update, a long step and another ordered
update, all three are admitted in order and the updates keep their relative order. The second update can finish
before the step. One operation still orders its steps by sending the next only with the previous outcome. Two
independent completions emitting to the same peer acquire that pair's normal outbox counter. Their outputs are
admitted in completion-transaction commit order. Local participating effects share the completion commit.

| Choice | Cost and guarantee |
|---|---|
| **Short claim and completion, recommended** | Two short write transactions on success after admission. Each failed try adds its durable failure and policy decision. One OS hold per active endpoint runner, one durable owner record and attempt metadata, one slot per active delegate. The ordinary endpoint process lock can already use one unpooled server session. Each added run holds zero database connections during the outside action. |
| Keep the existing deferred transactional handler | Simplest for short database work. The connection and row lock are held throughout the action. Multiple steps can occupy every connection needed by their own callbacks. SQLite's writer is occupied by one such action. |
| A larger/separate pool or a lower inbox concurrency | Can pass a particular load case while a handler is still waiting for a dependent writer. Cannot release an application lock, the SQLite writer or a parent waiting for a child. |
| Application-owned durable worker | Can give the same guarantees if the consumer builds and verifies ownership, crash recovery, outbox atomicity and retry administration. Cloyt would need those mechanisms across eight operation kinds. |

**Outside the design** are a workflow engine, compensating actions, distributed exactly-once external effects,
permanent attempt archives, guaranteed diagnostic log delivery and a general-purpose scheduler. A success removes
the attempt state in its own completion transaction. A terminal failure retains its last failure and counters. No per-call policy or ownership work is
needed for ordinary transactional handlers. No performance measurements are claimed.

## Black-box specifications

Run `[PCT]` through real endpoint registrations, public senders, subscribers, administration and taggregates.
Cover the transports and persistence layers. Use a borrowed root or process-hosted endpoints with the same
durable database/identity across replacement. The outside host is a controllable consumer double with gates
and a durable receipt. Kill or stop an actual process where ownership is the property under test. Gates and
durable observations establish order, a movable test clock advances deadlines, and wall time only bounds a hang.

1. **One pooled connection.** Set `Max Pool Size=1` on the *same* receiver-domain pool for inbox, handler's
   independent unit of work, and unrelated ordinary write, with inbox concurrency greater than one. Two gated
   runs enter concurrently, each sees no ambient transaction. While both remain inside, an ordinary handler
   commits and each run commits a begins record visible to another unit of work. Only then release them. Run
   the equivalent against SQLite's one writer. This distinguishes release from moving the wait to a spare pool.
2. **Registration and execution.** Register a plain synchronous method with its domain dependency and execution
   policy. It takes and releases a thread-owned claim on its dedicated thread. Register an asynchronous method
   that also requests `ITommandAttempt`, suspends and records a fact through `RecordAtOnceAsync`. Verify a fresh
   scoped dependency in the next try. Flood one registration with more tommands than `MaximumConcurrentTries`.
   Measure peak active invocations from the handlers, prove a second registration and ordered traffic progress,
   and prove a timed-out live invocation still occupies capacity. Reject conflicting contracts at registration.
3. **Atomic result.** Return a local tevent and two remote outputs. Fail the completion using a throwing local
   participation handler after an earlier output was staged. No partial result commits. Resolve the cause and
   observe every output once. Repeat on the give-up path, including a transport or database fault that loses a
   commit acknowledgement. Assert the original failed resource and the parent's stopped stage agree.
4. **Crash and hand-over.** Kill a process after the external host accepted the step and before completion.
   Its successor sees a new attempt number and the exact missing outcome, adopts the one receipt and commits
   one result. Also exercise an ambiguous host and observe a visible stop. In a graceful/forced hand-over
   keep the old delegate alive past cancellation. Start the successor while the old invocation is still gated.
   The test's shared outside resource records entry/exit in both processes. Release the old invocation, then
   require its exit before the successor's entry. Assert zero overlap even after a timeout or the loss of the
   database session. With a distinct lock domain and unclosed generation, observe refusal. With a cleanly closed
   generation, allow takeover.
5. **Retry and stop.** With `CancelTryAfter = 2.Minutes()`, force stop one second short of the limit. Advance time
   during shutdown. The successor gets another full two minutes. Only its eventual timeout is a failed try.
   Verify the ready-made `RetryPolicy.GiveUpAfter(...)` and a consumer policy choosing a delay from the recorded
   failure, then giving up. No `OnGivingUp` result is delivered for a retry or endpoint stop. Cover timeout-first,
   late return, repeated restart during a delay, a throwing policy or terminal result factory, and a crash between
   failure recording and policy decision. Advance the clock and observe one eligible next try. An ordered barrier
   proceeds during the delay. A terminal failure survives another restart with one committed domain tevent.
   Have Magnus's resume tommand start a fresh request.
6. **Order and identity.** Commit ordinary/long/ordinary to the same peer. Deliver again after deliberately
   losing the arrival reply. Record both ordinary effects in order, and the long step's one committed result.
   Reverse the completion order of two independent steps and check the receiver sees their outputs in that
   order. Replace the receiver with a different endpoint advertising the same type. Only reopening the original
   receiver's store may complete its outstanding step. Also cover local send rollback and a sender crash after
   commit. None of these specifications reads an inbox row to establish success.

## As built

The same ordered admission stream carries both kinds of tommand. The declared application type identifies the
handling contract. A separate set of registrations participates in advertisement and in routing tommands to the
endpoint's own inbox. The coordinator counts outside invocations against each registration and joins them at stop.
Both delayed retries and scheduled tevents use its priority queue.

Each SQL layer stores the runner generation and the attempt transitions in endpoint-prefixed tables. A claim
or completion locks the generation and original unhandled inbox row. When a completion loses its reply, a locking
read distinguishes the committed outcome from a rollback. A rollback can repeat completion with the original
serialized output tessages. A repeated failure leaves the row recoverable and faults the endpoint. The outside
delegate is joined before its registration place or machine-local OS hold is released.

The black-box suite uses the same pool capped at one physical connection for the inbox and independent
evidence records. The process specifications kill a worker, test refusal under a
different lock domain, and sever the PostgreSQL advisory lock connection while a delegate still holds an external
resource. Another process can own the database lock but must wait for that delegate or its process to end.

### Why journal steps can share the runner lock

Each claim, completion, failure, retry and check after an uncertain commit first reads the endpoint's
`TommandRunner` row, then locks the individual unhandled inbox row. The first lock protects the generation.
The second still excludes another transition of the same tommand. Only the first can be shared.

- If the step reads first, a takeover cannot write its generation until the step commits or rolls back.
  That includes the local handlers of the result. On SQL Server an update lock can coexist with the
  shared lock, but the write still needs an exclusive lock.
- If the takeover commits first, the old generation fails the check before touching the inbox row.
  Closing works the same way, clearing the generation after the writers have joined. Only then does
  the endpoint release the machine-local runner lock.
- Only creation, opening and closing write the runner row. They lock for update from the start.
  A journal step never upgrades its shared lock, so two steps cannot wait for each other to upgrade.

Completion still commits the result and the inbox mark together. A lost reply is settled under the same
two locks. Independent results may finish in either order. The sender and receiver still use their one
ordered delivery stream and the receiver still deduplicates on the original inbox identity.

[When three tries share two database connections](../../../../test/Compze.Tessaging.Specifications/AtLeastOnce/When_three_tries_share_two_database_connections.cs)
holds one completion open in a local handler. The other two must commit on the remaining connection
before the handler returns. With an update lock, one waited on the runner row and used up that connection.
The shared read uses [HOLDLOCK on SQL Server](https://learn.microsoft.com/en-us/sql/t-sql/queries/hints-transact-sql-table#holdlock)
and FOR SHARE on [PostgreSQL](https://www.postgresql.org/docs/current/explicit-locking.html#LOCKING-ROWS)
and [MySQL](https://dev.mysql.com/doc/refman/8.4/en/innodb-locking-reads.html).
