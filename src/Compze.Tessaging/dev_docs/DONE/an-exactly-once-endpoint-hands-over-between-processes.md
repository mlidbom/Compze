# An exactly-once endpoint hands over between processes

**Built, 2026-12-10,** on Magnus's yes to the design on topic `adf313065cef41478d1a9e7dea3364ba`. The public names,
`HandsOverBetweenProcesses` and `WhenClaimed`, are marked `review-naming:`.

**When a new process of an exactly-once endpoint starts, its claim asks the process that runs the endpoint to hand it
over, and waits. Asked, the running endpoint stops, disposes its container, and releases its process lock last. So once
the new process holds the endpoint, everything the old one held is free, its memory image state store included. The
store needs nothing new.**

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

Where it comes from: a wish from the tooling (topic `99f39f165a77421c8a494b85bb0ce06b`). In the tooling's notes, Magnus
wrote: "compze should forbid it and enforce it and we have to have some sort of handover". The study first put the
hand-over on the store. Magnus pointed out that what is replaced is an endpoint instance, and the design put it there.

## The public API

```csharp
public sealed class ExactlyOnceEndpointBuilder
{
   public ExactlyOnceEndpointBuilder HandsOverBetweenProcesses(WaitTimeout waitingAtMost);
   public ExactlyOnceEndpointBuilder WhenClaimed(Func<IRootResolver, CancellationToken, Task> work);
}
```

- **`HandsOverBetweenProcesses`:** declared at most once, with a wait that is positive, or infinite. Every process of the
  endpoint that should take it over, or give it up, declares it.
- **`WhenClaimed`:** several may be declared, and run in the order declared, with the endpoint's resolver and the start's
  cancellation token.
- **`IEndpoint` gets nothing:** `Stopped` already tells the application that its endpoint has stopped. Its documentation
  says that after a hand-over it completes once the container is disposed and the lock released.

Why this much and no more, by Compze's rules on public API: only the endpoint knows its process lock, when its stop has
ended and when its container is released, and only an ask beside the lock works between machines without a thread
waiting. No new type, and nothing on the store. The watch runs only for an endpoint that declares the hand-over: two small
statements a second, which an endpoint that never hands over doesn't pay.

## As built

### The new process: its claim asks, and waits

`EndpointProcessLock.AcquireAsync` claims through `IDatabaseProcessLocks.TryTakeAskingItsHolderAsync`:

1. It tries the endpoint's lock once. Free, it takes it, and asks nothing.
2. Refused, it takes the asking lock, `Asking for Compze.Tessaging.Endpoint:{name}`, recording itself as its holder: "for
   running the endpoint Hub, once its holder lets go of it, by process 4242 (ClaudeTooling) on MACHINE, since …". While
   another process asks, it waits for that ask to end before it asks, within the same wait.
3. It retries the endpoint's lock every 100 ms for the rest of `waitingAtMost`.
4. However that ends, taken, refused, cancelled or failed, it throws the asking session away, which ends it and so
   releases the ask with certainty, and does that before it hands out the hold: a new holder that watches would otherwise
   find its own ask, and hand over to no one.

Refused after the wait, the start throws `EndpointAlreadyRunningInAnotherProcessException`, saying it asked and how long it
waited, naming the holder, and saying that the running process must declare the hand-over too. The start's cancellation
token cancels the wait; a cancelled claim holds nothing.

### The running endpoint: asked, it hands itself over

Once its claim holds the lock, an endpoint declared to hand over watches, on the thread pool and with no ambient
transaction, for an ask: every 500 ms it calls `IDatabaseProcessLocks.WhoAsksForAsync`, which tests whether the asking
lock is held and, if it is, reads the asker's record. A look that fails, as when the database can't be reached for a
moment, is logged at Error, and the watch looks again: a failed look only delays a hand-over, and losing the lock itself is
the fatal failure that stops the endpoint.

The test, which takes nothing, runs on a connection of the database's own pool:

| Engine | The test |
|---|---|
| PostgreSQL | `pg_locks`: an advisory lock, `objsubid = 1`, granted, in the current database, whose `(classid::bigint << 32) \| objid::bigint` is the lock's key |
| MySQL | `IS_USED_LOCK(@LockName) IS NOT NULL` |
| SQL Server | `1 - APPLOCK_TEST('public', @LockResource, 'Exclusive', 'Session')` |

When asked, the endpoint logs who asks, and starts its one stop, with the new starter `StopStarter.AHandOver`, unless a
stop has begun: that stop then releases the lock as any stop does. The watch starts at the claim, so an ask that comes
while the endpoint still starts, such as during long `WhenClaimed` work, interrupts the start, which throws
`OperationCanceledException`, as for any concurrent stop.

The hand-over's stop is the stop `StopAsync` runs, with three differences:

1. **Its first phase after startup stops the watch** (any stop's does).
2. **Once the writers have joined and the tommand runner is closed, it disposes the endpoint's container,** which releases
   the store: the store refuses every later use, and releases its tables once its writes under way have ended.
3. **Then it releases the process lock,** in a `finally`, so also when the container's disposal failed: the endpoint's
   own writers have joined, so its tables are safe, and a store still held is guarded by its own lock. The disposal's
   failure fails the stop.

As at any stop, a stop whose writers didn't join keeps the lock until the process ends, and so doesn't dispose the
container either.

Disposing the container runs the engine's "stop that precedes disposal" first, which joins the engine's one stop: inside
the hand-over's stop it would wait for itself. `LocalTessagingEngine.StopForTheContainersDisposalAsync` returns at once for
a stop a hand-over started.

`Stopped` completes, or faults, once the whole stop has ended, the release included: the application ends its process on
it. What that stop fails on, `Stopped` alone reports, as for a fatal failure. Disposing the endpoint afterwards disposes
nothing more (`Endpoint.DisposeTheContainerOnceAsync` does it once, for the stop or the disposal), and throws only what
disposal always throws, such as failures on background threads. The stop's grace, 30 seconds, and its final join cover
the container's disposal too.

### The new process's exclusive work, before it listens

`WhenClaimed` work runs in the listening phase, right after the claim, before the peer registry and the durable vertical
start. A memory image state store's first load goes there: once the claim is what waits for the old process, the store
can't be loaded before the start, and loading it later would let a handler make the first load, inside a unit of work,
where the store's own code marks a deadlock on the connection pool as a known bug (`TaggregateTableStorage.LoadAll`). Work
that throws fails the start, which then stops the endpoint, releasing its lock.

### Who may take the endpoint from whom

The new process decides, by whether it declares the hand-over. Compze keeps no policy. An endpoint that doesn't declare it
is refused at once while another process runs it, as before, and isn't asked, since it doesn't watch.

## What it does to the guarantees

**One process runs the endpoint; one memory image writes the store:** unchanged. The locks and the store's ownership
generation decide, as before. The hand-over only brings each release sooner, and puts them in order.

**Exactly-once, in-order delivery,** walked through the hand-over:

1. The new process's claim finds the endpoint held, takes the asking lock, and waits.
2. The running endpoint sees the ask within 500 ms. Until then nothing changes: its inbox handles tessages, and their
   units of work commit.
3. It stops. The inbox drains. A try under way either commits, its claim, its success mark and its handler's work as one
   transaction, or it is cancelled and doesn't count. A tessage waiting to be tried again, and those behind it, stay in
   the inbox. A unit of work that began publishing or sending through the endpoint, which every store write in a unit of
   work does, commits or rolls back before the stop goes on, and what it commits is written to the outbox. A later one is
   refused, and rolls back.
4. It disposes its container. The store refuses every later use, and releases its tables once its writes have ended.
5. It releases its process lock.
6. The new process's claim succeeds. In `WhenClaimed`, its store's first load loads what the old process committed. Then
   it listens, and the inbox's recovery scan takes up the tessages left unhandled, in their order.

**By construction:** the old process's whole stop, with every write it can still make, ends before the new process holds
the endpoint. Nothing depends on the order the container created its components in, nor on the application. **No
guarantee is weakened.** A store composed outside its endpoint's container gets nothing from this: its own lock still
guards it.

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

## The specifications

`Compze.Tests.Integration.Tessaging.EndpointHandOver`, `[PCT]`, run on all three databases. Each instance of the endpoint
is a container of its own, cloned from a root that shares one test database: the locks aren't reentrant, so two
containers contend as two processes do. The endpoint, `VocabKeeper`, keeps a vocab in a memory image state store that
waits for no other memory image, and makes its first load in `WhenClaimed`.

- **Handed over:** the second runs, the first has stopped, and the second's first load finds the tables free and reads
  the vocab the first added. This also proves each engine's test sees a held asking lock.
- **The order of the releases:** a component of the first's container is slow to dispose; the second hasn't claimed the
  endpoint while that disposal is held. Releasing the lock before disposing the container, as a mutation, fails it.
- **A write under way:** a unit of work of the first commits as the second starts; the second loads its commit.
- **Tommands in flight:** the first sends itself five deferred tommands and fails every try of the first, so all five
  are unhandled as it hands over; the second appends each number once, in the order sent.
- **The asker gives up:** with a first that doesn't declare the hand-over, the second's start fails after its wait,
  saying it asked and naming the holder, and the first runs on. A third instance that claims the endpoint once the first
  is disposed runs on, unasked: the second's ask ended with its wait. This also proves each engine's test sees a free
  lock.

## For the tooling

```csharp
//TheHubsEndpoint: the hub's endpoint, and the usage endpoint the same way.
builder.HandsOverBetweenProcesses(new WaitTimeout(TimeForTheHolderToLetGo))          //unless a trial build in Magnus's home
       .WhenClaimed((resolver, _) => { LoadItsMemoryImageAndBackUp(resolver); return Task.CompletedTask; });

//RunningHub: no hand-over of its own. It stops when its endpoint has stopped, whyever it stopped.
_ = endpoint.Stopped.ContinueWith(_ => Stop(WhyTheHubStops.ItsEndpointStopped));
```

What it can delete: `HandOverOfTheStore`; `WhoHasTheStore`, `HubOfTheStore` and `IHolderOfTheStore` in
`ClaudeTooling.HoldingTheStore`; the file `state/hand-over-of-the-store.mmf` and the handling of an unreadable one; in
`RunningHub`, the thread that waits without end and the methods around it; the store's
`WaitingForAnotherMemoryImageToReleaseTheStorage` declaration. What changes for it:

- **The new hub's start order:** claim, then load the store and back it up, then serve, all within `StartAsync`.
- **The conversion at an upgrade** has no process of its own to ask the hub. Its natural place is the new build's
  `WhenClaimed`, which runs while no other hub runs. Whether the conversion can run in the hub's process is the tooling's
  to check.
- **A trial build's hub in Magnus's home** that declares no hand-over is refused at once while the published hub runs, as
  now, and the published hub can no longer take the endpoint, or the store, from it.
- **A hub that doesn't hand over in time is no longer killed.** The new hub fails to start, naming the holder.
- **`waitingAtMost` must cover the old hub's whole stop:** the 30-second drain, and up to a minute for the store's
  disposal to wait for writes still under way. The tooling's 10 seconds is short for the worst case.

## Open

- **Whether an ordinary `StopAsync` should also keep the process lock until the container is disposed.** Then a store in
  the container would never be held by a process that no longer holds its endpoint. But a successor would wait for the
  disposal rather than for the stop, and the documented behavior of `StopAsync` changes. Only the hand-over's stop does
  it. The implementation found no reason it matters.
- **A best-effort endpoint** has no process lock, so no hand-over. A store in its container keeps its own lock, as before.
