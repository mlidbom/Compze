# The Compze tevent delivery model

This document takes a developer who is new to Compze from zero to understanding how tevents are delivered —
what delivery guarantees exist, where each guarantee comes from, how publishing and subscribing work, and
what happens when a tevent crosses a process boundary. It is a companion to
[Tessaging](tessaging.md), which explains the paradigm the delivery machinery serves, and to
[Compze hosting](../../Compze.Hosting/dev_docs/hosting.md), which explains what an endpoint *is*; this
document explains how tevents travel between the code that publishes them and the handlers that receive them.

## The big picture

### Tevents, briefly

A tevent is a type-routed event: subscribers subscribe to a tevent *type*, and receive every published
tevent whose runtime type is assignable to it — `IUserImported : IUserRegistered : IUserEvent` means an
`IUserEvent` subscriber is notified of imports and registrations without either publisher or subscriber knowing
the other exists. Publishing is 1:N fan-out to unknown subscribers. (Tommands are the 1:1 opposite — one
sender, exactly one handler — and follow different rules; see [Tommands are different](#tommands-are-different).)

### The two orthogonal axes

Two independent questions decide how a tevent travels:

- **Remotability** — may this tevent leave the process at all?
- **Delivery guarantee** — what promise does its delivery make?

These are orthogonal by design. `IRemotableTevent` says only "may cross an endpoint boundary" and promises
nothing about how; the guarantees are separate markers (`IMustBeSentTransactionally`,
`IMustBeHandledTransactionally`) and tiers (`IAtMostOnceTessage`, `IExactlyOnceTessage`) layered on top.
Conflating the axes — assuming "crosses a boundary" implies "durable and transactional" — was the historical
mistake this model corrects.

### The one design rule

Everything below follows from a single rule:

> **A tevent's type states its delivery contract. The endpoint's wiring supplies the delivery legs. A
> subscription may only opt down — and only all the way.**

Unpacked:

- **The type is the contract.** Neither the publisher nor the subscriber picks a tevent's guarantee; the
  tevent's own interfaces declare it, and every delivery edge honors it. Publishing an `IExactlyOnceTevent`
  *means* exactly-once delivery to its default subscribers — there is no parameter that weakens it.
- **Wiring supplies the legs, and missing legs fail loud.** Which delivery mechanisms an endpoint has
  (outbox, inbox, best-effort transport) is composition. A tevent whose contract needs a leg the endpoint did
  not wire is a loud setup/publish error — never a silent downgrade. Silently degrading a durability
  guarantee is data loss dressed as success.
- **Subscriptions opt down binarily or not at all.** A subscription either takes the tevent's full declared
  guarantee (the default) or opts all the way out to *observation* (the escape hatch, below). There is no
  menu of intermediate levels — deliberately: the only reason to want less than the declared guarantee is to
  shed cost, and any intermediate tier (say, dedup-without-durability) still needs the inbox's store to
  dedup, so it saves nothing. Full guarantee and free observation span the entire cost/guarantee frontier.

## The delivery ladder

Every (tevent, subscriber) edge lands on one of four rungs. Each rung is the one above it minus exactly one
property:

| Rung | What it is | Loses vs. the rung above |
|---|---|---|
| **Participation** | In-process, synchronous, in the *publisher's* transaction. A handler failure aborts the publish itself. | — (the strongest thing there is) |
| **Exactly-once** | Durable (outbox → inbox), handler in its *own* transaction, deduped, retried while it fails for as long as the endpoint's `RetryPolicy` allows. | Participation in the publisher's transaction |
| **Best-effort** | Across the wire, handler in its *own* transaction. No store, no dedup, no retry. | Guaranteed arrival |
| **Observation** | Committed facts only, off-thread, per-observer FIFO, no transaction. | Transactional handling |

Which rung an edge lands on:

- **Participation** is automatic for every local subscriber — it is what in-process delivery *is*.
- **Exactly-once vs. best-effort** is decided by the tevent's type: `IExactlyOnceTevent` travels the durable
  pipeline; a remotable tevent that is not exactly-once travels best-effort. The subscriber does not choose.
- **Observation** is the one subscription-side choice: the escape hatch drops any subscriber to this rung,
  whatever the tevent's type.

**Exactly-once delivery uses the known peers**: an exactly-once tevent's receivers are the peers whose
stored advertisement subscribes to it (the peer registry — see [peers](peers.md)), never
the connections that happen to be live at publish time. A subscribing peer that is down when the tevent is
published receives it on its return. A peer that the endpoint requires, and hasn't discovered since it started, gets every
tevent stored for it, until its advertisement says which it subscribes to:
[holding exactly-once tevents for required peers](holding-exactly-once-tevents-for-required-peers.md).

Note that **best-effort still means transactional handlers**. A projection updating from a best-effort tevent
wants its *own* writes to be atomic; that is handler correctness, not a delivery guarantee, and the two must
not be conflated. Best-effort delivery drops guaranteed *arrival*; the handler still executes in its own scope
and transaction (the same shape as Typermedia's handler execution, which also pairs no-delivery-guarantees
with transactional handler execution). Only observation runs without a transaction.

## The tevent type hierarchy: contracts, not mechanisms

Defined in `Compze.Tessaging.Abstractions` (`_TessageTypes..Interfaces.cs`):

- **`ITevent`** — a type-routed event. By itself: participation only; never leaves the process.
- **`IRemotableTevent : ITevent`** — may cross endpoint boundaries; promises nothing further. **This is the
  best-effort tier.** There is deliberately no `IBestEffortTevent` marker: "best-effort" names the delivery
  *mechanism*, and putting a mechanism's name into a tessage type would re-entangle the two axes the model
  separates. A plain `IRemotableTevent` and "delivered best-effort" are the same statement made once.
- **`IExactlyOnceTevent : IRemotableTevent, IExactlyOnceTessage`** — guaranteed arrival: sent
  transactionally through the outbox, handled transactionally through the inbox, deduped by its
  `IAtMostOnceTessage` `Id`, retried while its handling fails, for as long as the receiving endpoint's
  `RetryPolicy` allows (see "Failing to *handle*" under [Ordering](#ordering)).
- The markers underneath: `IMustBeSentTransactionally` (the send joins a transaction — requires the outbox),
  `IMustBeHandledTransactionally` (dedup/handling is atomic with the handler's effects — requires the
  inbox), and `IAtMostOnceTessage` (carries the `TessageId` infrastructure dedups on). At-most-once
  constrains only *handling*: an `IAtMostOnceTessage` may be *sent* best-effort, carrying its `Id`, and the
  receiver's dedup still guarantees ≤1 handling — the UI double-click case.

### The publisher-identifying wrapper carries identity, nothing else

Every tevent is wrapped in `IPublisherTevent<out TTevent>` before routing (routing matches on the
wrapper type; covariance makes a wrapper assignable to the wrapper-of every type its inner is assignable
to — see the routing model in `src/TODO/type-assignability-routing-and-publisher-identifying-tevents.md`).
The wrapper carries **only publisher identity**. It declares no delivery-guarantee interfaces of its own:

- The guarantee is read off the *inner* tevent through covariance — a wrapper whose inner is exactly-once is
  an `IPublisherTevent<IExactlyOnceTevent>`, and that is what the outbox and router demand.
- The dedup identity is the inner tevent's `Id`, extracted once where the type is statically known (the
  outbox entry) and carried as transport-envelope data from there on.

One concept, one home: the tevent owns its guarantee, the wrapper owns publisher identity, the envelope owns
the dedup key.

## Publishing

There are two ways to publish, distinguished by the caller's relationship to a **unit of work** — one scope
paired with one ambient transaction, begun and completed together (see
[the unit of work's document in Compze.Infrastructure](https://github.com/mlidbom/Compze.Infrastructure/blob/main/src/Compze.UnitOfWork/dev_docs/unit-of-work.md)). Code inside one publishes through the
unit-of-work publisher, which joins it; code outside any publishes through the independent publisher, which
gives each publish its own. The same duality repeats across the application-facing interfaces:
`IUnitOfWorkTommandSender`/`IIndependentTommandSender` for sending tommands, and
`ILocalTypermediaNavigatorSession`/`IIndependentLocalTypermediaNavigator` for navigating the local
typermedia API.

### `IUnitOfWorkTeventPublisher` — publish within the caller's unit of work

```csharp
public interface IUnitOfWorkTeventPublisher
{
   void Publish(ITevent tevent);        //every kind, running only participation handlers registered synchronously
   Task PublishAsync(ITevent tevent);   //every kind, running participation handlers of either form
}
```

Tevent-only, scoped, and the single fan-out point: it routes each tevent by the guarantee interfaces the
tevent's type declares:

- always → in-process delivery to this process's handlers, inline in the caller's transaction (participation);
- `IExactlyOnceTevent` → also the outbox (durable, delivered on commit);
- `IRemotableTevent` but not `IExactlyOnceTevent` → also the best-effort transport (best-effort, delivered on
  commit);
- not `IRemotableTevent` → local only.

Both forms serve every kind, and differ only in synchrony: `PublishAsync` awaits participation, while
`Publish` runs only participation handlers registered in their synchronous form, rejecting the publish before any handler runs when one was registered asynchronously and pointing at
`PublishAsync`. A taggregate publishes with `Publish`. Neither writes an exactly-once
tevent's durable outbox rows: the outbox writes them just before the unit of work commits (see [Ordering](#ordering)).
An asynchronous unit of work, one that `ExecuteUnitOfWorkAsync` runs, awaits those writes just before it commits,
without blocking a thread, so callers awaiting several such units of work together have them run together. Any
other unit of work writes them with synchronous commands, as it prepares to commit.

It requires and honors the ambient transaction. Required: publishing with none present throws — there is no
unit of work to publish within, and the independent publisher is the interface for such callers. Honored: both
remote legs deliver on commit, so a rolled-back transaction never leaks a tevent — for the best-effort leg
that is "sent-on-commit without durability", not "sent transactionally". It auto-wraps a tevent published
without a publisher-identifying wrapper.

What this shape buys:

- **Anything can publish.** A service raising a best-effort monitoring signal, code with no taggregate in sight:
  same one interface. A taggregate store publishes its taggregates' tevents through it too: the store is a client of
  publishing, not its owner. Tessaging knows nothing of taggregates. That only a taggregate publishes its own tevents is
  Compze.Teventive's rule, which its analyzer warns of breaking: CompzeTeventive0007 (a taggregate's tevent is published
  from outside the taggregate).
- **Exactly-once is decoupled from the tevent store.** It requires only an ambient transaction (asserted)
  plus the outbox — the outbox row joins whatever transaction is present. Committing domain state and the
  tevent atomically is what the store *uses* this for, not what publishing *is*.
- **No publication mode.** Whether a tevent crosses the wire, and under which guarantee, is a property of
  the tevent's type — not an endpoint-wide mode declared once. An endpoint has one `IUnitOfWorkTeventPublisher`;
  which legs stand behind it is wiring, and a tevent needing an unwired leg fails loud.

### `IIndependentTeventPublisher` — publish as your own unit of work

The independent counterpart, for code that runs outside any unit of work — application code with no ambient
scope or transaction. A root-resolvable singleton, so a plain application class takes it as an ordinary
constructor dependency; each publish runs as its own unit of work around the unit-of-work publisher,
committed when the call (or the awaited `PublishAsync`) completes — with the same sync/async split.

Independence is asserted, not assumed — safety lives in asserts, not names: called from within an ambient
transaction it throws, because `TransactionScopeOption.Required` would silently *join* that transaction and
the publish would not stand alone. Inside a unit of work, publish through `IUnitOfWorkTeventPublisher`.

Before this interface existed, every outside-the-pipeline caller hand-built the unit of work from container
primitives — `ExecuteInIsolatedScope(scope => scope.Resolve<ITeventPublisher>().Publish(fact))` — forcing
application code to speak container language to say one domain verb.

### No publish-side escape hatch, deliberately

There is no "publish ignoring my transaction" interface: no real consumer for one exists — the imaginable
client would be tracing/monitoring infrastructure that must emit *now* regardless of the surrounding
transaction's fate — and without a consumer to arbitrate them, its correct semantics are contested (deliver
in the caller's scope under suppression vs. as its own unit of work; whether an
`IMustBeSentTransactionally` tevent may pass at all). A type for it would imply a settled abstraction that
does not exist.

A caller that genuinely needs the behavior composes it explicitly — suppress the ambient transaction and
publish through `IIndependentTeventPublisher`, whose no-ambient-transaction assert passes under
suppression — stating "this publish deliberately escapes my transaction's fate" at the call site. If a real
need materializes, its requirements design the abstraction.

## Subscribing

### Default: the tevent's declared guarantee

Registering a handler (`ForTevent<TTevent>(...)`) says only "this endpoint understands these tevents". The
delivery guarantee comes from each arriving tevent's type — the subscriber never picks it:

- a local publish → participation (synchronous, publisher's transaction);
- an arriving `IExactlyOnceTevent` → through the inbox: admitted in stream order on arrival, registered
  durably, handled in its own transaction under a row-level handling claim, retried while it fails. The
  sender is acknowledged at admission, so a hard crash between admission and handler-commit gets no
  redelivery — the inbox's recovery scan at endpoint start re-enqueues every admitted but unhandled tessage,
  which is what makes acknowledged mean will-be-handled across crashes;
- an arriving best-effort tevent → direct dispatch in a unit of work of its own — atomic handler writes, but
  no dedup and no retry.

### `ObserveTevents` — observation

The one subscription-side choice: opt a handler all the way down to observation — watching, never
participating. Where the default registration delivers under the arriving tevent type's full guarantee, an
`ObserveTevents` observer stands outside the consistency model: it joins no transaction and its fate touches
no execution.

The observation contract — the fine print a subscriber accepts by dropping to this rung:

- **Committed facts only.** A locally published tevent is queued for its observers when its publishing unit
  of work commits — a rolled-back publish is never observed, because an observer must never watch an
  execution that never happened. An arriving tevent is queued on arrival: it is already a committed fact on
  its publisher. (For an exactly-once arrival that is the moment the inbox registers it, after dedup and
  before transactional processing; the *local handling's* later fate is a separate execution the observer
  deliberately ignores.)
- **Off-thread, isolated in both directions.** Dispatch runs on the engine's `TeventObservationDispatcher`,
  never on the publisher's or the transport's thread: an observer's failure never fails the caller, and an
  observer's latency never blocks it.
- **Per-observer FIFO, in commit order.** Each observer has its own dispatch queue, so an observing read model
  sees tevents in the order they were committed — locally, the order their units of work committed, and within
  one, publish order; remotely, arrival order — while a slow observer delays only itself. A unit of work takes
  its place in each observer's queue as it prepares to commit, after every lock it takes and before it
  releases any, and its tevents are dispatched once it has committed; one that rolls back has its places
  withdrawn. Its commit hooks would be too late: a unit of work that waited for its lock may have committed,
  and run its hooks, first. Tevents a participation handler publishes in response to another are observed
  after their cause.
- **A dynamic observer gets every commit under way.** A unit of work's commit is under way from when it takes
  its places until its transaction has completed. A dynamic observer created meanwhile takes a place for each
  such unit of work, in the order they took theirs, under the lock they take them under, so it observes every
  unit of work that commits after `ObserveTevents` returns. What it misses committed before, with its changes
  made, so a read made after `ObserveTevents` returns sees them: "observe, then read" loses nothing.
- **At most once, never duplicates.** The exactly-once path queues observers only on first registration, so
  the inbox's dedup shields observers too; the best-effort path delivers at most once by nature.
- **Ordering relative to transactional handlers is unspecified.** Observation is queued at commit/arrival and
  dispatched in its own time; the transactional handlers run when their pipeline schedules them. Races are
  possible.
- **A throwing observer is reported, never retried** — surfaced through the background-exception reporter
  (production logs loud; the testing host's disposal rethrows), not swallowed, not redelivered.
- **Never discarded.** The testing host's wait for no tessages in flight covers the observation queues — a test cannot pass
  with observation work in flight — and an endpoint's disposal drains them (after listening stops, while the
  container still serves the observers their scopes). A plain container's asynchronous disposal stops its engine first,
  while it still begins scopes. Synchronous disposal requires that stop to have finished already.
  A generic host given the container through Compze's service provider factories disposes it asynchronously.
  Only the underlying container's service provider, disposed directly, bypasses that: the queues are then dropped, and
  the disposal throws, saying how many observations.

Administration tevents (`IAdministrationTevent`) are outside this ladder: Compze publishes them about an endpoint
itself, they may report a unit of work that rolled back, a full queue drops them and says so, and they are observed
only through `ObserveAdministrationTevents`, never through `ObserveTevents`. See
[the administration bus's design](TODO/tessaging-administration-bus.md), section 3.

### Wiring rules — loud failure, one direction

- A subscription demanding *more* than the endpoint can deliver fails at setup: a subscription to an
  `IExactlyOnceTevent` — either kind — or an `IExactlyOnceTommand` handler on an endpoint with no inbox wired
  is an error. Observation is no exception, even though its dispatch needs no machinery: an observation
  subscription joins the advertisement, and observing a remote exactly-once tevent still requires *receiving*
  it exactly-once — the dedup shield the observation contract promises IS the inbox's. An endpoint that
  cannot honor a guarantee must not advertise for it.
- The advertisement asserts its own soundness at composition: every advertised type must be one the peers'
  routers can serve (tevent subscriptions as wrapper-of-remotable types; tommands exactly-once only) —
  anything else fails loud instead of becoming a silently dead subscription — and the routers assert the
  same contract again, route by route.
- The reverse never fails: an endpoint with the full durable pipeline still delivers a best-effort tevent
  under its declared contract. Capability above the contract is simply unused. And zero wired remote legs is
  the deliberately local composition — the engine with no endpoint — where participation serves every
  subscriber that exists.
- The dynamic remainder fails loud at receive: a *wide* subscription (say, to a plain `ITevent` interface)
  can match a remote publisher's exactly-once tevent no setup-time rule could see. Arriving exactly-once
  traffic on an endpoint without the inbox is rejected — the request fails on the sender and the tessage stays
  safely undelivered in the sender's outbox — never silently downgraded.

## Ordering

> **Tevents sent to a given endpoint are delivered in the order they were sent. We never reorder what we
> send.**

On the exactly-once rung the order is enforced by construction, at both ends of the pair's delivery stream:

- **The sender assigns each tessage its delivery stream sequence number once the transaction that saved it
  has committed.** A unit of work writes its rows with no number, just before it commits: an asynchronous one in
  the asynchronous writes it awaits just before it commits (`AsyncWorkBeforeCommit`), any other as it prepares to
  commit (`Outbox.UnitOfWorkBatch`). It takes no lock another unit of work waits for, so units of work that
  publish or send to the same receiver commit side by side. The outbox's numbering (`Outbox.Numbering`) then gives
  the committed rows their numbers, round by round, one round at a time across the endpoint's processes, in the
  order the rows were written, from a per-receiver counter row. So a unit of work that committed before another
  wrote its rows comes before it in every stream, two whose commits overlapped come in either order, the same in
  every stream they share, and a row that commits late is never skipped: it has no number until a round finds it.
  The design and its proof: [how the outbox numbers each pair's tessages](how-the-outbox-numbers-each-pairs-tessages.md). The connection's
  send queue is keyed by that sequence number: the loop always leads with the lowest-sequenced undelivered tessage, one exchange in flight
  per destination, never looking past it until it is delivered and acknowledged.
- **The sender delivers queued tessages in one exchange.** An exchange carries the run of consecutive sequence
  numbers at the head of the queue, up to 100 tessages or a million characters of their bodies, and always at
  least the head. A gap ends the batch, for example when a numbered row was stranded.
  A tessage that finds the stream free goes alone at once. Under load a batch holds what arrived during the
  previous exchange. The head declares the predecessor its rows identify. Each later tessage declares the
  one before it, since no row lies between consecutive sequence numbers. Once the receiver acknowledges
  the batch, the sender marks its ids received for that receiver in one update. A batch carries the queued tessages
  in one round trip without requiring several exchanges in flight.
- **The receiver's inbox admits only in stream order.** Each delivery attempt declares its predecessor —
  the pair's previous still-deliverable-or-received stream member, freshly computed from the sender's durable
  dispatching rows, so a hole punched by sender-side stranding (an undelivered tessage whose type the
  receiver's updated advertisement no longer includes), or by someone deleting undelivered rows (with the SQL that a
  `PendingTessageTypesGoneException` gives for tessages whose type is gone), is
  crossed exactly when the rows say it is real. The inbox admits a tessage iff the pair's admission high-water
  mark equals that declared predecessor; a tessage at or below the mark is acknowledged as a redelivered
  duplicate, and the inbox rejects anything else. The sender retries, restoring the stream by leading
  with the missing predecessor. The inbox checks every link, then admits the new suffix in one database
  command. Once one tessage is admitted, the next declares it. So it either
  admits the whole batch apart from duplicates at its start or rejects it whole. The new rows and the advance
  of the mark commit together.
  A rejection reports the receiver's high-water mark to the sender. A mark above the predecessor the sender declared
  names a tessage the receiver admitted whose delivery the sender never recorded, since its acknowledgement was
  lost to a crash or a broken connection, and which the sender won't send again. Without what follows, the sender would
  declare the same predecessor at every attempt, and the stream would stop for good:
  - **The sender stranded it:** the receiver came back with an advertisement that no longer takes its type. The sender
    records it as received, which it was, and its next attempt declares it. Of a stranded batch the receiver admitted,
    only that last tessage is recorded so: the sender can't distinguish the others from stranded rows it never delivered,
    and they stay recorded as stranded.
  - **The sender has no row there:** someone deleted it. The sender logs a warning, and its next attempts to deliver the
    rejected tessage declare the position the receiver reported (`ExactlyOnceDeliveryStream.UnrecordedAdmission`). It accepts
    only that: a position the receiver itself reported, between the declared predecessor and the rejected tessage, with no
    row at it, and for that tessage alone, so that nothing of it is left once the tessage is delivered. The order holds,
    since the receiver still admits only what declares its own mark, and no tessage gets a number between the two later:
    numbers only count up.

  A mark at or above the rejected tessage is impossible, and stops the endpoint: the receiver never rejects what it has. A
  mark below the declared predecessor is retried, backing off, as any delivery that the receiver rejects.
- **The inbox takes a pair's tessages into its handling order, and its observers' queues, in the order it
  admitted them.** It registers one exchange of a sender at a time, in the sender's turn: from before its
  tessages are saved until they have taken their places. A redelivery that arrives meanwhile, such as on a new
  connection after the first one broke, waits for its turn, so it is acknowledged as a duplicate only once the
  tessages it repeats have their places, and the successors the sender then delivers take their places behind them.

Per rung:

- **Exactly-once: order also survives a sender restart.** Recovery reloads the undelivered backlog into the
  sequence-keyed send queue — re-establishing head-of-line on the oldest undelivered tessage — and the inbox
  admission rule holds regardless.
- **Best-effort: in order, across the subscriber's downtime.** Every known subscriber has an in-memory
  queue on the publisher that outlives connections: tevents published while the subscriber is down accumulate
  in publish order and its next connection drains them on its return — queue-while-down (see
  [peers](peers.md)). A delivery failure *pauses* the stream whole:
  the one tevent in flight at the failure is dropped, loudly — without receiver dedup a re-send could
  duplicate it, and nothing on this tier is ever re-sent — while everything queued behind it stays queued in
  order, resuming when the peer responds to a tessage-free probe or reconnects. There is never a silent
  mid-stream skip that would deliver 54 after dropping 53: the tier's loss surface is exactly that single
  in-flight tevent, a publisher crash (memory is memory), and queue overflow (10,000 tevents per peer; the
  overflowing publish fails loud, naming the peer and the bound). The per-peer opt-down is the
  `DoNotQueueTeventsFor` declaration on the endpoint's composition surface: a peer with offline queueing
  disabled receives tevents only while connected — ephemerality is a property of the
  relationship, and every peer not declared gets queue-while-down. On the receive side, the acknowledgement
  is written after the handlers execute, so one tevent in flight preserves *handling* in send order too.
  A publish takes its place in each subscriber's queue as its unit of work prepares to commit, after every
  lock it takes, and is delivered once it has committed: the queue holds tevents in the order their units of
  work committed, whichever ran its commit hooks first.
- **Best-effort: in order across the publisher's instances too.** The queue is the publisher instance's, so a new
  instance (a restart, a handover to another process) has a new queue and a new connection. Each best-effort tevent
  names its publisher instance on the wire, and the subscriber handles one instance of a publisher at a time: a newer
  instance's tevents and start notices wait until it has finished with the previous instance — its one tevent in
  flight handled, or its connection ended, or ten seconds passed — and what the previous instance delivers after that
  is dropped. Which instance is newer is decided by when each started, never by arrival
  (`DeliveringPublisherInstances`; walked through in
  [best-effort delivery across a publisher's instances](best-effort-delivery-across-a-publishers-instances.md)).
- **Receive side: failing to *receive* is fatal.** An endpoint that cannot register an arriving guaranteed
  tevent in its inbox has a fatal bug — the system goes down rather than lose the tevent. Failing to
  *handle* (handler exceptions, retries exhausted) is a separate concern with its own policy.
- **Failing to *handle*: the inbox preserves order until it marks a tessage failed.** The inbox handles its
  exactly-once tessages one at a time, in admission order, so a tessage whose handling fails blocks the queue:
  it is retried — a few immediate attempts, then a delay growing from a second to a minute — and nothing
  behind it is handled meanwhile. When its *failing duration* — how long its handling has been failing while the
  endpoint runs and can reach its database, recorded with each failed handling attempt, so it carries across restarts —
  reaches the endpoint's declared `RetryPolicy` (giving up after 5 minutes by default), it is marked failed and the
  endpoint goes on with the tessages behind it. Marking failed is the only point where the order is given
  up, and it is recorded on the tessage's inbox row; `RetryPolicy.RetryForever` never gives it up.
  Retrying a failed tessage later, by an administrator, handles it out of order: see the next point. A handling attempt counts only when the endpoint could record it: when the
  endpoint's own database is unreachable, it is the endpoint failing, not the tessage, so the tessage waits
  in the same position and the time doesn't count. Stopping the endpoint ends a retry delay and
  stops handling before the process lock is released: the queued tessage and those behind it are left
  UnHandled, and the recovery scan at the next start re-enqueues them in admission order. A stop whose token
  is cancelled (`IEndpoint.StopAsync(CancellationToken)`) stops handling at once, in whichever phase it is,
  and cancels the token passed to the running handlers. A handling attempt that fails once handling has
  stopped doesn't count, and its tessage is left UnHandled the same way.
- **Retrying a failed tessage handles it exactly once, out of order.** An administrator's retry (`FailedTessageResource.Retry`) is
  one conditional update from `Failed` to `UnHandled`, with the failing duration back to zero. The update that changed the
  row then reads the row's type and body, which never change, and the inbox enqueues the tessage as any other: at the end
  of the queue for `HandlingOrder.Ordered`, dispatched as soon as it is ready for `HandlingOrder.Unordered`.
  - **Exactly once, by construction:** a row marked failed was never handled successfully, since every handling attempt's
    unit of work rolled back. The claim still requires `UnHandled`, and the claim, the handler's work and the success mark
    still commit together.
  - **Two retries at once,** or one delivered twice: only the update that changes the row enqueues the tessage. The other
    finds nothing marked failed and does nothing.
  - **The window between marking failed and releasing, closed by construction:** the inbox marks a tessage failed in the
    database, then releases it from its ready queue. So the changes of a failed mark take turns, each with the change of the
    queue that goes with it (`Coordinator.MarkFailedExclusivelyAsync` and `RetryExclusivelyAsync`). A retry that finds the
    ready queue holding the tessage, as while a handling attempt runs, does nothing, without touching the row.
  - **Out of order:** marking failed gave up the tessage's place in its pair's order, and a retry handles it after whatever
    the pair's later tessages have reached. The pair's admission is untouched: the high-water mark never moves back, so the
    sender's stream goes on.
  - **Crash windows:** before the commit, the tessage is still failed and nothing is lost. After the commit and before the
    enqueue, the row is `UnHandled`, and the next start's recovery scan enqueues it.
  - **Bound to its endpoint:** a failed tessage stays with the endpoint whose inbox admitted it, as an outbox row stays with
    its receiver. A `Retry` taken before a restart reaches the endpoint's next process, which has the same `EndpointId`.
- **A handler registration can select unordered handling.** Every handler registration the inbox serves accepts a
  `HandlingOrder`. The default, `HandlingOrder.Ordered`, processes the queue one tessage at a time as described above.
  `HandlingOrder.Unordered` lets the inbox dispatch a tessage as soon as it is ready, alongside any other tessage.
  The inbox runs up to 20 handling attempts at once, regardless of order. A tessage waiting for a retry uses none of
  the 20 slots, so the delay itself consumes no capacity. Once its delay ends, the retry gets one of the 20 slots
  before the inbox dispatches another queued tessage. It waits for capacity if 20 attempts are running.
  The inbox looks up the handling order in the handler map when it enqueues a tessage, including during recovery.
  A tevent is unordered only if every participation handler it runs is unordered. With no handlers it is ordered,
  since observers see tevents in the order in which handling commits. Admission remains once, in stream order per pair.
  An unordered tessage that repeatedly fails blocks nothing and is marked failed when the retry policy gives up.
  The queue dispatches an ordered tessage only when no other tessage it must stay in order with is executing or
  ahead of it. This covers every other ordered tessage unless the endpoint declares an ordering partitioner. In that
  case it covers ordered tessages in the same partition and those for which the partitioner returns null
  ([handling in order per key](DONE/handling-in-order-per-key.md)). The endpoint queues its own tessages separately
  behind a self-send whose sender hasn't committed if they must stay in order with it. No other stream waits for them.
  The drain also waits for unordered tessages, even while an ordered tessage awaits a retry. The inbox holds the
  tessages of an offline ordering partition outside the queue in their original order. While held, they aren't in
  flight and no other tessage waits for them. When the partition comes back online, they rejoin the end of the queue.
- **The handling transaction's timeout: a handler's registration may choose it.** Every unit of work's
  transaction times out after `TransactionScopeBX.DefaultTimeout`, 45 seconds, a backstop for a wedged thread.
  Every handler verb the inbox serves takes a `transactionTimeout`, which the inbox's unit of work for the
  handling gets instead: the longest of a tevent's handlers', the default counting for one that chose none. A
  timeout above `TransactionManager.MaximumTimeout`, which .NET would silently shorten, explodes at
  registration. The timed-out transaction rolls back the claim with the handler's work, so the handling attempt fails
  and counts like any other failed attempt. A handler running in its sender's or publisher's unit of work runs within
  that one's timeout.

## Tommands are different

Tommands are 1:1 — one sender, exactly one handler — and there the type dictates *everything*, with no
subscription-side election at all: an `IExactlyOnceTommand`'s type is its delivery contract (exactly-once,
transactional, asynchronous), sent through `IUnitOfWorkTommandSender.SendAsync`, or its synchronous `Send`,
which takes the same three paths below on the calling thread. A tommand whose handler is
in the sender's own handler map never touches delivery machinery at all: it executes inline, in the sender's
execution — exactly-once by construction, per the consistency law (see
[Tessaging](tessaging.md)). Unless its handler is deferred: then the endpoint admits it to its own inbox in
the sender's transaction just before it commits, advancing the endpoint's stream to itself, a row of the
inbox's admissions table whose lock makes the sends to the endpoint itself commit one after another, and handles it in an execution
of its own once the sender has committed, in the order the senders committed unless the handler is
registered for unordered handling (see [Ordering](#ordering)). A tommand whose handler lives elsewhere binds to its one
specific receiver at send time — the live handler when one is connected, otherwise the sole known peer
whose advertisement handles the type (see [peers](peers.md)) — so a
known-but-down handler receives the tommand on its return without the send exploding, while every tessage
between a sender and a receiver rides that pair's single ordered, receiver-deduped delivery stream:
exactly-once in-order holds by construction. An in-flight tommand therefore never delivers to a blue/green
successor — it waits for its own endpoint — while new sends bind to the live successor. The synchronous local request has its own
truthful home in Typermedia's strictly-local tommand — see
[Compze hosting](../../Compze.Hosting/dev_docs/hosting.md). The subscription-side opt-down and the
best-effort tier described in this document are tevent concepts: they exist because tevent publishing is
decoupled 1:N fan-out, where the publisher must not decide the durability needs of subscribers it does not
know.
