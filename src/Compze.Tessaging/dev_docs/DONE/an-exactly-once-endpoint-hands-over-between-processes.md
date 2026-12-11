# An exactly-once endpoint hands over between processes

**Built, 2026-12-10,** on Magnus's yes to the design on topic `adf313065cef41478d1a9e7dea3364ba`, and changed the same day
by compze-owner-rep's review: where `WhenClaimed` runs, the hand-over's own budget for the container's disposal, the
watch's cancellation and its logging, the asking claim's end and its refusals. The public names,
`HandsOverBetweenProcesses` and `WhenClaimed` (first `OnceClaimed`, which read as "one time" too), are marked
`review-naming:`.

Extended the same day: asked, the endpoint first runs the work its declaration gives with `WhenAskedToHandOver`, so the
application can stop its own work before the stop. See
[an endpoint runs work when asked to hand over](an-endpoint-runs-work-when-asked-to-hand-over.md).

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

- **`HandsOverBetweenProcesses`:** declared at most once, with a wait that is positive and finite. An endless wait would
  hold the asking lock for good, hiding a holder that never answers, such as one that doesn't declare the hand-over, and
  keeping every other asker waiting behind it: a start that must go on retries. Every process of the endpoint that should
  take it over, or give it up, declares it.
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
3. It retries the endpoint's lock every 100 ms for the rest of `waitingAtMost`. The ask is held as a lock is, by a
   `DatabaseProcessLockSession`, whose ping keeps the asking session alive every 30 seconds: covering the holder's whole
   stop, `waitingAtMost` is over 2.5 minutes, near what reaps idle sessions waits, such as a cloud load balancer's idle
   timeout of 4 minutes.
4. However that ends, it ends the ask before it hands out a hold: it releases the asking lock with a statement, which the
   server has done when it returns, and the asking session goes back to its driver pool, holding no lock. Ending the
   session alone would release the ask only once the server noticed, and a new holder that watches could find its own ask
   meanwhile, and hand over to no one. The wait and the release run through a `FailureGatherer`: should either fail, or the
   ping find the asking session dead, so that the server may still hold the ask, the session that took the endpoint's lock
   is thrown away too, no hold is handed out, and every failure is thrown.

What the take came to, `AskingTake` says: taken, refused once it had asked for how long, or refused without ever asking.
Refused, the start throws `EndpointAlreadyRunningInAnotherProcessException`, naming the holder, and saying which: the
holder didn't answer within the time this process asked, and answers only if it declares the hand-over, by stopping,
disposing its container and releasing the lock; or this process never asked, as another process asked all the time it
waited. The start's cancellation token cancels the wait; a cancelled claim holds nothing.

### The running endpoint: asked, it hands itself over

Once its claim holds the lock, an endpoint declared to hand over watches, on the thread pool and with no ambient
transaction, for an ask: every 500 ms it calls `IDatabaseProcessLocks.WhoAsksForAsync`, which tests whether the asking
lock is held and, if it is, reads the asker's record. A look that fails, as when the database can't be reached for a
while, is logged, and the watch looks again: a failed look only delays a hand-over, an endpoint that can't see an ask still
serves, and losing the lock itself is the fatal failure that stops the endpoint. The log reports a run of failed looks
once, again each failure that differs by its type or message, and the look that succeeds again, with Compze.Internals.SystemCE's
`IFailuresReportedOncePerRun` (topic `eef92eeb9ec94391a357b76f5f1d9164`). The stop's first phase cancels
the watch, and the watch's token reaches the look's connection and both its statements, so a hung look doesn't delay a
stop.

The test, which takes nothing, runs on a connection of the database's own pool:

| Engine | The test |
|---|---|
| PostgreSQL | `pg_locks`: an advisory lock, `objsubid = 1`, granted, in the current database, whose `(classid::bigint << 32) \| objid::bigint` is the lock's key |
| MySQL | `IS_USED_LOCK(@LockName) IS NOT NULL` |
| SQL Server | `1 - APPLOCK_TEST('public', @LockResource, 'Exclusive', 'Session')` |

When asked, the endpoint logs who asks, and starts its one stop, with the new starter `StopStarter.AHandOver`, unless a
stop has begun: the asker then gets the endpoint once that stop has ended and the endpoint is disposed, as after any
stop (below, "Every stop keeps the lock until the endpoint is disposed"). The watch starts at the claim, so an ask that comes
while the endpoint still starts, such as during long `WhenClaimed` work, interrupts the start. The start then throws
`EndpointHandedOverDuringItsStartException`, internal, which says another process asked for the endpoint during the
start, so the endpoint hands itself over instead of starting: an `OperationCanceledException`, which a concurrent stop
that the application asks for, by `StopAsync` or a disposal, still gives, would read as the caller's own cancellation. A
fatal failure during the start no longer gives one either: see `fatal-failures-stop-the-endpoint.md`. Its caller can't recover the endpoint, so the
type stays internal.

The hand-over's stop is the stop `StopAsync` runs, with three differences:

1. **Its first phase after startup stops the watch** (any stop's does).
2. **Its phases end once the writers have joined and the tommand runner is closed,** without releasing the lock, as
   every stop's now do.
3. **Then the stop hands the endpoint over** (`IWireOfTheEngine.HandOverAsync`), outside the phases' 30-second grace and
   5-second final join, within `Stopping.HandOverBudget`, two minutes of its own: it disposes the endpoint's container,
   which releases the store, as the store refuses every later use and releases its tables once its writes under way
   have ended; then it releases the process lock, in a `finally`, so also when the container's disposal failed: the
   endpoint's own writers have joined, so its tables are safe, and a store still held is guarded by its own lock. The
   disposal's failure fails the stop.

A hand-over that outlives its budget is logged as Critical as it overruns, fails the stop's attempt at once, keeps the
lock until the disposal ends, and then faults `Stopped` with the timeout: as a stop's work that outlives its final join
does. As at any stop, a stop whose writers didn't join keeps the lock until the process ends, and so doesn't dispose the
container either.

Once the stop is forced, the hand-over has no more than the final join, as the phases have: the join begins when the
stop is forced, before or during the hand-over, and whatever of the stop still runs 5 seconds later has outlived it
(`Stopping.TheEndOfTheFinalJoinAsync`). So `StopAsync` with a cancelled token, joining a hand-over, throws its
`TimeoutException` 5 seconds after the cancellation, as `IEndpoint.StopAsync` promises. And a fatal failure, which forces
the stop, faults `Stopped` at once with the work still running, as after the phases' final join
(`Stopping.FailTheAttemptWhileItRunsAsync`): the lock's session dying under a slow disposal frees the lock on the
server, and an application that ends its process on `Stopped` must learn of it then, not once the disposal ends. The
stop forces itself on the first fatal failure (`Stopping.ForceOnTheFirstFatalFailureAsync`), since the engine's own watch
for one ends once the container's disposal disposes the engine. Whatever forces it, the stop never releases the lock
before the disposal has ended. A disposal of the endpoint that joins the hand-over isn't forced, and waits for it,
within its budget.

Disposing the container runs the engine's "stop that precedes disposal" first, which joins the engine's one stop: inside
the hand-over's stop it would wait for itself. `LocalTessagingEngine.StopForTheContainersDisposalAsync` returns at once for
a stop a hand-over started.

`Stopped` completes, or faults, once the whole stop has ended, the release included: the application ends its process on
it. What that stop fails on, `Stopped` alone reports, as for a fatal failure. Disposing the endpoint afterwards disposes
nothing more (`Endpoint.DisposeTheContainerOnceAsync` does it once, for the stop or the disposal), and throws only what
disposal always throws, such as failures on background threads. A hand-over whose disposal is slow, but within its
budget, reports no failure.

### The new process's exclusive work, before it handles anything

`WhenClaimed` work runs in the listening phase, once the claim holds the lock, the peer registry has loaded the peers the
endpoint has met, the inbox has opened and the outbox's storage is ready; and before the inbox handles anything and the
transport server listens. Opening the inbox readies its storage, runs the recovery scan, which takes what the previous
process left unhandled into the line, and opens the admission of the tommands the endpoint sends itself behind those; its
handling starts only after the work (`IInbox.OpenAsync`, `IInbox.StartHandling`). A memory image state store's first
load goes there: once the claim is what waits for the old process, the store can't be loaded before the start, and
loading it later would let a handler make the first load, inside a unit of work, where the store's own code marks a
deadlock on the connection pool as a known bug (`TaggregateTableStorage.LoadAll`). Work that throws fails the start,
which then stops the endpoint, releasing its lock.

What the work publishes or sends in a unit of work is delivered as from any other unit of work. A tevent gets receiver
rows for the subscribers the endpoint remembers, with their next per-pair sequence numbers, in the work's transaction; the
router's streams deliver it from the backlog once the endpoint sends. A tommand to another endpoint binds to a handler
the endpoint remembers. A tommand to itself takes its place behind what the previous process left unhandled. The work
meets no peer anew: a tevent reaches no subscriber the endpoint hasn't met, and a tommand to a handler never met waits
out the endpoint's patience and fails. Until the review, the work ran right after the claim: what it published was saved
with no receivers, its tommands to itself were refused, and on a fresh database the outbox's tables didn't exist yet.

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
6. The new process's claim succeeds. Its inbox opens, and the recovery scan takes the tessages left unhandled into the
   line, in their order. In `WhenClaimed`, its store's first load loads what the old process committed, and what the work
   sends itself takes its place behind those. Then the inbox handles the line, in order, and the endpoint listens.

**By construction:** the old process's whole stop, with every write it can still make, ends before the new process holds
the endpoint. Nothing depends on the order the container created its components in, nor on the application. **No
guarantee is weakened.** A store composed outside its endpoint's container gets nothing from this: its own lock still
guards it.

**What remains, availability only:**

- A new process that crashes after its ask was seen leaves no process running the endpoint until the next start.
- Two new processes that start at once may take the endpoint from each other once, before one of them is left.
- The old process's stop and its container's disposal have to end within the new process's `waitingAtMost`. Otherwise
  the new process fails to start, and the next start tries again.

## Every stop keeps the lock until the endpoint is disposed

Magnus's yes, 2026-12-10, on topic `6998d2a6ae6a4c23b53b893b88a332da`, forwarded by compze-owner-rep: the review's
finding 7. A stop already under way when an ask came, such as one `StopAsync` began, released the lock at its end,
before the container was disposed, so the new process could claim the endpoint while the old store still held its
tables.

So no stop releases the lock now. A stop whose writers join leaves it to be released once the container is disposed
(`ExactlyOnceEndpoint.ReleaseTheProcessLockAsync`), which `Endpoint.DisposeTheContainerOnceAsync` does after the
container's disposal, once, for the hand-over and for the endpoint's disposal alike. A disposal that joins a hand-over
returns once the release has ended. A stop whose writers didn't join keeps the lock until the process ends, as before.

What it changes for consumers: a stopped exactly-once endpoint holds its process lock until it is disposed. A host, or
a specification, that starts an endpoint anew in the same process disposes the old instance first; one that only stops
it is refused the claim, or, declaring the hand-over, waits for the disposal. A cancelled or failed start stops the
endpoint, and its disposal releases the lock.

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
  are unhandled as it hands over; the second, which sends itself a sixth in `WhenClaimed`, appends each number once, the
  first's five in the order sent, then its own.
- **A slow disposal:** the first's container takes 36 seconds to dispose, past the stop's grace and final join; the
  first's `Stopped` completes without failure, and the second runs. Disposing inside the phases, as a mutation, fails it
  with the `TimeoutException` the review found. Marked `[LongRunning]`.
- **A forced stop during a slow disposal:** stopping the first with a cancelled token while its container's disposal is
  held throws a `TimeoutException` naming the disposal, within the final join.
- **A fatal failure during a slow disposal:** the first's process lock's session is ended while its container's disposal
  is held; once the lock's ping finds it dead, the first's `Stopped` faults, saying the lock's loss has been reported,
  while the disposal is still held. Marked `[LongRunning]`: the ping comes every 30 seconds.
- **The asker gives up:** with a first that doesn't declare the hand-over, the second's start fails after its wait,
  saying the holder didn't answer its ask, that only a process that declares the hand-over answers, and naming the
  holder, and the first runs on. A third instance that claims the endpoint once the first is disposed runs on, unasked:
  the second's ask ended with its wait. This also proves each engine's test sees a free lock.
- **Behind another's ask:** a third instance starts while a second asks; its start fails saying it never asked, as
  another process asked all the time it waited.
- **An ask during the start:** a second instance is held in its `WhenClaimed` work while a third asks; the second's start
  fails saying another process asked during it, with no `OperationCanceledException`, and the third runs.
- **Stopped, not disposed:** a first that doesn't declare the hand-over is stopped; a second's start is refused, naming
  the first. Once the first is disposed, a third runs, and its first load reads the vocab the first added.
- **An ask during an ordinary stop:** the first is stopped as a second that hands over starts; the second hasn't
  claimed the endpoint once the stop has ended, nor while the first's container's disposal is held, and its first load
  then reads the vocab: the race that made every stop keep the lock until the endpoint is disposed.
- **Declaring it:** an endless wait, and no wait, are refused.

Beside them, `Compze.Tests.Integration.Tessaging.EndpointLifecycle`: a tevent an endpoint publishes in `WhenClaimed`
reaches a subscriber in another endpoint once, after both restart, and the one published at the first start, before they
had met, never does. Running the work before the storage, as a mutation, fails it and the tommands' specification.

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
- **`waitingAtMost` must cover the old hub's whole stop:** the 30-second drain, and the container's disposal, which waits
  for the store's writes still under way, within its two-minute budget. The tooling's 10 seconds is short for the worst
  case.

## Open

- **A best-effort endpoint** has no process lock, so no hand-over. A store in its container keeps its own lock, as before.
