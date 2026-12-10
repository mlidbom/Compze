# An exactly-once endpoint hands over between processes: a design study, 2026-12-10

**Decided:** Magnus said yes to building it this way, 2026-12-10, on topic `adf313065cef41478d1a9e7dea3364ba`. The names
marked `review-naming:` are still open.

**Recommendation: when a new process of an exactly-once endpoint starts, its claim asks the process that runs the
endpoint to hand it over, and waits. Asked, the running endpoint stops, disposes its container, and releases its
process lock last. So once the new process holds the endpoint, everything the old one held is free, its memory image
state store included. The store needs nothing new.**

- **Who owns it:** the endpoint. The endpoint instance is what is replaced. Its process lock already enforces "an
  endpoint runs in exactly one process at a time", and the store is one of the things in its container. Magnus,
  2026-12-10: "when replacing endpoints, the enpoint should handle it. And if that leaves nothing for the image to do
  around this, great."
- **The asking lock** (a term coined here): a database process lock of its own, beside the endpoint's process lock,
  which the new process holds while its claim waits. Holding it is the ask. It dies with the new process's database
  session, so an ask never outlives its asker.
- **One mechanism for PostgreSQL, MySQL and SQL Server,** and it works between machines. Per engine it is one SQL
  statement, the test of whether a lock is held. Everything else is engine-neutral, in Compze.Sql.Common's
  `IDatabaseProcessLocks`, which the endpoint's lock and the store's lock already share.

Where it comes from: topic `adf313065cef41478d1a9e7dea3364ba`, a wish from the tooling (topic
`99f39f165a77421c8a494b85bb0ce06b`). In the tooling's notes, Magnus wrote: "compze should forbid it and enforce it and
we have to have some sort of handover". The study first put the hand-over on the store. Magnus pointed out that what is
replaced is an endpoint instance, and this version puts it there.

## What Compze has now

- **The endpoint's process lock:** `StartAsync` claims it as its first act, "before anything else touches the database",
  and a claim finding it held is refused at once, with `EndpointAlreadyRunningInAnotherProcessException`, "typically a
  double deployment". `StopAsync` releases it at the end of the stop, and the container keeps serving until the endpoint
  is disposed (`ExactlyOnceEndpoint.FinishProcessOwnershipAsync`, `IEndpoint.StopAsync`).
- **The store's lock:** a second process lock, in the same database. The store's first load takes it, and disposing the
  container releases it, once the writes under way have ended. An ownership generation refuses writes from a memory image
  whose lock session died. `WaitingForAnotherMemoryImageToReleaseTheStorage(atMost)` has the first load retry it.
- **The two are not nested.** The store can be loaded before the endpoint claims, as the tooling does, and it is released
  after the endpoint's lock, when the container is disposed. A new process that has claimed the endpoint can still find
  the store held.
- **Every take is a try,** retried every 100 ms (`pg_try_advisory_lock`, `GET_LOCK(name, 0)`,
  `sp_getapplock … @LockTimeout = 0`), so the engine never sees a waiter, and nothing tells the holder that another waits.

## What the tooling does today, which this replaces

In `~/.claude/src`: `HandOverOfTheStore` and `ClaudeTooling.HoldingTheStore` share who holds the store and who asks for
it, in the file `state/hand-over-of-the-store.mmf` of a home. A thread of the holding hub waits without end for another
to ask. On the ask, the hub stops what uses the store, disposes its containers, which stops its endpoints, and stops
itself. The asking hub's first load waits 10 s, then kills the holder's process. A conversion of the home's databases
asks the same way. The policy is `HubOfTheStore.MayAskToLetGo`: the published hub may ask any hub, any other hub any but
the published one. The hub's store and the usage store are each registered in their endpoint's container.

## The design

### The new process: its claim asks, and waits

Declared on the endpoint, `HandsOverBetweenProcesses(waitingAtMost)`. `StartAsync`'s claim finds the endpoint's lock
held, so it takes the asking lock and retries the endpoint's lock every 100 ms, as the store's first load does today, for
at most `waitingAtMost`. Taking the asking lock records the new process as its holder in `DatabaseProcessLockHolder`, as
for every process lock: "for taking over the endpoint Hub, by process 4242 (ClaudeTooling) on MACHINE, since …". Once the
claim holds the endpoint's lock, it releases the asking lock. If the wait runs out, it releases it and throws
`EndpointAlreadyRunningInAnotherProcessException`, naming the holder, as now.

`waitingAtMost` has to cover the old process's whole stop, which may drain for up to 30 seconds.

### The running endpoint: asked, it hands itself over

An endpoint declared to hand over tests every 500 ms, while it runs, whether the asking lock is held. The loop runs on
the thread pool and holds no thread between tests. When the lock is held, the endpoint reads the asker's record, logs
it, and hands itself over:

1. **It stops, as `StopAsync` does:** it retracts its address, so that clients follow the new process's announcement;
   it stops sending and listening; it drains the inbox; and it waits for the units of work that began publishing or
   sending through it, refusing the later ones, which roll back.
2. **It disposes its container,** which releases the store: every later use fails, and writes under way end first.
3. **It releases its process lock last.** So the new process's claim succeeds only once everything the old one held is
   free.

`Stopped` completes, as it does at any stop, and the application ends its process on it. The test, which takes nothing,
runs on a connection of the database's own pool:

| Engine | The test | Needs |
|---|---|---|
| PostgreSQL | `SELECT EXISTS(SELECT 1 FROM pg_locks WHERE locktype = 'advisory' AND objsubid = 1 AND granted AND database = (SELECT oid FROM pg_database WHERE datname = current_database()) AND ((classid::bigint << 32) \| objid::bigint) = @LockKey)` | nothing: `pg_locks` lists every session's advisory locks |
| MySQL | `SELECT IS_USED_LOCK(@LockName) IS NOT NULL` | nothing |
| SQL Server | `SELECT 1 - APPLOCK_TEST('public', @LockResource, 'Exclusive', 'Session')` | membership of `public`, as `sp_getapplock` already uses |

The key, the name and the resource are those the engine's `DatabaseServerProcessLocks` subclass already derives. The
PostgreSQL bigint key shows as `classid` and `objid` with `objsubid = 1`, and `APPLOCK_TEST` with the `Session` owner
needs no transaction: both from the engines' documentation. I ran no probe: the implementation's specifications run the
three tests on each engine.

### The new process's exclusive work, before it listens

Today the tooling loads its store before it starts its endpoint, so that the first load isn't made inside a handler's
unit of work. Once the claim is what waits for the old process, the store can't be loaded before the claim. Loading it
after `StartAsync` would let handlers make the first load: inside a unit of work, where the store's own code marks a
deadlock on the connection pool as a known bug (`TaggregateTableStorage.LoadAll`).

So the endpoint gets a place for work that must run while this process alone holds the endpoint, before it listens:
`OnceClaimed(work)`. A memory image's first load goes there, and so does the tooling's backup "before a new build changed
anything", and could its conversion of a home's databases at an upgrade (below).

### Who may take the endpoint from whom

The new process decides, by whether it declares the hand-over. Compze keeps no policy. An endpoint that doesn't declare
it is refused at once while another process runs it, as now, and isn't asked, since it doesn't watch.

### Alternatives rejected

| | Why not |
|---|---|
| The store owns the hand-over (this study's first version) | The endpoint instance is what is replaced, and the store is one of the things it holds. It also left the order of the two locks' release to the order the container created them in |
| The running endpoint only signals, and the application stops it | The endpoint can stop itself, and its stop already ends what runs through it. A signal would leave the hand-over to each application |
| A row the asker writes | It outlives a crashed asker: a lease and a cleanup, and a hand-over to an asker that is gone |
| The engine's own lock waiters | Compze's waiters never wait in the engine. Making them wait still leaves three ways to see waiters, and MySQL's `performance_schema` and SQL Server's `sys.dm_tran_locks` need privileges an application's login may not have. Nor does a waiter say who it is |
| PostgreSQL's `NOTIFY` | PostgreSQL only. It could replace the PostgreSQL test's polling later, if the polling ever costs |
| A policy in Compze, such as a precedence | A need only the tooling has shown, and it needs none (below). Addable later |

## The public API

```csharp
public sealed class ExactlyOnceEndpointBuilder
{
   //review-naming: HandsOverBetweenProcesses, and its parameter waitingAtMost.
   ///<summary>Has the endpoint hand over between its processes. A new process's start asks the process that runs the endpoint to hand it
   /// over, and waits at most <paramref name="waitingAtMost"/> for its process lock. Once running, the endpoint hands itself over when
   /// a new process asks: it stops, disposes its container, then releases its process lock, and <see cref="IEndpoint.Stopped"/>
   /// completes. Every process of the endpoint that should take it over, or give it up, declares it.</summary>
   public ExactlyOnceEndpointBuilder HandsOverBetweenProcesses(WaitTimeout waitingAtMost);

   //review-naming: OnceClaimed, and its parameter work.
   ///<summary>Runs <paramref name="work"/> as the endpoint starts, once it has claimed the endpoint and before it listens: work that must
   /// run while this process alone runs the endpoint, and before any handler, such as a memory image state store's first load.
   /// A <paramref name="work"/> that throws fails the start, which then stops the endpoint.</summary>
   public ExactlyOnceEndpointBuilder OnceClaimed(Func<IRootResolver, CancellationToken, Task> work);
}
```

`IEndpoint` gets nothing: `Stopped` already tells the application that its endpoint has stopped. Compze logs that it
handed itself over, and to whom.

**Why this much and no more,** by Compze's rules on public API:

- **It does what a consumer can't do as well itself:** only the endpoint knows its process lock, when its stop has
  ended, and when its container is released, and only an ask beside the lock works between machines without a thread
  waiting.
- **No new type, and nothing on the store.**
- **The watch runs only for an endpoint that declares the hand-over:** 2 small statements a second, which an endpoint
  that never hands over doesn't pay.

## The tooling as it would read

```csharp
//TheHubsEndpoint: the hub's endpoint, and the usage endpoint the same way.
builder.HandsOverBetweenProcesses(new WaitTimeout(TimeForTheHolderToLetGo))          //unless a trial build in Magnus's home
       .OnceClaimed((resolver, _) => { LoadItsMemoryImageAndBackUp(resolver); return Task.CompletedTask; });

//RunningHub: no hand-over of its own. It stops when its endpoint has stopped, whyever it stopped.
_ = endpoint.Stopped.ContinueWith(_ => Stop(WhyTheHubStops.ItsEndpointStopped));
```

**What it deletes:** `HandOverOfTheStore`; `WhoHasTheStore`, `HubOfTheStore` and `IHolderOfTheStore` in
`ClaudeTooling.HoldingTheStore`; the file `state/hand-over-of-the-store.mmf` and the handling of an unreadable one, with
its specification; in `RunningHub`, `AskForIt`, `TakenNow` and `LetGoNow`, `LoadedOnceItsHolderHasLetGo` and `End`, the
thread that waits without end, and `LetGoOfItsStoreWhenAnotherHubAsks`; the store's `WaitingForAnotherMemoryImageToReleaseTheStorage`
declaration. If the conversion moves into `OnceClaimed`, `HoldingTheStoreForAConversion` and `ConversionOfTheStore` go too.

**What changes for the tooling:**

- **The new hub's start order:** claim, then load the store and back it up, then serve, all within `StartAsync`, where
  today the load comes before the start.
- **The conversion at an upgrade** has no process of its own to ask the hub. Its natural place is the new build's
  `OnceClaimed`, which runs while no other hub runs, before the new build serves. I haven't checked whether the conversion
  can run in the hub's process. If not, it keeps the tables' lock it takes now, and something must ask the hub to hand
  over: then the store, or a batch on the endpoint, keeps a small ask of its own.
- **A trial build's hub in Magnus's home** declares no hand-over: it is refused at once while the published hub runs,
  as now. But the published hub can't take the endpoint, or the store, from it either. It can't ask one that serves
  endpoints, since such a hub doesn't watch for an ask. Nor one that serves none, as a trial build without an
  announcement folder does: that hub holds the store but no endpoint lock. The published hub's start then fails until
  the trial hub stops. Today the published hub takes the store from it.
- **A hub that doesn't hand over in time is no longer killed.** The new hub fails to start, naming the holder, and the
  next client's start tries again.
- **The hand-over works between machines.**

## What it does to the guarantees

**One process runs the endpoint; one memory image writes the store:** unchanged. The locks and the ownership generation
decide, as now. The hand-over only brings each release sooner, and puts them in order.

**Exactly-once, in-order delivery,** walked through the hand-over:

1. The new process's claim finds the endpoint held, takes the asking lock, and waits.
2. The running endpoint sees the ask within 500 ms. Until then nothing changes: its inbox handles tessages, and their
   units of work commit.
3. It stops. The inbox drains. A try under way either commits, its claim, its success mark and its handler's work as one
   transaction, or it is cancelled and doesn't count: "A try that fails once handling has stopped is the endpoint stopping,
   not the tessage failing" (`HandleTryingAgainWhileItFailsAsync`). An unhandled tessage stays in the inbox. A unit of
   work that began publishing or sending through the endpoint commits or rolls back before the stop ends, and what it
   commits is written to the outbox. A later one is refused, and rolls back.
4. It disposes its container. The store refuses every later use, and releases its lock once its writes have ended.
5. It releases its process lock.
6. The new process's claim succeeds. In `OnceClaimed`, its store's first load advances the generation after every
   admitted write, and loads what the old process committed. Then it listens, and the inbox's recovery scan takes up the
   tessages left unhandled "ahead of the tessages behind it", in their order.

**By construction:** the old process's whole stop, with every write it can still make, ends before the new process holds
the endpoint. Nothing depends on the order the container created its components in, nor on the application. **No
guarantee is weakened.** What a store composed outside its endpoint's container gets from this is nothing: its own lock
still guards it, as now.

**What remains, availability only:**

- A new process that crashes after its ask was seen leaves no process running the endpoint until the next start.
- Two new processes that start at once may take the endpoint from each other once, before one of them is left.
- The old process's stop and its container's disposal have to end within the new process's `waitingAtMost`. Otherwise
  the new process fails to start, and the next start tries again.

## A crash

| What crashes | What happens |
|---|---|
| The running process, before or after the ask | Its sessions end: the database releases both locks and rolls back its open transactions. The new claim succeeds within 100 ms |
| The new process, before the ask was seen | Its asking lock is released with its session. The running endpoint sees nothing, and runs on |
| The new process, after the ask was seen | The old endpoint hands over to no one. The next start claims a free endpoint |
| The asking lock's session alone | The ask is gone. The new process's wait runs out, and it fails, naming the holder |

The database sessions' end covers every crash: nothing is left to clean up.

## Cost and size

| Where | What | Rough size |
|---|---|---|
| Compze.Sql.Common | The asking lock in the waiting take; a test of whether a lock is held; a watch on a hold | ~150 lines |
| Each engine's `DatabaseServerProcessLocks` | The test: one statement | ~10 lines each |
| Each engine's endpoint catalog SQL layer | The claim takes the waiting take | small |
| Compze.Tessaging | The declarations; the hand-over stop, with the lock released after the container; `OnceClaimed` in the start's phases | ~200 lines |
| Specifications | Handed over, with the store; not handed over in time; the asker gone; the order of the releases; each engine | ~300 lines |
| Compze.Teventive.MemoryImageStateStore | Nothing in code. Its documents name the endpoint's hand-over | |

About two days of a haigent's work, and a CI run on all three engines. Releases: Compze.Sql.Common, Compze.Tessaging and
its engine packages, as the release skill decides.

## For the implementation to settle

- **Whether an ordinary `StopAsync` should also keep the process lock until the container is disposed.** Then a store
  in the container would never be held by a process that no longer holds its endpoint. But a successor would wait for
  the disposal rather than for the stop, and the documented behavior of `StopAsync` changes. This study changes only the
  hand-over's stop.
- **A best-effort endpoint** has no process lock, so no hand-over. A store in its container keeps its own lock, as now.
