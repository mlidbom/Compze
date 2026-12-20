# Asynchronous taggregates: how feasible, how complex

A study for topic `d12b15f352174d7d9a4d10891ce21e45`, 2026-12-03, on branch `async-taggregates-feasibility`. No product
code was written. It builds on the synchronous-publishing design being built on branch `synchronous-publishing`
(`src/Compze.Tessaging/dev_docs/WIP/synchronous-calls-run-only-synchronous-handlers.md`, topics
`1072e44eed7d471b9258b1dda96f180d` and `475f0f43cf5e4d8a8340058093a45a76`), and on the 2026-11-26 spike of asynchronous
local navigation and `GetForUpdateAsync` (`dev_docs/async-local-navigators.md`).

**Status: on the backlog.** Magnus, 2026-12-03, on the topic: "Keeping this on the backlog for now." Nothing here is
decided or built.

**Feasible, and smaller than "async versions of the hierarchy" sounds: no second hierarchy is needed. A taggregate's
publish has two halves. The *publish cascade* (applying the tevent, the taggregate's own tevent handlers, the tevents they
publish, and the invariant check) is in-memory domain logic and stays synchronous. Only the *delivery to observers* that follows it,
where the store writes the tevents and `TaggregateUnitOfWork.Dispatch` publishes them to the participation handlers, waits
on anything. Giving each publishing member an asynchronous form that awaits delivery to observers gives asynchronous participation
handlers in the publisher's transaction. Tessaging needs nothing new for it: the asynchronous publish it would await is
`IUnitOfWorkTeventPublisher.PublishAsync`, the very path "the one deliberate bridge" blocks on today, so exactly-once in
order holds by construction. About 9 to 14 agent-days, a guess.**

**A smaller step gives most of the benefit without making domain code asynchronous: a *before-commit handler*, a new,
explicitly registered kind of participation handler that runs asynchronously in the unit of work's transaction after the
unit of work's own code has returned, before it commits. Taggregates stay exactly as the synchronous-publishing design
leaves them. About 5 to 8 agent-days, a guess. It differs from what that design rejected in being opt-in: no existing
handler changes when it runs.**

Both need a *single-flow guard* (defined [below](#concurrency-the-new-hazard-and-the-single-flow-guard)), which async
units of work lack today too.

## Terms used here

The code's own terms, used as the code uses them:

- **Publish cascade:** what `Taggregate.PublishCore` runs at a publish: the tevent applied (`Apply`), then the
  taggregate's own tevent handlers (`TeventHandlers`, declared with `DeclareHandlers`), which may publish more tevents on
  it, each applied in turn, until none is left; then `AssertInvariants`. All in memory, synchronous.
- **Delivery to observers:** what follows the cascade, at the outermost publish only (`_reentrancyLevel == 0`):
  `Taggregate.DeliverPendingTevents` delivers each tevent of the ended cascade, in the order published, to the
  observers of `ITaggregate.TeventStream`. A store's session is such an observer. For each tevent, the tevent store
  writes it to its database (`TeventStoreSession.WriteAndDispatch`), and both stores then call
  `TaggregateUnitOfWork.Dispatch`, which publishes it through Tessaging's internal `ITaggregateTeventPublisher`, the
  same publication as `IUnitOfWorkTeventPublisher.Publish`, which rejects a taggregate's tevent: participation
  handlers, then the outbox for an exactly-once tevent.
- **Participation handler:** a tevent handler that runs inside the publisher's unit of work and transaction.

Coined here:

- **Option A, asynchronous publishing:** `PublishAsync` beside each publishing member of the hierarchy, which awaits
  delivery to observers.
- **Option B, before-commit handlers:** described [below](#option-b-before-commit-handlers).
- **Single-flow guard:** an assertion that a unit of work's taggregate operations nest and never overlap: one that starts
  from a flow forked off the unit of work, while another is in flight, fails at once.

## 1. What an asynchronous taggregate would mean, concretely (option A)

### What becomes asynchronous, and what must not

| Part | Becomes | Why |
|---|---|---|
| Appliers (`DeclareAppliers`) | **stays synchronous** | An applier that awaited would expose half-applied state to whatever ran meanwhile. |
| The taggregate's own tevent handlers (`DeclareHandlers`), the cascade | **stays synchronous** | They're domain logic that publishes more tevents on the same taggregate; the invariants are checked once the cascade ends. A nested publish at `_reentrancyLevel > 0` never delivers pending tevents, so nothing in the cascade waits. |
| `AssertInvariantsAreMet` | stays synchronous | Runs once the cascade ends, before the delivery to observers. |
| The delivery to observers | **asynchronous form added** | The only part that does I/O or runs participation handlers. |
| `Taggregate.Publish`, `TeventiveComponent.Publish`, `Tentity.Publish`, `Tentity.CollectionManager.AddByPublishing`, `SharedTomponent.Publish`, `SharedTentity.Publish`, `SharedTentityCollection.AddByPublishing`, and the internal `ITeventiveInternals.PublishInternal`, `ISharedTomponentInternals.PublishInternal`, `ISharedTomponentSlot.PublishInternal` | **each gets an asynchronous twin** | A part's publish reaches the root's; the root's outermost publish delivers pending tevents. |
| Creating a taggregate (`ITaggregateStoreUpdater.Create`) | stays synchronous | Since 2026-12-08 the store creates the empty taggregate and follows its `TeventStream` from the start, so its first publish delivers pending tevents as any other does: `Add`, `ITaggregate.Commit` and `_unCommittedTevents` are gone (compze-clock-is-timeprovider). |
| `GetForUpdateAsync`, `TryGetForUpdateAsync` | exist already | Built 2026-11-26. |
| `TaggregateUnitOfWork.Dispatch` | **`DispatchAsync` added** | Calls a `PublishAsync` added to the internal `ITaggregateTeventPublisher`, the same publication as `IUnitOfWorkTeventPublisher.PublishAsync`, which rejects a taggregate's tevent since 2026-12-10. |

So **the invariants hold at every await**: the only awaits are in the delivery to observers, which begins after the cascade has
ended and `AssertInvariants` has passed. A taggregate is never awaited on mid-change.

### A consumer's taggregate

```csharp
class Order : Taggregate<Order, IOrderTevent, OrderTevent, IOrderTevent<IOrderTevent>, OrderTevent<OrderTevent>>
{
   static readonly TeventRouting<Order, IOrderTevent> Appliers = DeclareAppliers(it => it
     .For<IOrderTevent.IPlaced>(static (order, placed) => order.WarehouseId = placed.WarehouseId)
     .For<IOrderTevent.IShipped>(static (order, _) => order.IsShipped = true));

   protected override TeventRouting TeventAppliers => Appliers;

   Order() {}

   public EntityId WarehouseId { get; private set; }
   public bool IsShipped { get; private set; }

   //Unchanged: a new order has no store yet, so its publish delivers no tevents. AddAsync dispatches its tevents.
   public static Order Place(EntityId warehouseId)
   {
      var order = new Order();
      order.Publish(new OrderTevent.Placed(EntityId.New(), warehouseId));
      return order;
   }

   //New: returns once Shipped is applied, the cascade has ended, the store has it, and every participation handler has run,
   //in this unit of work's transaction. The handlers may await.
   public Task ShipAsync(CancellationToken cancellationToken) => PublishAsync(new OrderTevent.Shipped(), cancellationToken);

   //A synchronous method may stay beside it. Its handlers must then be synchronous (the synchronous-publishing rule).
   public void Annotate(string note) => Publish(new OrderTevent.Annotated(note));
}
```

A component or an entity does the same with its own `PublishAsync`; a collection of entities adds with
`AddByPublishingAsync`, which returns the new entity once its created tevent is delivered to observers.

### A unit of work, and a handler that awaits inside its transaction

```csharp
handlers.ForTommand<ShipOrder>(async (ship, unitOfWork, cancellationToken) =>
{
   var order = await unitOfWork.Resolve<ITaggregateStoreUpdater>().GetForUpdateAsync<Order>(ship.OrderId);
   await order.ShipAsync(cancellationToken);
});

//A participation handler of the order's endpoint: it runs inside ShipAsync, in the same transaction, and awaits.
handlers.ForTevent<IOrderTevent.IShipped>(async (shipped, unitOfWork, cancellationToken) =>
{
   //Waits for another unit of work's lock of the stock without blocking a thread.
   var stock = await unitOfWork.Resolve<ITaggregateStoreUpdater>().GetForUpdateAsync<Stock>(shipped.WarehouseId);
   await stock.ReleaseReservationAsync(shipped.TaggregateId, cancellationToken);
   await unitOfWork.Resolve<IUnitOfWorkTommandSender>().SendAsync(new NotifyCustomer(shipped.TaggregateId), cancellationToken);
});
```

If the shipping, the stock release or the tommand's outbox rows fail, all of it rolls back together.

The AccountManagement sample shows the need in real code: the handler registered by
`EmailToAccountMapper.RegisterEmailMappingUpdateHandler` maintains the email-to-account mapping in the
same transaction as the account's change, so two accounts can't commit the same email.
It was asynchronous, and becomes synchronous under the synchronous-publishing design. Under option A, or option B, it
could stay asynchronous.

### What changes inside, briefly

- **The delivery mechanism.** Today each store's session subscribes to the public `ITaggregate.TeventStream`, an
  `IObservable` whose `OnNext` can't be awaited. The sessions would instead register an internal *delivery target* with
  the taggregate (through `ITaggregateStoreInternals`), with a synchronous and an asynchronous form. `TeventStream` stays
  for in-memory observers. This is also the occasion to settle the `todo:` on `ITaggregate.Commit` (Magnus, 2026-11-16),
  which calls for one way in for a store instead of two.
- **The delivery loop** gets an asynchronous form, preserving its semantics: tevents in the order published; a publish made
  meanwhile on the same taggregate, by a handler, queues its tevents behind and returns, as now; the limit of 100 tevents
  published during delivery. A failure, cancellation included, marks the taggregate's publish as failed, so the unit of
  work rejects the commit, as now.
- **Calling a synchronous member on a taggregate whose tevents have asynchronous participation handlers** fails at the
  call, before any handler runs, with the synchronous-publishing design's message, and the unit of work rolls back.

## 2. Synchronous and asynchronous taggregates coexist: one hierarchy, both paths

**One hierarchy, with both paths, and the caller chooses per call.** The synchronous-publishing design makes the rule
"a synchronous call runs only synchronous handlers; an asynchronous call runs either kind". A taggregate's `Publish` and
`PublishAsync` are simply two more calls under that rule. A taggregate class may have synchronous and asynchronous
methods side by side.

A second hierarchy, an `AsynchronousTaggregate<...>` with only `PublishAsync`, would duplicate about 1,000 lines of
heavily generic base classes (the taggregate, components, entities, removable entities, the shared tomponents and
tentities, their nested classes and validators) and their documentation, and a component written for one kind couldn't
be used in the other. Nothing it gives is worth that.

**What one hierarchy with both paths costs:**

- **Each publishing member exists twice:** about eight public or protected members, three internal ones, the delivery
  loop, `Dispatch`, each session's delivery to observers, and `Add`. Most are a few lines over shared code.
- **Asynchrony spreads to callers:** a domain method that awaits makes its callers await, up to the handler or
  navigation that runs it. That is the price of option A, and the reason option B exists.
- **The mixing hazard:** a synchronous domain method whose cascade publishes a tevent with an asynchronous participation
  handler fails, but only on the paths that publish that tevent, which may be rare. The failure is loud and the same every
  time on that path, but a test has to reach the path. A taggregate class could opt into publishing only asynchronously, so
  that every synchronous publish on it fails, on every path. A question for Magnus, if option A is chosen.

## 3. What each store must change

### Option A

| | The memory image state store | The tevent store |
|---|---|---|
| **Loading** | Unchanged: it loads everything at its first use, synchronously, once. | Unchanged. |
| **Getting for update** | `GetForUpdateAsync` exists: `SemaphoreSlim.WaitAsync`, reads nothing. | `GetForUpdateAsync` exists: the database's lock and the history, read asynchronously, on all four SQL layers. |
| **The delivery to observers** | An asynchronous form of its `Dispatch`: records the tevent, then awaits the unit of work's `DispatchAsync`. It writes nothing until prepare. | An asynchronous `WriteAndDispatch`: the insert, then `DispatchAsync`. First with today's synchronous insert, then an asynchronous `InsertSingleTaggregateTevents` in the four SQL layers, with the asynchronous form of reading "the history the tevents follow". |
| **Adding** | `AddAsync`. | `AddAsync`. |
| **Saving at commit** | Unchanged: snapshots are taken and the storage written in the transaction's prepare, synchronously. | Nothing to save: each tevent was written at its delivery to observers. The database commits. |
| **Snapshots** | Unchanged: taken at prepare, restored at load. | It has none. |
| **Reads outside a unit of work** | In memory already. | `Get` and `TryGet` read the database synchronously. Asynchronous forms are a separate, optional addition. |

### Option B

Neither store changes. Taggregates publish synchronously, as the synchronous-publishing design leaves them.

### What stays synchronous under both

The commit. `System.Transactions` has no asynchronous commit, so `TransactionScope.Dispose` commits the database, and the
memory image state store writes its storage at prepare, holding a thread for that work. That is a thread held for the
unit of work's own work, not a wait on other work, so it can't starve the pool the way a lock wait can. On Linux, though,
a synchronous database call on a connection used asynchronously waits for a pool thread to receive the response (topic
`f524b819fa394b3895c9023481a26c01`); every asynchronous unit of work's commit has that today, and both options make more
work asynchronous. Only an asynchronous commit removes it: level 4 of the 2026-11-26 spike, a unit-of-work coordinator of
Compze's own, 15 to 30 agent-days, a guess. Neither option needs it.

## Concurrency: the new hazard, and the single-flow guard

**Other units of work can't reach the taggregate while a handler awaits:** the unit of work holds the taggregate's lock
from its get for update to the transaction's end, the memory image state store's `SemaphoreSlim` or the tevent store's
database lock. That's unchanged by awaiting. Readers outside the unit of work see the committed instance: the memory
image state store's committed copy, or the tevent store's committed rows.

**Inside one unit of work, awaiting makes overlap possible for the first time.** Synchronous code runs one thing at a
time on its thread; overlapping two operations of one unit of work would mean using it from two threads, which nothing
does. Asynchronous code overlaps by forking, and the idiom is tempting:

```csharp
await Task.WhenAll(orders.Select(order => order.ShipAsync(cancellationToken)));
```

The first `ShipAsync` runs until the delivery loop first awaits, and the second starts. Two deliveries would then interleave
in one unit of work. The connection is safe: each transaction's connection is used under a lock
(`DbConnectionPool.ConnectionOf(transaction).LockedAsync`), so commands serialize. What isn't safe is the in-memory
state: `TaggregateUnitOfWork._sessions`, both sessions' dictionaries of held taggregates, the taggregates' own fields, and
the delivery queues are plain collections, safe for one flow at a time. And the order of the two orders' tevents would
depend on scheduling.

**The single-flow guard prevents it, and option A needs it.** The `TaggregateUnitOfWork` tracks the innermost operation in
flight: a delivery to observers, or a get for update waiting for its lock. Each records itself in an `AsyncLocal` as it begins, so
every handler it runs inherits it, while a sibling forked before it began doesn't. An operation may begin only from a
flow inside the innermost one in flight, or when none is. A handler that publishes on another taggregate, or on the same
one, is inside; the second `ShipAsync` above isn't, and fails at once, before its cascade changes anything, saying to
await each before starting the next. A delivery to observers still in flight when the transaction prepares, as from a `ShipAsync` that
nobody awaited, fails the prepare, and the unit of work rolls back.

**A gap today, found by reading, not tested:** an asynchronous handler that calls `GetForUpdateAsync` twice through
`Task.WhenAll`, in one unit of work, already races the same dictionaries. The guard closes it for both options.

**A transaction that times out while a handler awaits** completes on a timer thread: the sessions release their locks
and drop their subscriptions while the flow is still running. The flow's private copies can never commit, and its next
database command or its commit fails. As far as reading shows, nothing partial can commit; long awaits inside a
transaction just make the timeout likelier. Not verified.

## Option B: before-commit handlers

**What it is:** a participation handler registered as a before-commit handler is queued when a tevent it subscribes to
is published, and run, asynchronously, when the unit of work's own code has returned, before its transaction commits,
in the same transaction. Tevents published meanwhile run their synchronous handlers at once, as always, and queue their
before-commit handlers behind. When the queue is empty, the unit of work commits.

```csharp
//The sname is a placeholder, for Magnus.
handlers.ForTeventBeforeCommit<IOrderTevent.IShipped>(async (shipped, unitOfWork, cancellationToken) =>
{
   var stock = await unitOfWork.Resolve<ITaggregateStoreUpdater>().GetForUpdateAsync<Stock>(shipped.WarehouseId);
   stock.ReleaseReservation(shipped.TaggregateId); //a synchronous domain method: Stock stays as it is
   await unitOfWork.Resolve<IUnitOfWorkTommandSender>().SendAsync(new NotifyCustomer(shipped.TaggregateId), cancellationToken);
});

//The domain stays synchronous:
var order = await unitOfWork.Resolve<ITaggregateStoreUpdater>().GetForUpdateAsync<Order>(ship.OrderId);
order.Ship();
```

**Where it runs:** `ExecuteUnitOfWorkAsync` gets a before-commit phase, between the unit of work's code returning and
`TransactionScope.Complete`, run only by the unit of work that began the transaction. Every asynchronous unit of work goes
through it: the navigators' `ExecuteAsync`, the publishers' and senders' asynchronous forms when they begin their own, the
inbox, and the typermedia server. A tevent with a before-commit handler, published in a unit of work begun synchronously,
or in a transaction something else began, fails at the publish: nothing would run the handler.

**How it differs from what the synchronous-publishing design rejected.** That design rejected running a taggregate's
*existing* asynchronous handlers later, because a handler may rely on running when the cascade ends, and because a
synchronous unit of work has no such point. A before-commit handler is a kind its author chooses, knowing when it runs,
so no handler's timing changes; and where there's no such point, it fails at the publish.

**What it gives:** full consistency, the handler's effects committing or rolling back with the publisher's, without blocking a thread
while waiting on other work: for locks of other taggregates, other endpoints, the outbox's wait for a receiver.

**What it doesn't give:** a handler whose effect the publishing code reads before the unit of work ends, in the same unit
of work. The email-to-account mapping is such a handler if the same unit of work later looks an email up. And a
before-commit handler that reads the taggregate sees its state at the end of the unit of work, not as of the tevent. Such
handlers stay synchronous, or need option A.

**Its size:** the before-commit phase in Compze.DependencyInjection's runner, internal; the registration forms for
best-effort and exactly-once tevent handlers, and the handler map's knowledge of the kind; queueing at both publish forms;
the rejections; the loop limit, like the delivery loop's; specifications on both stores and the SQL layers, ordering included;
documentation. About 5 to 8 agent-days, a guess. It is also the first half of level 3 of the 2026-11-26 spike, an
asynchronous phase before the commit, should Compze later want writes there too.

## 4. Exactly-once in order, walked through

### Option A

A taggregate's exactly-once tevent today goes through `TaggregateUnitOfWork.Dispatch`, which blocks on
`IUnitOfWorkTeventPublisher.PublishAsync`: "the one deliberate bridge". The synchronous-publishing design replaces that
with a synchronous path. Option A's asynchronous delivery to observers awaits the same `PublishAsync` the bridge blocked on.

| What the guarantee rests on | The bridge, until synchronous publishing lands | Option A's asynchronous delivery to observers |
|---|---|---|
| **The rows** | one tessage row; one dispatching row per known subscriber, with its sequence number; each subscriber's counter row advanced by one | the same rows, written by the same code |
| **One transaction** | the caller's, flowing across `PublishAsync`'s awaits (`TransactionScopeAsyncFlowOption.Enabled`) through the transaction's connection | the same transaction, flowing across the delivery loop's awaits too |
| **Sequence order is commit order, per pair** | the counter row's lock, taken in the transaction and held to its end | the same lock, by the same statement |
| **No deadlock between publishes** | counter rows locked in `EndpointId` order | the same |
| **Nothing leaves before commit** | the commit hook enqueues the saved tessage | the same hook |
| **The order of one unit of work's publishes** | the bridge returned only once the rows were written, so each tevent's rows were written before the next was delivered to observers | the delivery loop awaits each tevent's `DispatchAsync` before delivering the next, so the same |
| **Participation before the outbox** | handlers, then the rows | the same |
| **One flow at a time** | a synchronous thread can't overlap itself | the single-flow guard: **load-bearing**, since without it two deliveries could interleave in one transaction |
| **A publish that fails part way** | throws in the transaction, which rolls back | the same; the taggregate's failed publish also prevents the commit, as now |

The receiving side, the inbox, doesn't change. So exactly-once in order holds by construction under option A, provided
the single-flow guard is a hard assertion, never best effort.

### Option B

| What the guarantee rests on | Option B |
|---|---|
| **The rows, the transaction, the locks, the commit hook** | unchanged: every publish writes its outbox rows at the publish, synchronously or asynchronously, as the synchronous-publishing design has it. Before-commit handlers only add publishes and sends, each writing its own rows in the same transaction |
| **The order of one unit of work's publishes** | the order they're made in: the unit of work's code first, then the before-commit handlers', one after another, in the order queued. So a receiver sees a tevent before the tevents its before-commit handlers publish in response: cause before consequence |
| **One flow at a time** | the before-commit phase runs one handler at a time; the single-flow guard catches a handler that forks |
| **A handler that fails** | `ExecuteUnitOfWorkAsync` throws before `Complete`, and the transaction rolls back with every row |

What a later before-commit publish adds is held under the counter-row locks the unit of work's earlier publishes took,
to the transaction's end, as now: a before-commit handler that awaits for long blocks other publishers to the same
receivers for as long. That's a cost of long transactions, under either option, not a change to the guarantee.

## 5. Complexity and size, honestly

### Option A, increments

Each builds with no warnings and passes, and none breaks a consumer:

1. **The delivery mechanism:** the internal delivery target, both forms; the stores' sessions use it instead of subscribing
   to `TeventStream`. No behavior changes. 1 to 2 agent-days.
2. **The walking skeleton:** `Taggregate.PublishAsync` and the asynchronous delivery to observers; `TaggregateUnitOfWork.DispatchAsync`;
   both sessions' asynchronous delivery to observers, the tevent store retaining its synchronous insert for now;
   the single-flow guard and its check at prepare. Specifications: an asynchronous
   participation handler that awaits `GetForUpdateAsync` inside a taggregate's publish, with the pool held; the forked
   `WhenAll` rejected; an unawaited publish rejected at prepare; a failure and a cancellation rolling back; exactly-once
   order across several publishes. 3 to 4 agent-days.
3. **The tevent store's asynchronous insert,** in the four SQL layers, with the reading of the history the tevents follow.
   Needed on Linux before the delivery to observers is free of the pool there. 2 to 3 agent-days.
4. **The parts:** `PublishAsync` on components, entities and removable entities, `AddByPublishingAsync`, the shared
   tomponents, tentities and slots. Mostly mechanical, with specifications for each kind of part. 2 to 3 agent-days.
5. **Documentation:** the taggregate pages and the stores' pages, "Tessaging in one process", the changelogs, the
   sample. 1 to 2 agent-days.

About 9 to 14 agent-days, a guess. The single-flow guard can be taken out and built first, on its own: about 1 to 2
agent-days, and it closes today's gap.

### What's hard

- **The single-flow guard's rule:** that "inside the innermost operation in flight" is exactly right, for nested
  handlers, nested units of work joining the transaction, and synchronous members called from asynchronous flows. It is
  the one new piece of reasoning both options rest on.
- **Re-entrancy reads differently in asynchronous code.** A handler that awaits a publish on the taggregate whose tevents
  are being delivered gets a completed task before that publish's tevents reach anyone: they queue behind, as today. That's the same
  semantics, but "I awaited it" invites the wrong expectation. The documentation must say it.
- **Twice the paths to specify:** each kind of part, both forms, both stores, the SQL layers. Matrix specifications keep it
  manageable, but it is real work and a real maintenance cost.

### What I don't know

- **How much scalability is lost today, in real consumers.** The strongest evidence is the 2026-11-26 measurement:
  128 units of work waiting for one another's taggregates through `GetForUpdate` starved the pool and timed out, 4 runs
  of 4, and completed in 1.4 to 3.7 s through `GetForUpdateAsync`. Nothing has measured participation handlers
  specifically. JAStudio's, Deskmancer's and Cloyt's handlers are all synchronous today.
- **Whether any consumer needs option A's timing,** an asynchronous handler that must run before the publishing method
  returns. No consumer has asked.
- **The synchronous commit on Linux,** above: how much it matters under load is unmeasured.
- **The transaction timing out while a handler awaits:** the outcome above is from reading, not verified.
- **The estimates** are guesses, as the 2026-11-26 spike's were. No spike was built for this study: the claims rest on
  code paths that run today (`PublishAsync` behind the bridge, `GetForUpdateAsync`, `ExecuteUnitOfWorkAsync`), and the
  machine was heavily loaded. Option A's increment 2 is the spike that would prove it.

## 6. Recommendation

1. **Build the single-flow guard first,** on its own: it closes a gap that asynchronous units of work have today, and both
   options need it.
2. **Then option B, before-commit handlers.** It gives full consistency and no thread held while handlers wait on other
   work, with no change to taggregates, to the stores, or to consumers' domain code, at about half option A's size. The
   handlers that must run at the publish, such as a uniqueness mapping read later in the same unit of work, stay
   synchronous, which the synchronous-publishing design already supports.
3. **Option A only when a consumer needs an asynchronous handler at the publish.** It is feasible as one hierarchy with
   both paths, and nothing in options B or the guard would be wasted by it.

What Magnus decides: whether to build either, and if option B, the sname of its registration verb.
