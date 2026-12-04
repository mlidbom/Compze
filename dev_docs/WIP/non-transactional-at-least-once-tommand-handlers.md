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

Design proposal for Magnus's handler registration on `8af19babb6f64cf1a21602a7a59dd802`. The current deferred
handler design explains why putting a long action inside today's handling transaction ties up the connection.
[Current delivery guarantees](../../src/Compze.Tessaging/_docs/delivery-guarantees.md) · [Deferred handlers and self-admission](../../src/Compze.Tessaging/dev_docs/DONE/durable-multi-step-work-on-one-endpoint.md)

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

Following `RegisterDeferredTommandHandlers`, the exactly-once endpoint declaration gets
`RegisterNonTransactionalAtLeastOnceTommandHandlers`, and its builder gets the corresponding registration callback.
Only this tier owns a durable inbox. The registration has two delegate forms. This sketch omits factory bodies
and spells out the shared types once.

```csharp
public interface INonTransactionalAtLeastOnceTommandHandlerRegistrar
{
    void ForTommand<TTommand>(
        Func<TTommand, ITommandAttempt, IScopeFactory, CancellationToken, IReadOnlyList<IAtLeastOnceTessage>> handler,
        Func<TTommand, IFailedTommandAttempt, ITommandRetryDecision> retryPolicy,
        TimeSpan attemptTimeout, int maximumConcurrentAttempts) where TTommand : IAtLeastOnceTommand;

    void ForTommand<TTommand>(
        Func<TTommand, ITommandAttempt, IScopeFactory, CancellationToken, Task<IReadOnlyList<IAtLeastOnceTessage>>> handler,
        Func<TTommand, IFailedTommandAttempt, ITommandRetryDecision> retryPolicy,
        TimeSpan attemptTimeout, int maximumConcurrentAttempts) where TTommand : IAtLeastOnceTommand;
}

public interface ITommandAttempt
{
    long Number { get; }
    long? PreviousAttemptWithoutOutcome { get; }
}

public interface IFailedTommandAttempt
{
    long Number { get; }
    int FailedTries { get; }
    HandlingFailure Failure { get; }
    bool TimedOut { get; }
}

// Static factories on ITommandRetryDecision
ITommandRetryDecision.RetryAfter(TimeSpan delay)
ITommandRetryDecision.GiveUp(IReadOnlyList<IAtLeastOnceTessage> tessages)
```

For example, the tooling can register its synchronous step and choose its own retry budget.

```csharp
handle.ForTommand<TakeTheStartStep>(
    TakeTheStartStepOnThisThread,
    (step, failed) => failed.FailedTries < 3 && CanRetryTheStart(failed)
        ? ITommandRetryDecision.RetryAfter(TimeSpan.FromMinutes(1))
        : ITommandRetryDecision.GiveUp([new StartStepNeedsAttention(step.StartId, failed.Failure.Message)]),
    attemptTimeout: TimeSpan.FromMinutes(2),
    maximumConcurrentAttempts: 4);
```

* **Identity.** The tommand's `TessageId` is stable across runs. Its pair with `Number`, starting at one, identifies this particular
  attempt. A host that deduplicates requests needs the stable step key across attempts. A host that supports
  looking up individual attempts can also use the preceding attempt number. In either case a retry checks what
  happened, including when a previous run threw after making its outside change.
* **Result.** Return zero or more `IExactlyOnceTevent`s to publish or `IAtLeastOnceTommand`s to send. These
  share the existing `IAtLeastOnceTessage`. Validate that each item belongs to exactly one supported kind and
  has an identity before dispatch. Ordinary best-effort tevents and Typermedia calls cannot be returned as
  guaranteed outcomes. Traverse the supplied list in order without sorting. The caller hands it over at return.
  An output tommand's own contract governs its handling. Remote tevents follow remembered subscriptions, and
  local tevent handlers participate in the completion transaction as usual.
* **Execution.** Call the synchronous delegate on a dedicated thread for its entire invocation. A tooling step
  acquires, uses and releases its thread-owned typing claim there. Resume inbox completion on its worker after
  the call has joined. Invoke the asynchronous delegate normally and await its full task. The handler joins
  every action it owns before returning. A process it intentionally started can survive it and needs a receipt.
* **Short units of work.** `IScopeFactory` is the receiving endpoint's. For example, under its typing claim,
  the handler can use `ExecuteUnitOfWork` to commit `ItsRequestBegins`, close that scope, then ask the host.
  No run-wide `IUnitOfWorkResolver` is supplied. The application decides when its evidence becomes true. A
  short transaction opened for the marker must finish before the handler waits on outside work.
* **Limits.** Choose a positive, finite timeout and a positive concurrency limit per registration. Take capacity
  before claiming a row. A saturated registration leaves rows durable and allows other registrations and ordinary
  inbox traffic to progress. A sync run costs a thread, an async run can release its thread while awaiting.
  Both retain one place against their own registration until the invocation actually ends. Waiting for a retry
  or a child consumes none. `HandlingOrder.None` is intrinsic to this registration.

## What commits

Today's `TryHandleAsync` calls `TryClaimForHandlingAsync`, writes a provisional `MarkAsSucceededAsync`, and invokes
the handler inside one unit of work. On PostgreSQL the claim is a `SELECT … FOR UPDATE` on the unhandled row.
The new handler needs two separate commits on a successful run. Merely moving the invoke after today's success
mark would lose the work on a crash. [Current inbox handling](../../src/Compze.Tessaging/TessageBus/_private/Inbox/Inbox.HandlerExecutionEngine.Coordinator.QueuedTessage.cs)

| Durable state or transition | Who can do what next |
|---|---|
| Admitted, optionally awaiting a retry instant | The receiver has the original body, sender and identity. An eligible row whose registration has capacity can start. |
| Attempt began | Under proven ownership, lock the eligible row, check its state, advance the attempt number, record owner generation and start, then commit. Invoke only after confirming the commit. This records permission to run even if a crash precedes the first instruction. |
| Success | In a new unit of work, lock and match the original row, generation and attempt. Route the full returned list and mark succeeded atomically. A conditional update affecting no matching attempt cannot publish anything. |
| A try failed | After an exception, store `HandlingFailure`, the attempt number, failure time, timeout indication and incremented `FailedTries` once. The durable state now awaits a policy decision. A timed-out invocation must also be quiescent before work can resume. |
| Retry | Run the registered policy on the committed failure. For `RetryAfter`, store failure time plus the nonnegative delay and the decision against that attempt. On recovery an already-past instant is eligible immediately. The next claim advances the number. |
| Give up | In one new unit of work conditionally consume the pending decision, publish/send the returned tessages and mark the original failed. An empty result still records the failure. No automatic replay follows. |

Use the ordinary scoped publisher and sender in the completion unit of work. For a remote recipient the result
is a bound outbox row. A local ordinary tommand or tevent can run transactionally inline. A local deferred or
nontransactional tommand gets a durable self-admission. “Write the outputs to the outbox” alone would skip
participation and send local work down the wrong path. Participation belongs to the short completion and must
itself be short. Its failure rolls back **all** effects and the mark, including rows written for earlier outputs.
Today's terminal failure writer opens its own transaction. Introduce a write that joins this completion unit of
work. An administration notice fired after a separate failed mark cannot provide the guarantee.
[Existing outbox](../../src/Compze.Tessaging/TessageBus/_private/Outbox/Outbox..cs) · [Existing storage transactions](../../src/Compze.Tessaging/TessageBus/_private/Inbox/Inbox.TessageStorage.cs)

**Uncertain database acknowledgement.** Reacquire the specific row under a locking read after the old write has
settled. Match attempt and durable state. If success or failure committed, its outputs committed with it. If a
failed try or retry decision committed, resume at that phase without counting it again. If a live runner still
has the result of a rolled-back completion, retry that completion. If the process lost the result, recovery of
“attempt began” may require another outside run. A crash before any claim committed leaves a normal first try.
Endpoint/storage errors do not consume the handler's retry budget. Surface a broken completion or invalid policy
as an endpoint failure with the row recoverable. Never mark the input completed just to get past a failing output.

**Custom policy.** Call it outside a transaction, with persisted failure information. It must be repeatable and
side-effect free. A crash before its decision commits may call it again. Store the retry decision or atomically
commit its give-up outputs. A broken policy leaves the known failure awaiting a decision after repair. Use
`ITessageTryFailed` to log tries and `ITessageMarkedFailed` for administration. These observations can be missed
or repeated and do not advance a taggregate. This registration owns its policy. The existing endpoint-wide
`RetryPolicy` continues to govern ordered/transactional handlers, including the default five minutes of failing
time while the endpoint can reach its database. An explicit `RetryAfter` here records an absolute UTC due time
on the original tommand. The inbox uses the same private wait that the publishing endpoint uses for a scheduled
tevent. On waking, the inbox retries this tommand without publishing anything. [Shared inbox clock and wait](tevents-at-a-set-time.md)

## Proving the previous run ended

**Keep safety on a database disconnect and on a publish hand-over.** The existing endpoint process lock uses a
database session on server engines. That session can disappear while live application code still types on its
machine. An expired heartbeat, an elapsed timeout, a new SQL generation or a cancelled token cannot prove the
old delegate has returned. A generation prevents stale database writes. It cannot stop a keystroke.

Recommend one OS-owned `IProcessLock` for this endpoint's nontransactional execution on the same machine, shared
by its registrations. One hold covers all its active delegates, including their cancellation cleanup. Keep its
lifetime independent of the database session. Use a stable, machine-local directory accessible across deployments
and process identities, with a persistent lock-domain identifier. The lock key includes the logical store and
`EndpointId`. Every successor must use the same lock namespace. A copied directory or a shared database alone
cannot certify that. [Endpoint process lock](../../src/Compze.Tessaging/_private/EndpointCatalog/EndpointProcessLock.cs) · [Machine-local process lock](../../src/Compze.Threading.Interprocess/IProcessLock.cs)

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

* **Stop cuts the run short.** Stop wins before a failure or completion is authorized. Signal the token, disregard
  a late return and keep “began” recoverable until the run actually ends. The next attempt gets a new number and
  the previous number to reconcile. The failed-try count stays unchanged. A hard crash with no durable outcome
  is likewise uncertain and does not manufacture a failed try. Repeated process deaths can therefore advance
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
3. The tooling aigent confirmed that today's places accept no idempotency key and offer no lookup by exact request.
   A host permits at most one live run. The watcher can recognize a known conversation, but attribution for a new
   aigent's first run after a lost reply is uncertain. In that case return a domain outcome asking for human
   attention rather than starting again on an assumption. Git can often answer a different question conclusively,
   such as whether the intended worktree still exists. Keep these decisions in the steps.
4. On success the handler returns the success tevent. On a safe transient block the custom policy retries after
   a delay. A permanent domain refusal can be returned as a domain outcome at once. For an unexpected error that
   exhausts its retries the policy returns the failure tevent. Its guaranteed delivery is what stops the operation
   for Magnus, even across a crash immediately after the failed mark.
5. A transactional handler loads the parent for update and matches the expected child and step. If still waiting,
   it records the outcome and sends the next step, or records a stopped operation, reason and the actions Magnus
   can take. A deadline or stale result finding another stage has no effect. Magnus can resume the stopped step
   by sending a **new tommand with a new identity** in the transaction that resumes the taggregate, or call off the
   operation. Keep the stable business key for any outside action that still needs reconciliation. The original
   failure and its domain outcome remain facts.

**Administration choice.** Today's `FailedTessage.Retry` can reopen a failed row. For this handler, that would
allow a later success for the same tommand after its terminal failure tevent had already reached the parent.
Recommend an absent `Retry` action on this kind's failed resource (make it nullable), and enforce that rule at the
receiver even for a stale administration tommand. Domain resume creates a fresh request. Existing transactional
failures retain the action. An alternative is to allow explicit retry cycles and make every consumer distinguish
multiple terminal outcomes for one tommand. [Current failed resource](../../src/Compze.Tessaging/Administration/FailedTessage.cs)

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
| Application-owned durable worker | Can give the same guarantees if the consumer builds and verifies ownership, crash recovery, outbox atomicity and retry administration. The tooling would need those mechanisms across eight operation kinds. |

**Outside the design** are a workflow engine, compensating actions, distributed exactly-once external effects,
permanent attempt archives, guaranteed diagnostic log delivery and a general-purpose scheduler. Store only the
state required to recover the current step, its last failure and counters. No per-call policy or ownership work is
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
2. **Registration and execution.** A synchronous step takes and releases a thread-owned claim on its dedicated
   thread. An async step suspends and later commits. Flood one registration with more tommands than its limit.
   Measure peak active invocations from the handlers, prove a second registration and ordered traffic progress,
   and prove a timed-out live invocation still occupies capacity. Reject conflicting contracts at registration.
3. **Atomic result.** Return a local tevent and two remote outputs. Fail the completion using a throwing local
   participation handler after an earlier output was staged. No partial result commits. Resolve the cause and
   observe every output once. Repeat on the give-up path, including a transport or database fault that loses a
   commit acknowledgement. Assert the original failed resource and the parent's stopped stage agree.
4. **Crash and hand-over.** Kill a process after the external host accepted the step and before completion.
   Its successor sees a new attempt number and the exact missing outcome, adopts the one receipt and commits
   one result. Also exercise an ambiguous host and observe a visible stop. In a graceful/forced hand-over
   keep the old delegate alive past cancellation. Start the successor, then gate its external entry against
   the old invocation's exit. Assert zero overlap even after a timeout/DB-session disconnect. With a distinct
   lock domain and unclosed generation, observe refusal. With a cleanly closed generation, allow takeover.
5. **Retry and stop.** A stop during a gated run spends zero failed tries. A timed-out run spends exactly one.
   Test stop-first and timeout-first, including a late return, repeated restart during a delay, a policy that
   throws, and a crash between failure recording and policy decision. Move the endpoint's clock and observe
   exactly one eligible next attempt. An ordered barrier proceeds during the delay. A terminal failure survives
   another restart without repeating its domain tevent. Have Magnus's resume tommand start a fresh request.
6. **Order and identity.** Commit ordinary/long/ordinary to the same peer. Deliver again after deliberately
   losing the arrival reply. Record both ordinary effects in order, and the long step's one committed result.
   Reverse the completion order of two independent steps and check the receiver sees their outputs in that
   order. Replace the receiver with a different endpoint advertising the same type. Only reopening the original
   receiver's store may complete its outstanding step. Also cover local send rollback and a sender crash after
   commit. None of these specifications reads an inbox row to establish success.

## Implementation order and decisions

1. Specify the weaker tommand contract, registry compatibility, both sending paths and refusal to downgrade an
   `IExactlyOnceTommand`. Reuse the ordered transport stream and self-admission.
2. Implement the durable claim, regular and dedicated-thread invocation, atomic completion and bounded dispatch.
   Introduce ownership and hand-over with this increment, before making external execution available. Gate it
   with real process death, rollback and the single-connection specification.
3. Implement stop arbitration, elapsed time limits, durable failure decisions, the shared private due-time wait
   and atomic terminal failure. Verify uncertain acknowledgements and recovery across all SQL layers.
4. Run the reload end to end, including an unconfirmed start, a late deadline, a stopped stage and domain resume.
   Document the contracts and cost at their public entry points.

**Decisions for Magnus**

1. May a sender declare the weaker `IAtLeastOnceTommand` contract for these steps? I recommend it, to keep
   `IExactlyOnceTommand`'s promise of transactional handling.
2. Is automatic crash recovery within the same machine-local lock domain sufficient for the first release?
   I recommend yes. Moving an unclean owner across machines needs stronger fencing than Tessaging has today.
3. After the guaranteed terminal failure, should resume belong exclusively to the waiting domain operation?
   I recommend a new tommand on resume and keeping the old failed tommand terminal.
