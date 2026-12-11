# One lifecycle for Tessaging's engine

**Status:** built, 2026-12-09, on the branch `one-lifecycle-for-the-tessaging-engine`, after Magnus's go on topic
`75a97c7ab84e4c1a8f71ec067c4f88c6`. Built as designed, with one refinement, guarantee 7 for an endpoint, and the as-built
notes in [As built](#as-built).

## The headline

**The engine owns the one lifecycle of its container: its one stop, `Stopped`, and the stop on a fatal failure. An
endpoint gives its engine a wire, and the engine's stop then takes the wire down first and releases what the wire holds
last.** `IEndpoint.StopAsync`, `IEndpoint.Stopped` and an endpoint's disposal go to its engine's lifecycle;
`ILocalTessagingEngine`'s members do, in a plain container. Every lifecycle guarantee is then stated and implemented
once, in the engine.

That is (B), in the form our own docs already describe: "an endpoint is the engine of one process given an identity and
a wire". Internally, the wire is what is optional, on the engine. The plain container's engine is the engine given no
wire, so nothing about it needs special-casing.

## Why

The engine's lifecycle is implemented twice today:

- **In a plain container:** `LocalTessagingEngine` (`ILocalTessagingEngine`: `StopAsync`, `AwaitNoTessagesInFlightAsync`),
  the container's disposal stopping it (`TeventObservationDispatcher.StopTheEngineUnlessItHasStoppedAsync`, through
  `StopsThatPrecedeDisposal`), and `AdmissionOfUnitsOfWork`'s reopening after a stop that didn't complete.
- **In an endpoint:** as the last two phases of `Endpoint.Stopping`, over the same `AdmissionOfUnitsOfWork` and
  `TeventObservationDispatcher`, inside the endpoint's own one stop, grace, forced stop, final join, `Stopped`, fatal
  stop and rules for reporting each failure once.

Each guarantee has had to be designed twice, and the gaps recur: disposal that didn't stop the engine, a fatal failure
with nowhere to go, and `StopAsync` called in a unit of work that published.

## What checking the endpoint's last phases found

compze-owner-rep's (B) on the topic left one thing unchecked: whether the endpoint can hand its last phases to the
engine as they are.

- **The engine's own phases, yes.** "Closing it to units of work that would begin publishing or sending" and "draining
  tevent observers" call the same two objects the plain container's stop calls. Only their parameters differ: what the
  refusals name, the observers' patience, and whether a unit of work is exempt from the wait.
- **`Stopped` and the fatal stop can't be the engine's alone if the endpoint wraps it.** Nearly every fatal failure in an
  endpoint is its wire's: the router, the inbox, the transport, the process lock. Stopping on it must take the wire down
  first, and the endpoint's `Stopped` must cover what the wire holds, such as the process lock, released after the
  engine's phases. So a lifecycle that the endpoint calls as a phase can't own them: the endpoint would keep its own, and
  the two lifecycles would stay.
- **So the one lifecycle is the container's, and it lives in the engine.** The engine is what every container has, and it
  is created with the first Tessaging object anything uses. The fatal stop and disposal's stop must exist from then on.
  JAStudio, for one, never resolves `ILocalTessagingEngine`, so a lifecycle created when that is resolved would never
  exist there. An endpoint extends the lifecycle with its wire rather than wrapping it.

## The design

### The model

- **The engine** (`LocalTessagingEngine`, internal) is registered by `RegisterLocalTessagingEngineCore` in every container.
  It owns `AdmissionOfUnitsOfWork`, the `TeventObservationDispatcher` and the container's `FatalFailures`, and it owns
  the lifecycle.
- **A wire** is what an endpoint adds: identity, transport server, announcement, router, delivery, inbox, administration,
  process lock. To the engine's lifecycle, a wire is (internal, sname tentative) `IWireOfTheEngine`, implemented by
  `Endpoint`:
  - **when a stop is requested:** closes remote admission, as `StartOrJoinTheStopAsync` does now;
  - **its take-down, before the engine's own phases:** interrupting and waiting for startup, retracting the address,
    the best-effort handover queues, subscription notifications, remote executions, sending, listening, the inbox and
    the administration tevents, in today's order;
  - **its finish, after them:** draining loopback executions, then settling process ownership;
  - **when the final join expires:** closes loopback admission;
  - **what it still holds,** for the message of a fatal failure while work runs: the process lock;
  - **what it names the stop by:** "Endpoint 'Accounts' (id)";
  - **whether a dynamic observer would miss tevents its peers publish:** the check `isTheEngineOfAnEndpoint` gates today.
- **An endpoint gives its engine its wire** in its constructor, before it can start
  (`LocalTessagingEngine.AttachTheWire`, internal, sname tentative). Attaching asserts that the engine hasn't stopped
  and has no dynamic observer yet. If a fatal failure stopped the engine before then, the endpoint is stopped, and its
  start says so, as for any stopped endpoint.

### What the engine's lifecycle guarantees, each once

1. **One stop, final once begun.** `StopAsync`, disposal and the first fatal failure each start the stop, or join the
   one already begun. Nothing undoes it: a stop that times out or is cancelled goes on. `AdmissionOfUnitsOfWork`'s
   reopening, and its count of stops under way, are deleted.
2. **Its phases:** the wire's take-down, if there is a wire; the engine's own phases; the wire's finish. The engine's
   own phases: close the admission of units of work and wait for those it admitted; then drain the observers, with no
   limit of their own; then refuse everything after. The order is today's endpoint order.
3. **A bounded wait for the caller.** The stop has 30 seconds of grace. Cancelling the caller's token, or a fatal
   failure, ends the grace at once and forces the stop: the wire cancels what it can, its inbox tries and admitted calls.
   Five seconds after forcing, the call throws a `TimeoutException` if work still runs, naming the phase, when each phase
   began, and for the observers' phase the observers still observing. The stop goes on, and `Stopped` completes when it
   ends. A plain engine has nothing to cancel, since observers take no token, so forcing only ends its grace.
4. **`Stopped`** completes when the stop has ended, and faults with what the stop failed on, or with the fatal failures
   that started or met it. A fatal failure while work still runs past the join faults it at once, as now.
5. **Each failure is reported once, by what started the stop:** `IEndpoint`'s rules, unchanged, now for both. A call of
   `StopAsync` throws what the stop failed on. Disposal throws it only when disposal started the stop. A fatal failure the
   engine stopped on by itself is reported by `Stopped` alone.
6. **A stop called in a unit of work that has published or sent through the engine throws at once,** an
   `InvalidOperationException`, and nothing of the stop begins. It is checked on the calling thread, before an endpoint's
   stop moves to a thread of its own.
7. **A disposal in such a unit of work doesn't wait for it, and that unit of work can no longer commit.** A stop run by
   a disposal can't wait for the unit of work the disposal runs in: that one ends only after the disposal. The engine
   then refuses its commit. The stop, on the disposing thread, enlists in that one transaction a
   `VolatileTransactionParticipant` whose prepare throws, so the unit of work rolls back with an exception that says why.
   It does so only when the engine has admitted that unit of work. No other unit of work pays for it. The unit of work's
   existing hooks, `OnCommittedSuccessfully` and `OnCompleted`, can't do it: they run on `TransactionCompleted`, after
   the outcome. So nothing commits through an engine after its stop, by construction.
   **For an endpoint, as built:** its disposal in such a unit of work throws at once and disposes nothing, as its
   `StopAsync` does (guarantee 6). Going ahead would dispose the endpoint's container under work that still uses it,
   its database connection included. A plain container's disposal can't decline, so there the unit of work rolls back.
8. **A dead observer queue ends itself.** An observer queue whose pump dies of a fatal failure, after the task runner has
   reported it (`afterReportingFailure`), drops what was queued for it and stops counting as busy, so every drain and
   every stop completes. The fatal failure names the observer and how many observations were dropped.
9. **The fatal stop is the same stop:** on the first fatal failure, forced. In a plain container, too.
10. **`AwaitNoTessagesInFlightAsync` throws the fatal failure** once the engine has stopped on one, instead of answering
    that nothing is in flight, which would hide the dropped observations.

### What each difference between the two lifecycles becomes

| Difference | Plain container today | Endpoint today | After |
|---|---|---|---|
| **Observers' patience** | 30 seconds for each observer queue. Then `AwaitingConditionTimeoutException`, the stop is undone, and the engine runs on. | None in the phase. The whole stop's grace and join bound the call, and the stop goes on. | The endpoint's: guarantee 3, for both. |
| **Cancelling `StopAsync`** | Ends the wait and undoes the stop: the engine goes on publishing. | Forces the stop, which goes on. | Forces it, for both (guarantees 1 and 3). |
| **`StopAsync` in a unit of work that has published** | Throws at once, and the engine runs on. | Waits out the grace and the join, 35 seconds, and throws `TimeoutException`, the stop then completing once the unit of work ends. | Throws at once, for both (guarantee 6). |
| **Disposal without a stop** | The container's disposal runs the engine's stop first, then disposes its components whatever the stop's outcome. | The endpoint's disposal stops it first, and declines to dispose the container while the stop's work still runs: dispose again once it has ended. | Both go through the one stop. The difference that stays is true to what owns the container: an endpoint owns its container and can decline to dispose it. A plain container always disposes, so what the stop didn't finish within its bound is dropped and thrown, as today. |
| **Disposal in a unit of work that has published** | Not waited for: it commits, then its commit throws, its tevents never observed. | Waited for: 35 seconds, then `TimeoutException`, having disposed nothing. | A plain container: not waited for, and it rolls back at its commit (guarantee 7). An endpoint: throws at once, having disposed nothing, as its `StopAsync` does. |
| **Forced stop and the 5-second join** | None. | Yes. | Both (guarantee 3). |
| **A fatal failure** | Logged as "the endpoint stops", and kept: nothing stops. A dead observer queue fails the next stop or wait 30 seconds later, without the cause. | The endpoint stops, forced, and `Stopped` faults. A dead observer queue never drains: the stop's work never ends, `Stopped` faults with work still running, and an exactly-once endpoint keeps its process lock until the process exits. | Both stop, forced (guarantee 9). A dead queue ends itself, so the stop completes, and the process lock is released (guarantee 8). |
| **The testing host's tracker against the null one** | `NullOpTessagesInFlightTracker`. | The testing host's, or the null one. | Not a lifecycle difference: the engine reports its observation bookkeeping to whatever tracker its composition has. `RegisterLocalTessagingEngineCore` takes the tracker as a parameter, rather than each composition registering it first and the core relying on that. |
| **The builder's `isTheEngineOfAnEndpoint`** | `false`: a dynamic observer may observe anything. | `true`: a dynamic observer must observe what `SubscribeForDynamicObservers` subscribed to. | Not a lifecycle difference either: it is the one place the engine knows it has a wire. It becomes the wire's question: the engine asks its wire, if it has one, whether a dynamic observer would miss tevents its peers publish. The flag on `LocalTessagingEngineBuilder`, `TessageHandlerRegistrations` and `TessageHandlerRoster` goes. |
| **What the refusals name** | "The LocalTessagingEngine of the container", or of its disposal. | "Endpoint 'Accounts' (id)". | The engine names the stop, by its wire's name when it has one. |

### A dynamic observer's end that waits for its call under way

Magnus's go on topic `1fb06e8f689c4599ac9257e4ef78d373`, forwarded by compze-owner-rep, 2026-12-09. An observer that
reacts to a commit by publishing has no way to know when its work has ended. The stop refuses its publication from the
stop's beginning, and the refusal fails the stop, as the background failure of the observer. The tooling's hub hit it,
and counts its publications under way meanwhile (`CommitObservationForCloyd`, marked `todo:compze:`).

**Chosen: an opt-in end that waits.**

```csharp
public interface IDynamicTeventObservers
{
   //review-naming: IDynamicTeventObservation, what ObserveTevents returns: still an IDisposable.
   IDynamicTeventObservation ObserveTevents(Action<ITeventObservationRegistrar> observe);
}

public interface IDynamicTeventObservation : IDisposable
{
   ///<summary>Ends the observers, as disposing does, then waits, holding no thread, until no call of theirs is under way.<br/>
   /// So once it completes, nothing they do runs any more, such as a publication, and the engine can be stopped.</summary>
   ///<param name="cancellationToken">Ends the wait. The observers have ended all the same, and the call under way goes on.</param>
   ///<exception cref="InvalidOperationException">Called from inside one of these observers' own calls, which it would wait for.</exception>
   //review-naming: EndAsync, the end that waits, beside Dispose, the end that doesn't.
   Task EndAsync(CancellationToken cancellationToken = default);
}
```

- **`Dispose` stays as it is,** never waiting, so that a view disposed on its UI thread can't deadlock with a call
  waiting for that thread. Today's callers compile unchanged: what `ObserveTevents` returns is still an `IDisposable`.
- **A method, not `IAsyncDisposable`:** `using` and `await using` would quietly differ in whether they wait.
- **Called from inside its own call, it throws at once:** it would wait for itself. That matches `StopAsync` in a unit
  of work that has published (guarantee 6).
- **A caller may block on it.** The tooling ends its observations in a synchronous cancellation callback. So the task
  completes on the thread whose call returned, with no continuation that needs a free thread-pool thread.

**Rejected: the stop lets an observer's own publications through while it drains the observers.** Consumers would need
nothing, but:

- **The stop's guarantee would get an exception.** "From the stop's beginning, nothing begins publishing through the
  engine" would become "nothing but what an observer begins". The engine would have to recognize an observer's units of
  work by a marker in their execution context, and the walk through exactly-once in-order would have a new path to cover.
- **In an endpoint, the observers drain after the wire is down,** deliberately, so that nothing new arrives during the
  drain. A publication let through then can't reach another endpoint. The tooling's publications to Cloyd are exactly
  such publications: refused loudly today, they would go nowhere quietly.
- **Observers whose publications other observers observe** would keep the stop going for as long as they chain.
- **The waiting belongs where the knowledge is:** the observer's owner knows when its work should end, as the hub
  does when its stop begins.

**What it leaves as it is:** a composed observer, declared at composition, lives as long as the container and has no
such end. Its publications during the stop's drain are still refused and reported, as documented today. An observer
that publishes and must finish before the stop is a dynamic one, ended with `EndAsync` first.

### The public API after it

```csharp
public interface ILocalTessagingEngine
{
   ///<summary>Completes when the engine has stopped: its stop has refused every unit of work that would begin publishing,<br/>
   /// waited for those that began before, and its observers have observed every tevent committed. Faults with the failure<br/>
   /// the stop ended on, or with the fatal failure in the engine's own machinery that stopped it.</summary>
   //review-naming: ILocalTessagingEngine.Stopped, as IEndpoint.Stopped, whose own review-naming comment names Completion,
   //   as in TPL Dataflow and channels, as the other candidate.
   Task Stopped { get; }

   ///<summary>Stops the engine for good: ...as now, until the observers have caught up. Final once begun. Waits at most 30<br/>
   /// seconds, then 5 more after forcing, and then throws a TimeoutException naming the observers still observing, while the<br/>
   /// stop goes on and Stopped completes when it ends.</summary>
   ///<param name="cancellationToken">Forces the stop: ends its 30 seconds of grace at once. The stop goes on.</param>
   Task StopAsync(CancellationToken cancellationToken = default);

   ///<summary>As now. Throws the fatal failure once the engine has stopped on one.</summary>
   Task AwaitNoTessagesInFlightAsync(CancellationToken cancellationToken = default);
}
```

- **New public snames,** each marked `review-naming:`: `ILocalTessagingEngine.Stopped`; from increment 7,
  `ILocalTessagingEngineBuilder`, the declaration interface both builders implement; from increment 8,
  `IDynamicTeventObservation` and its `EndAsync`. Nothing else new is public.
- **One changed signature:** `IDynamicTeventObservers.ObserveTevents` returns `IDynamicTeventObservation` rather than
  `IDisposable`. Every caller in JAStudio and the tooling compiles unchanged, as the result is still an `IDisposable`;
  a consumer recompiles against the new package, as for any release.
- **Changed public behavior:** cancelling `ILocalTessagingEngine.StopAsync` forces the stop rather than undoing it, and a
  stop that overruns throws `TimeoutException` rather than `AwaitingConditionTimeoutException`. `IEndpoint.StopAsync`
  in a unit of work that has published or sent throws at once. A unit of work that disposes a container or an endpoint
  it has published through rolls back; an endpoint disposed in such a unit of work throws at once.
- **`IEndpoint` keeps its members.** Its `StopAsync`, `Stopped` and disposal's stop are its engine's lifecycle's.
- **An endpoint doesn't expose its engine:** its container has no `ILocalTessagingEngine`, as now. `IEndpoint` already is
  its engine's lifecycle, so a second door to the same stop would add nothing. And the engine's
  `AwaitNoTessagesInFlightAsync` sees only the observer queues: in an endpoint it would answer that nothing is in flight
  while its inbox, its outbox or the wire still hold tessages. The testing host's wait is the endpoint's.
- **No shared public interface for the two lifecycles,** such as one `IEndpoint` and `ILocalTessagingEngine` would both
  extend. Deskmancer's shutdown chooses between the two in two lines, and the interface would be public surface that
  only saves those.

### The internal structure

- `Engine/_private/LocalTessagingEngine.cs`: the engine of every container, registered by
  `RegisterLocalTessagingEngineCore`, and as `ILocalTessagingEngine` by `LocalTessagingEngineRegistrar.LocalTessagingEngine`
  alone. It is created with its parts, so it exists whenever anything of Tessaging does.
- `Engine/_private/LocalTessagingEngine.Stopping.cs`, `.StopTimeline.cs`: `Endpoint.Stopping`, `Endpoint.StopTimeline`
  and `Endpoint.StopStarter` moved, with the endpoint's `CompleteStopped`, `ReportFatalFailureWithWorkStillRunning`,
  `WhatOnlyDisposalReportsOfTheStop` and the fatal trigger, `StopOnTheFirstFatalFailureAsync`. The phases they run are the
  wire's take-down, the engine's own phases and the wire's finish.
- `IWireOfTheEngine`, implemented by `Endpoint` out of what are now its phases in `Endpoint.Stopping.RunPhasesAsync`.
- `Endpoint` keeps its start, its lifecycle gate with the start, its container's release and its wire. Its internal
  members that the testing host reads, such as `StoppingFinished` and `WaitingAfterStopTimeout`, forward to the engine.
- `EndpointStoppedOnFatalFailureException` (internal) becomes the one exception of a fatal stop, naming what stopped:
  `StoppedOnFatalFailureException`, as built.
  `FatalFailures` logs what stops, rather than "the endpoint stops".
- `TeventObservationDispatcher.StopTheEngineUnlessItHasStoppedAsync` goes: the engine adds its disposal stop to the
  container's `StopsThatPrecedeDisposal`, which starts or joins the one stop, and reports only what no one else did.

## The walk through exactly-once in-order

- **The endpoint's phases keep their order and their code.** What moves is what runs around them: the grace, the forced
  stop, the join and the reporting. The process lock is still released last, after the engine's phases and the writers'
  join.
- **A stop in a unit of work that has published or sent** now throws before anything begins. Nothing delivered or stored
  changes.
- **A disposal in such a unit of work:** in an endpoint, as built, it throws at once and disposes nothing, so the
  endpoint keeps its process lock until the unit of work has ended and a later stop or disposal releases it. Before, in
  an exactly-once endpoint, the disposal waited for it; had it not, the unit of work could have committed outbox rows
  after the endpoint gave its database to its next process. In a plain container, which has no process lock, the unit of
  work rolls back. The participant's prepare runs before a database's commit in the unit of work's transaction, so its
  refusal rolls the database's work back: `TaggregateUnitOfWork` already depends on that order, writing its tevents to the
  database in the same step.
- **A dead observer queue drops what was queued for it.** Observation is queued once, as a tevent commits or arrives,
  and isn't stored or queued again at the next start, so a crash already loses what an observer had yet to observe. The
  drop is no worse than a crash. And the stop then completes and releases the process lock, where today it keeps it
  until the process exits.

## What it costs consumers

One consumer line changes: a method that names `LocalTessagingEngineBuilder`, which is internal since increment 7,
names `ILocalTessagingEngineBuilder` instead. The tooling's `ContainerOfTheTooling.EveryHandlerOfTheTooling` is the
one such method found. One member is added to an interface that only Compze implements.

- **JAStudio** (`AppBootStrapper.ComposeTheTessagingEngine`): composes the plain engine, never calls `StopAsync`, and
  relies on the container's disposal; a specification calls `AwaitNoTessagesInFlightAsync`. What changes for it: its
  engine stops on a fatal failure, refusing every publish with the failure as the cause, and it may watch `Stopped`.
- **Deskmancer** (`ApplicationBootstrapper`, `ExternalObservationEndpoint`): the plain launch calls `StopAsync()` with no
  token, on the UI thread; the observed launch stops and disposes a `BestEffortEndpoint`. Neither path changes. It may
  watch `Stopped` in the plain launch.
- **The tooling's specifications** (Cloyt, `C:\Dev\Cloyt`): `RecordsOfOurAigentsOfAScenario` composes the plain engine, and
  specifications call `AwaitNoTessagesInFlightAsync`. No change. The hub runs as an endpoint: there, a `StopAsync` in a
  unit of work that has published throws at once instead of after 35 seconds.
- **None cancels `ILocalTessagingEngine.StopAsync`,** whose meaning changes.

Compze.Tessaging is alpha: the release is a minor version with these behavior changes in its changelog.

## Is (A) better after all?

No. (A) was: only endpoints, with the wire optional, and `ILocalTessagingEngine` gone from the public API. Built this
way, (B) has (A)'s one engine, with the wire optional, inside. What (A) would add is only that every in-process user pays
for an endpoint: a declaration class, an `EndpointId`, a start, and disposal that is only asynchronous. And a generic
host could no longer be given the container through `MicrosoftServiceProviderFactory` or
`CompzeAutofacServiceProviderFactory`, since an endpoint's declaration builds and owns its container. And it would name "endpoint" something with no wire, which our own definition of
an endpoint contradicts.

What stays different between the two compositions is true of them and sits at one seam each: whether the engine has a
wire, whether the container's owner can decline to dispose it, and which public interface the lifecycle is reached
through.

## Increments

Each builds, passes the tests that cover it, and is committed and pushed on its own.

1. **A dead observer queue ends itself** (guarantee 8), in both compositions. It fixes the endpoint's stop that never
   ends today. An internal specification kills a pump with a tracker that throws.
2. **The engine owns its own phases.** `LocalTessagingEngine` is registered in every container. The endpoint's two
   phases call its stop, and the endpoint's `StopAsync` checks guarantee 6 on the calling thread. The core takes the
   tracker as a parameter.
3. **The lifecycle moves into the engine, the endpoint's behavior unchanged.** `Stopping`, `StopTimeline`,
   `StopStarter`, the reporting rules and the fatal trigger move. The endpoint gives its engine its wire. A pure
   refactoring, verified by the endpoint specifications as they are.
4. **The plain container uses it.** Guarantees 1 to 5, 9 and 10 for the plain engine, and `ILocalTessagingEngine.Stopped`.
   The reopening goes. The specifications of cancelling a stop and of a stop that overruns change to the new behavior,
   and the fatal stop gets internal specifications that report to `FatalFailures`, as the endpoint's have.
5. **A disposal in a unit of work rolls it back** (guarantee 7), for both, with the verification above first.
6. **`isTheEngineOfAnEndpoint` goes**, into the wire's question.
7. **One declaration interface for both builders** (Magnus's go on topic `944ffcdb534d420db981c4909800354b`, forwarded by
   compze-owner-rep, 2026-12-09). A public interface with `RegisterTessageBusHandlers`, `RegisterTypermediaHandlers` and
   `ObserveTevents`, each returning the interface, implemented by `LocalTessagingEngineBuilder` and `EndpointBuilder`. One
   consumer method then declares an application's handlers for a plain container and for an endpoint. The sname I'd
   choose is `ILocalTessagingEngineBuilder`, marked `review-naming:`: an endpoint's builder builds its engine too, since an
   endpoint is the engine given a wire. `EndpointBuilder` keeps its own methods returning `EndpointBuilder` for its chains,
   and implements the interface's explicitly. Removes Deskmancer's "Keep in sync" duplicate and the tooling's
   twice-declared handlers; compze-owner-rep tells their owners at release.
8. **A dynamic observer's end that waits for its call under way** (Magnus's go on topic
   `1fb06e8f689c4599ac9257e4ef78d373`, forwarded by compze-owner-rep, 2026-12-09): `IDynamicTeventObservation.EndAsync`,
   as above. At release, the tooling deletes its count of publications under way in `CommitObservationForCloyd`, and
   compze-owner-rep tells tests-move-to-in-memory-doubles.
9. **Docs and the release:** `in-one-process.md`'s "Stopping" and its declaration block, `endpoints.md`'s lifecycle,
   `observing-tevents.md`'s dynamic observers, `ILocalTessagingEngine`'s, `IEndpoint`'s and `IDynamicTeventObservers`'
   doc comments, `fatal-failures-stop-the-endpoint.md`'s "Open", the changelog. Before releasing, a run of the flake-hunt workflow on the specifications of the stop, the forced stop and the
   fatal stop: one CI pass says little about races. Released through compze-owner-rep.

Increments 3 and 4 carry the risk: they move the endpoint's most worked-over code. Increment 3 changes no behavior, so
the endpoint's specifications, those of forced stops, timeouts and fatal stops included, verify it as they stand.

## As built

- **Increments 1 to 8** are commits 9747001fe, 02eb62a52, 7dbda3b5b, b3e1e407a, 48a718ffa, 312de0a17, 156acbc3e and
  02b2b63aa.
- **Guarantee 7 for an endpoint:** its disposal in a unit of work that has published or sent through it throws at once,
  as above.
- **`LocalTessagingEngineBuilder` became internal,** in `Engine._private`, with increment 7: with the interface public,
  the class was a second public name for the same declaration. `LocalTessagingEngineRegistrar.LocalTessagingEngine` takes
  an `Action<ILocalTessagingEngineBuilder>`.
- **`EndAsync` tells a call from inside its own observers** by an `AsyncLocal` set for each observer call. Work an
  observer's call starts, such as a `Task.Run`, inherits it, and `EndAsync` called there throws too. Its task is
  completed by the thread that runs the end of the last call under way, not by a continuation queued after it. An
  asynchronous observer whose last await completed on a thread outside the pool still needs a pool thread to resume on
  before the call ends, as every observer call does.
- **A cancelled stop of a plain engine whose observer hangs** now waits the forced stop's five-second final join before
  it throws, where it used to return at once, the stop undone.

## Noticed, and left out of this design

- **Two ways to tell observations in flight:** `AwaitNoTessagesInFlightAsync` waits for the dispatcher's queues, and the
  testing host counts them through its tracker.
- **`AwaitNoTessagesInFlightAsync` waits 30 seconds for each queue,** not 30 for the whole wait, as a stop will.
