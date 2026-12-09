# The memory image state store hands over between processes: a design study, 2026-12-10

**Recommendation: the memory image that waits for the storage holds a second lock beside the storage's lock while it
waits, the *asking lock*. The holder tests it every half second and cancels a token, `AskedToReleaseTheStorage`. The
holder's consumer stops as at any stop, and disposing its container releases the storage. Compze refuses nothing because
of the ask, and keeps no policy of who may take the storage from whom: each memory image decides whether to ask.**

- **The asking lock** (a term coined here): a database process lock of its own, named for the storage's lock, which a
  memory image holds while its first load waits for another memory image to release the storage. Holding it is the ask.
  It dies with its holder's database session, like every process lock, so an ask never outlives its asker.
- **One mechanism for PostgreSQL, MySQL and SQL Server,** and it works between machines. Per engine it is one SQL
  statement, the test of whether a lock is held. Everything else is engine-neutral, in Compze.Sql.Common's
  `IDatabaseProcessLocks`.
- **A store kept in files** gets the same API, with an asking lock file beside the store's lock file.

Where it comes from: topic `adf313065cef41478d1a9e7dea3364ba`, a wish from the tooling (topic
`99f39f165a77421c8a494b85bb0ce06b`). In the tooling's notes Magnus wrote: "compze should forbid it and enforce it and we
have to have some sort of handover". Compze already enforces one memory image at a time; this study designs the
hand-over.

## What Compze has now

- **The storage's lock:** the first load takes the domain database's process lock `Compze.Teventive.MemoryImageStateStore`
  and holds it until the container is disposed (`StorageLock`, `TaggregateTableStorage`). The lock is held by a database
  session of its own, which pings every 30 seconds. It is no lease: the database releases it when the session ends.
- **The ownership generation:** taking the lock advances it, once the writes already admitted have ended. Every write
  checks it, so a memory image whose lock session died writes nothing after its successor has taken the tables.
- **Waiting:** `WaitingForAnotherMemoryImageToReleaseTheStorage(atMost)` has the first load retry the lock every 100 ms.
  Every engine's take is a *try* (`pg_try_advisory_lock`, `GET_LOCK(name, 0)`, `sp_getapplock … @LockTimeout = 0`),
  so the engine never sees a waiter. Nothing tells the holder that another waits.
- **Releasing:** disposing the container refuses every later use of the store, waits at most a minute for the writes
  under way, and only then releases the lock.
- **A batch:** `ITaggregateTables.RunHoldingTheTablesAsync` takes the same lock for a batch of the consumer's own, such as
  the tooling's conversion of a home's databases.

## What the tooling does today, which this replaces

In `~/.claude/src`: `HandOverOfTheStore` and `ClaudeTooling.HoldingTheStore` share who holds the store and who asks for
it in an interprocess object, the file `state/hand-over-of-the-store.mmf` of a home. A thread of the holding hub waits for
another to ask without end (`ReadWhen(…, WaitTimeout.Infinite)`). On the ask, the hub stops what uses the store, disposes
its containers, and stops. The asking hub's first load waits 10 s, then kills the holder's process. A conversion
asks the same way. The policy is `HubOfTheStore.MayAskToLetGo`: the published hub may ask any hub, any other hub any but
the published one.

What a real consumer needs, read from it:

1. The ask reaches the holder without a thread waiting forever.
2. The holder stops on its own terms: first what uses the store, then the store.
3. A batch, the conversion, asks too.
4. A trial hub doesn't take the store of Magnus's aigents from the published hub.
5. A holder that doesn't release the store in time is ended.

## Corrections to the shape proposed on the topic

The shape compze-owner-rep proposed holds in outline. Three parts of it change:

1. **"A row next to its lock" becomes a lock next to its lock.** A row outlives a crashed asker, so it needs a lease, a
   clock and a cleanup, and the holder would release the storage to an asker that no longer exists. The asking lock dies
   with its asker's session: by construction, an ask the holder sees is live.
2. **"The holder refuses new units of work" is dropped.** The store refuses nothing because of the ask: that would
   weaken exactly-once in-order delivery (see [the guarantees](#5-what-it-does-to-the-guarantees)). Releasing stays what
   it is: disposing the container, after the consumer has stopped what uses the store.
3. **"Who may take the store from whom": the asker decides whether to ask, from what it knows of itself.** Compze needs
   to show it nothing of the holder, and holds no policy. The tooling's policy fits that exactly, but for one case: see
   [the tooling](#the-tooling-as-it-would-read).

## 1. How the one waiting asks, and how the holder notices

**The asker:** its first load, while it waits for the storage's lock, also takes the asking lock, and holds it until its
wait ends. Taking it records the asker as its holder in `DatabaseProcessLockHolder`, as for every process lock: "for
taking over the memory image state store kept in the domain database's tables, by process 4242 (Hub) on MACHINE, since
…". Once it has the storage's lock and has advanced the generation, it releases the asking lock, before its load and
before it could watch for an ask itself. If its wait runs out, it releases the asking lock and throws, as today.

**The holder:** from the first time its consumer reads `AskedToReleaseTheStorage`, and once it holds the storage, a loop
on the thread pool tests every 500 ms whether the asking lock is held, holding no thread between tests. When it is, the
loop reads the asker's record, logs it, cancels the token and ends. A test that fails, such as with the database
unreachable, is logged and tried again: whether the store's own lock is lost, the existing keepalive tells.

**The test, which takes nothing,** on a connection of the database's own pool, outside any transaction:

| Engine | The test | Needs |
|---|---|---|
| PostgreSQL | `SELECT EXISTS(SELECT 1 FROM pg_locks WHERE locktype = 'advisory' AND objsubid = 1 AND granted AND database = (SELECT oid FROM pg_database WHERE datname = current_database()) AND ((classid::bigint << 32) \| objid::bigint) = @LockKey)` | nothing: `pg_locks` lists every session's advisory locks |
| MySQL | `SELECT IS_USED_LOCK(@LockName) IS NOT NULL` | nothing |
| SQL Server | `SELECT 1 - APPLOCK_TEST('public', @LockResource, 'Exclusive', 'Session')` | membership of `public`, as `sp_getapplock` already uses |

The key, the name and the resource are those the engine's `DatabaseServerProcessLocks` subclass already derives. The
PostgreSQL bigint key shows as `classid` and `objid` with `objsubid = 1`, and `APPLOCK_TEST` with the `Session` owner
needs no transaction: both from the engines' documentation. I ran no probe: the implementation's specifications run the
three tests on each engine.

**Alternatives rejected:**

| | Why not |
|---|---|
| A row the asker writes | Outlives a crashed asker: a lease and cleanup, and a release to an asker that is gone |
| The engine's own lock waiters | Compze's waiters never wait in the engine. Making them wait still leaves three ways to see waiters, and MySQL's `performance_schema` and SQL Server's `sys.dm_tran_locks` need privileges a store's login may not have. Nor does a waiter say who it is |
| PostgreSQL's `NOTIFY` | PostgreSQL only: MySQL has nothing like it, and SQL Server's Service Broker is heavy and not in Azure SQL Database. It could replace the PostgreSQL test's polling later, if the polling ever costs |

**Cost:** a holder that watches sends one small statement every 500 ms, 2 a second, for as long as it holds the storage.
PostgreSQL's documentation notes that reading `pg_locks` briefly locks the lock manager, so frequent reads cost something
on a busy server; at 2 a second, I expect it not to matter, but I measured nothing. A store whose consumer never reads the
token tests nothing. An asker takes one more lock while it waits.

**Latency:** the ask is seen on average 250 ms after it is made, at most 500 ms. The rest is the holder's own stop.

## 2. How the holder lets go

- **The ask changes nothing in the store by itself.** Units of work, those already under way and those started after
  the ask, run and commit as before, under the holder's generation, which the ask doesn't touch.
- **The consumer stops as at any stop,** with the token as its trigger: in a generic host,
  `store.AskedToReleaseTheStorage.Register(lifetime.StopApplication)`. The callback runs on the watching loop's
  thread-pool thread, so a consumer that stops synchronously hands the work to a thread of its own.
- **Disposing the container releases the storage,** as now: every later use of the store fails
  (`InvalidOperationException`, as now; not public, since a consumer can't recover from it but by running the work again
  in the next holder). A unit of work that has prepared its write commits or rolls back first; one that hasn't fails as it
  prepares, and rolls back. Disposing waits at most a minute, and should a write still be under way then, keeps the lock
  until the process ends, as now.
- **No release without disposal.** A method that released the storage with the container alive would leave a store that
  refuses every use: disposal under another name. Left out until a consumer needs its container to outlive its store.
- **The ownership generation:** unchanged. The successor advances it as it takes the lock, after every admitted write has
  ended, as now.
- **A holder that doesn't release in time** is the consumer's: the asker's wait runs out, and it fails naming the holder.
  The consumer ends its own process if its stop hangs, such as with a timer started on the token. Compze doesn't end
  processes, and across machines the asker couldn't.

## 3. A crash

| What crashes | What happens |
|---|---|
| The holder, before or after the ask | Its sessions end: the database releases the storage's lock and rolls back its open transactions. The asker takes the lock at its next try, within 100 ms |
| The holder while it releases | The same |
| The asker, before the holder has seen the ask | Its asking lock is released with its session. The holder sees nothing, and holds on |
| The asker, after the holder has seen the ask | The holder releases the storage, and no one takes it until the next start. Availability only: no data is at stake. In the tooling, the next client starts a hub |
| The asking lock's session alone | The ask is gone; the asker's wait runs out, and it fails naming the holder |

The database session's end covers every crash: nothing is left to clean up.

## 4. The public API

```csharp
public sealed class MemoryImageStateStoreBuilder
{
   //review-naming: AskingAnotherMemoryImageToReleaseTheStorage, and its parameter atMost.
   ///<summary>Has the store's first load ask the memory image, or batch, that holds the storage to release it, and wait at most
   /// <paramref name="atMost"/> for it to: the hand-over from a process to its successor. The holder is told through its own
   /// <see cref="IMemoryImageStateStore.AskedToReleaseTheStorage"/>. If it still holds the storage when the wait has passed,
   /// the load fails with a <see cref="TimeoutException"/> that names it.</summary>
   public MemoryImageStateStoreBuilder AskingAnotherMemoryImageToReleaseTheStorage(WaitTimeout atMost);

   //Stays: waits without asking, as now. Declaring both is refused.
   public MemoryImageStateStoreBuilder WaitingForAnotherMemoryImageToReleaseTheStorage(WaitTimeout atMost);
}

public interface IMemoryImageStateStore
{
   //review-naming: AskedToReleaseTheStorage
   ///<summary>Cancelled once another memory image, or a batch holding the tables, asks this one to release the storage:
   /// stop what uses the store, then dispose the container, which releases it. The store refuses nothing because of the
   /// ask. Watched from its first read, once the store holds the storage. Never cancelled for a store kept in memory only.</summary>
   CancellationToken AskedToReleaseTheStorage { get; }
}
```

`ITaggregateTables.RunHoldingTheTablesAsync` gets no new parameter: it always asks. A batch must run while no memory
image holds the tables, and a holder that doesn't watch ignores the ask.

**Why this much and no more,** by Compze's rules on public API:

- **It does what a consumer can't do as well itself:** only Compze knows the storage's lock, and only it can ask next to
  it, between machines, with liveness by construction. The tooling's file does it for one machine only, with a thread
  that waits without end.
- **A `CancellationToken`,** the BCL's signal, which hosts already link into their stopping. No new type.
- **The token, a property, starts a watch on its first read.** A store whose consumer never asks costs nothing. A method,
  such as `WatchForAnAskToReleaseTheStorage()`, would say so in its sname: for the naming review.
- **Left out:** a policy of who may take the storage from whom; a release without disposal; the asker's description in
  the API (Compze logs it); ending the holder's process.

**A policy considered and left out:** a precedence each memory image declares, an asker asking only a holder of no
higher precedence. It would cover the tooling, but an asker that checks the holder's precedence and then asks races a
takeover in between, so the holder would have to check the asker's too: a column for each side, for a need only the
tooling has shown, and the tooling needs none of it (below). Addable later without breaking anything.

### The tooling as it would read

```csharp
//MemoryImageOfTheHub: the published hub, and every hub of a sandbox, asks; a hub of a trial build in Magnus's home doesn't,
//so it is refused at once, naming the holder, while the published hub, or any other, holds the store.
static MemoryImageStateStoreBuilder TakingTheStoreOver(MemoryImageStateStoreBuilder store, HubOfAHome hub) =>
   hub.MayTakeTheStoreFromAnother ? store.AskingAnotherMemoryImageToReleaseTheStorage(new WaitTimeout(TimeForTheHolderToLetGo)) : store;

//RunningHub
string? StartToServe()
{
   try { LoadItsMemoryImage(); }
   catch(TimeoutException heldByAnother) { return heldByAnother.Message; } //The conversion, the published hub, or a hub that didn't let go in time.
   if(IsReplaced) { DisposeItsContainer(); return "A publish replaced its executable as it loaded its store: the hub of the build now in place serves."; }
   …
   CancellationTokenSource.CreateLinkedTokenSource(_container.MemoryImage.AskedToReleaseTheStorage, _container.Usage.AskedToReleaseTheStorage)
                          .Token.Register(() => StartAThreadOfItsOwn(LetGoOfItsStoreAsAsked, "Letting go of the hub's store as asked"));
   …
}

void LetGoOfItsStoreAsAsked()
{
   using var endingThisProcessShouldItHang = new Timer(_ => Environment.FailFast("The hub didn't let go of its store in time."), null, TimeForTheHolderToLetGo, Timeout.InfiniteTimeSpan);
   _handingOverItsStore.Cancel();
   _endpointsAndWhatRunsBesideThem?.StopWhatUsesTheStoreAsItIsHandedOver();
   _container.Aigents.HandedOver("the hub that asked for the store");
   DisposeItsContainer();
   if(_activity.Update(it => it.StopWhateverRuns())) Stop(WhyTheHubStops.ItLetGoOfItsStoreAsAsked);
}

//ConversionOfAnEndpointsDatabase: Compze asks the hub.
did = await tables.Tables.RunHoldingTheTablesAsync(conversion.ToString(), new WaitTimeout(TimeForTheHubToLetGo), conversionItself);
```

**What it deletes:** `HandOverOfTheStore`; `WhoHasTheStore`, `HubOfTheStore`, `IHolderOfTheStore` and
`HoldingTheStoreForAConversion` in `ClaudeTooling.HoldingTheStore`, with `ConversionOfTheStore` as a holder (its text stays
as the batch's purpose); the file `state/hand-over-of-the-store.mmf` and the handling of an unreadable one, with its
specification `When_a_hub_starts_and_the_hand_over_of_the_store_cannot_be_read`; in `RunningHub`, `AskForIt`,
`TakenNow` and `LetGoNow`, `LoadedOnceItsHolderHasLetGo` and `End`, the conversion check in `StartToServe`, and the thread
that waits without end; the document's section "One holder at a time, and the hand-over at a publish" shrinks to a few
lines.

**What changes for the tooling:**

- **A hub started during a conversion** waits up to 10 s, and serves if the conversion ends by then; else it is refused,
  naming the conversion. Today it is refused at once.
- **A trial hub in Magnus's home** no longer takes the store from another trial hub there. Today's policy differs only
  there, and with it no race is left: the decision doesn't depend on who holds the store.
- **A hub that doesn't let go in time ends itself.** The asking hub no longer kills it. A suspended process, as under a
  debugger, then isn't ended.
- **The hand-over works between machines.**

## 5. What it does to the guarantees

**One writer:** unchanged. The storage's lock and the ownership generation decide who writes, as now; the ask only
brings the release sooner.

**Exactly-once, in-order delivery, where the store and an exactly-once endpoint share the domain database and the
units of work.** Walked through the hand-over:

1. The successor's first load finds the tables held, takes the asking lock and waits.
2. The holder sees the ask within 500 ms and cancels its token. Nothing in it changes yet: the inbox handles tessages,
   and their units of work commit under its generation.
3. The holder's consumer stops its endpoint. The inbox stops handling. A try under way either commits, its claim, its
   success mark and its handler's work as one transaction, or is cancelled and doesn't count: "A try that fails once
   handling has stopped is the endpoint stopping, not the tessage failing" (`HandleTryingAgainWhileItFailsAsync`). An
   unhandled tessage stays in the inbox, and the next start's recovery scan takes it up "ahead of the tessages behind it".
   The exactly-once endpoint releases its process lock as its stop ends (`FinishProcessOwnershipAsync`), and only then
   does the endpoint dispose its container, with the store, which releases the tables' lock.
4. The successor takes the tables' lock, advances the generation after every admitted write, releases the asking lock,
   and loads. It then starts its endpoint, whose claim finds the endpoint's lock already free.

So for a store composed in its endpoint's own container, the order is by construction: the endpoint stops, then the
store releases. **No guarantee is weakened.** A store in a container apart from its endpoint's needs the consumer to
stop the endpoint first, as at any stop: the store's documentation says so.

**What the dropped proposal would have weakened:** were the store to refuse units of work at the ask, before the endpoint
stops, a handler's try would fail on the store while handling still runs. It counts as a failed try, the tessage is tried
again, and once the retry policy gives up, it is marked failed, and the endpoint "goes on with the tessages behind it".
**In-order delivery would be weakened:** a tessage that the next holder would have handled in its turn ends marked
failed, waiting for an administrator, while those behind it are handled.

**What remains, availability only:** an asker that crashes after its ask was seen leaves no holder until the next start,
and two successors that start at once may take the store from each other once before one of them is left.

## 6. Cost and size

| Where | What | Rough size |
|---|---|---|
| Compze.Sql.Common | The asking lock in `TryTake`'s waiting loop; a test of whether a lock is held; the watch on a hold, with its token | ~150 lines |
| Each engine's `DatabaseServerProcessLocks` | The test: one statement | ~10 lines each |
| Compze.Teventive.MemoryImageStateStore | The declaration; the token through `StorageLock` and `ITaggregateStorage`; the asking lock file for files; the batch asks | ~150 lines |
| Specifications | Asked and handed over; ignored and refused naming the holder; the asker gone; a batch asks; files; each engine | ~300 lines |
| Documents | The changelogs, the README, `the-memory-image-state-store-in-tables.md` | |

About two days of a haigent's work, and a CI run on all three engines. The engine-specific part is three SQL
statements. The asking lock in `IDatabaseProcessLocks` also serves an exactly-once endpoint's claim, should its claim one
day ask and wait instead of being refused at once: a separate decision.

Releases: Compze.Sql.Common, the store and its three engine packages, as the release skill decides.

## Found while reading, not part of this design

- **An exactly-once endpoint's claim is refused at once** while another process holds the endpoint's lock
  (`EndpointAlreadyRunningInAnotherProcessException`). In this hand-over, the store's lock is released after the
  endpoint's, so the successor's claim finds it free. A consumer that starts its endpoint before its store's first load
  would race the predecessor's stop. The same asking lock could make the claim wait: a candidate wish of its own.
- **In the tooling, whether the store is released after the endpoint** depends on how its containers own its endpoint;
  I didn't verify it. Its explicit `StopWhatUsesTheStoreAsItIsHandedOver` before disposal already stops what else uses
  the store.
