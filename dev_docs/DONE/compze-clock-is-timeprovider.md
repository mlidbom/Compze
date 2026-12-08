# Compze's clock becomes .NET's TimeProvider

Status: done. Decided with Magnus on topic 30163ce11d754287929bd5560febe446 (2026-12-08), built on his go, and released
from main 640879832 (Create Releases run 48025576227, 2026-12-08). Built: the container's default clock (282df5f57),
the inbox on it (1f86fa106), the document database (8c16a292c), the interners and the endpoint catalog on the machine's
time (ff9634e7f, 4086bacd6), Tessaging's public instants as `DateTimeOffset` (eaff9adc4), the taggregates per decision 1
(5b7a888f9 to e203c2478), `Compze.Abstractions.Time` deleted (08a90a9e6), and the black-box specification (600bbf8e4).
The same day Magnus approved the public snames chosen in the work, on the same topic: "I think those will all do for
now". They are `TaggregateDependencies`, `ITaggregateInstantiator.Create<TTaggregate>()`, Typermedia's
`TommandApi.Create<TTaggregate>()` and `CreateTaggregate<TTaggregate>`, `MarkedFailedAt`, `ReadFailedTessagesFrom`,
`PublishAt`'s `earliestHandlingTime`, `FailedTessagesMarkedSince` and `FailedTessagesOf`'s `markedSince`, and
`UtcTimeStamp`, kept.

How decision 1 was built, beyond what it says:

- **`ITaggregateStoreUpdater.Add` is gone,** and with it `ITaggregate.Commit` and the list of not yet committed tevents
  every taggregate kept. A store follows a taggregate it created from the start, so nothing needs the tevents a taggregate
  published before a store knew it. Magnus's `todo:` on `Commit` (2026-11-16) is resolved.
- **The tevent store declares a class by a factory only.** A registration form, like the memory image state store's, is
  left for when a tevent store's taggregate needs services of the container.
- **`TaggregateDependencies` is resolvable from the container:** a memory image state store's registration form needs it.
  Compze's own unit specifications of taggregates no store keeps build theirs with a container's, whose tevent store
  keeps no class (`ContainerTaggregateDependencies`), and follow their tevents with `TeventsPublishedBy`.
- **`SnapshotRoundTrip`'s factory is handed the `TaggregateDependencies`** of the taggregate it copies.
- **Typermedia's `TommandApi.Add(taggregate)` is `Create<TTaggregate>()`,** a tommand whose result is the new taggregate.

## The goal

A consumer hands Compze one clock: the `TimeProvider` in the container. Their tests register a `FakeTimeProvider`
(Microsoft.Extensions.TimeProvider.Testing), and their code and Compze's see the same time: moving it makes a scheduled
tevent come due, and stamps tevents with the moved time.

Compze's own time source goes: `IUtcTimeTimeSource`, `DateTimeNowTimeSource`, the static `UtcTimeSource` with
`TestingTimeSourceAdapter`, and `ManualUtcTimeSource`, all in `src/Compze.Abstractions/Time`. They do less than the BCL's
`TimeProvider`, which gives timestamps and timers too, and which `Task.Delay`, `CancellationTokenSource` and
`PeriodicTimer` accept.

## The public API, before and after

| Before | After |
|---|---|
| `IUtcTimeTimeSource`, `DateTimeNowTimeSource` | Gone. Compze's components take `TimeProvider` from the container. |
| `UtcTimeSource.UtcNow`, `UtcTimeSource.Test` (`TestingTimeSourceAdapter`, `TimeSourceOverride`) | Gone. Nothing static. |
| `ManualUtcTimeSource` | Gone. A test registers a `FakeTimeProvider`. |
| `EndpointBuilderCE.UseInboxTimeSource`, `UseFailureMarkTimeSource` (Compze.Tessaging.Hosting.Testing) | Gone. A test registers its `FakeTimeProvider` in the endpoint's `Registrar`. |
| `ITaggregateTevent.UtcTimeStamp`: stamped at publish from the static | Stamped at publish from the clock the taggregate was built with: [decision 1](#1-how-a-taggregates-tevents-get-their-time). |
| A taggregate is built with `new` by the consumer's code | Built by the store it goes into, `ITaggregateStoreUpdater.Create<TTaggregate>()`, whose constructor takes a `TaggregateDependencies` (working name) and passes it to `Taggregate`'s. |
| `PublishAt`, `PublishAtAsync`, `EndpointAdministration.FailedTessagesMarkedSince`, `FailedTessagesOf`, `FailedTessage.MarkedFailedUtc`: `DateTime` with `Kind` `Utc` | Read against the endpoint's `TimeProvider`; `DateTimeOffset` if [decision 4](#4-datetimeoffset-at-the-public-boundary) says so. |

Added: `TaggregateDependencies`, `ITaggregateInstantiator` and `ITaggregateStoreUpdater.Create`, for decision 1. For the
clock itself the consumer's API is the BCL's `TimeProvider` and the container's ordinary registration,
`Singleton.For<TimeProvider>().Instance(clock)`.

## Decisions

### 1. How a taggregate's tevents get their time

**Today:** `Taggregate.PublishCore` stamps each tevent from the static `UtcTimeSource`, and `TaggregateTevent`'s
initializer stamps every tevent at construction. Both run in the consumer's domain code, where there is no container.

**History:** until 2025-10-30 (commit `cc8c344c2`, "checkpoint", no reason recorded) `Taggregate` took an
`IUtcTimeTimeSource` in its constructor, the container registered one, and `TeventStoreUpdater` overwrote each
taggregate's with the container's (`ITaggregate.SetTimeSource`) when it saved or loaded it. The sample's `Account()`
passed `new DateTimeNowTimeSource()`. So even then the store's clock won, and the constructor's covered only the tevents a
new taggregate published before it was saved: with real time, in practice.

**Dependency injection for taggregates today:** the memory image state store builds every instance it restores through
the container, when the class is declared with a `TrackedTransient` registration taking singleton services
(`Given_a_memory_image_state_store_keeping_vocabs_built_with_two_services_of_the_container`). The tevent store builds them
with their parameterless constructor (`TaggregateTeventStore`: `Constructor.CreateInstance`). New ones are built by the
consumer's code.

**Who reads the stamp:** nothing in Compze decides anything by it. The tevent stores write it to a column of its own and
set it from the row when they load; the migrations copy it to the tevents they insert or replace. Consumers may read it
anywhere, and our own published example reads it in an applier:
`.For<IAnimalTevent.IBorn>(static (animal, born) => animal.TimeOfBirth = born.UtcTimeStamp)`
(`src/Compze.Teventive/Taggregates/_docs/taggregate-inheritance.cs`, and `AnimalTaggregate` in Compze.Tests.Unit).

**Where the stores take tevents:** `TeventStoreSession.WriteAndDispatch`, at `Add` for a new taggregate's tevents, and at
the end of each publish for a taggregate the unit of work holds (it follows `TeventStream`); the memory image state
store's session at the same two points (`MemoryImageStateStoreSession.Dispatch`). Participation handlers get the tevents
from there, so they come after the take.

**Decided (Magnus, 2026-12-08): every taggregate is built by Compze, which hands it its dependencies through its
constructor.** Magnus: "to function sanely with time, I reall don't see much other alternative than taggregates using the
same time source as the application container. And if that is true, then creating 'raw' taggregates, while convenient,
is inherently unsafe and problematic." And, so that a later dependency needs no such refactoring again, all creation goes
through one instantiator.

- **Creation goes through the store the taggregate goes into:** `var user = updater.Create<User>(); user.Register(email);`.
  The store builds the instance from its declaration of the class, and holds it in the unit of work from the start, so
  its first tevent is stamped by the container's clock and written like any other. Magnus: "for normal usage, taggregates
  should probably be created by the store they go into, not 'standalone'. The instantiator should be hidden inside the
  tevent store memory image store etc for most usages".
- **`ITaggregateInstantiator`** builds the instances: the stores use it, for new taggregates and for those they restore,
  and a test resolves it from a container to build a taggregate without any store, so that testing a tevent store's
  taggregate needs no database.
- **`TaggregateDependencies` (working name): a public sealed class whose members are all internal,** taken by
  `Taggregate`'s constructor, which each taggregate class's constructor takes and passes on. It holds the clock, and
  whatever Compze needs later as new members, so that no consumer constructor changes again.
  - Chosen over a setter or an interface method the store calls after construction: a constructor argument is
    traceable with Find Usages, as Magnus wants ("I am quite attached to the rule that any usage of a method can be
    tracked"), and the taggregate has its clock from the moment it exists, with no window without one.
  - A custom base class deriving from `Taggregate` passes it to its base. One written from scratch can't work with the
    stores anyway: they rely on `ITaggregateStoreInternals`, which is internal.
  - **Only Compze makes one:** no public factory. Magnus: "Setting up a container once in a base class is not rocket
    science, nor does it make the tests slow to any notable degree". So no taggregate exists with any clock but its
    container's.
- **Constructors don't publish:** creation is a method on the empty instance. The docs' static factories, such as
  `User.Register` doing `new User()` and then publishing, change.
- **The stamp stays usable in appliers:** the taggregate stamps at publish from its clock, truncated to microseconds, so
  the stored stamp is the one the appliers saw.

The options it was chosen from:

- **A, rejected: the store stamps each tevent as it takes it,** from the `TimeProvider` of its container. The taggregate
  base class would need no clock, and nothing would be ambient.
  - **Gives up the stamp inside the taggregate:** an applier, and the taggregate's own tevent handlers, can't read it at
    publish, so a time the domain needs goes in the tevent itself: a second time, the same as the stamp nearly always.
    Magnus, 2026-12-08: "The domain must manage a separate time that is 99.999% of the time the exact same time that the
    store would stamp? and the timstamp on the tevent is unusable in the taggregate itself". compze-owner-rep agreed.
  - It was first recommended for keeping appliers pure, "publish and reload agree only by coincidence". That doesn't
    hold: the stamp is stored and restored with the tevent, so once Compze truncates it to microseconds as it stamps, an
    applier reading it gives the same state at publish and at reload by construction.
- **B, rejected for C: the taggregate stamps at publish, from the clock of the unit of work it publishes in:**
  the one it is held by, or else, for a new taggregate, the one `AmbientUnitOfWork` finds from `Transaction.Current`, as
  the taggregate stores already find theirs (`TaggregateUnitsOfWork`). Nothing new is ambient, nothing is passed, and
  appliers keep the stamp.
  - **Outside any unit of work** there is no container. The ways to handle it:
    - **Real time, and a store refuses at `Add` a taggregate whose tevents another clock stamped,** saying to create it
      inside the unit of work. Recommended. Every stored tevent is stamped by its own container's clock, guaranteed, and a
      unit test of a taggregate needs no container. **Cost:** such a test can't control the taggregate's time; to, it runs
      the taggregate in a container's unit of work.
    - **Fail loudly at publish.** The same guarantee, more strictly. **Cost:** every unit test of a taggregate needs a
      container's unit of work, which makes plain in-memory domain tests heavy.
    - **A clock scope a test sets, flowing with the async flow (`AsyncLocal`), real time when none is set.** A unit test
      controls the time without a container. **Cost:** a static public API again, a second way of giving Compze a clock
      beside the container, and the check at `Add` is still needed for a scope that differs from the container's clock.
  - Two containers in one transaction (the `todo:` in `TaggregateUnitsOfWork.Begin`) give the new taggregate the clock of
    the container that began the transaction; the check at `Add` refuses it in the other container's store if their
    clocks differ.
- **C, chosen in the refined form above: constructor injection, as before 2025-10-30:**
  `protected Taggregate(TimeProvider clock)`. compze-owner-rep had noted that it goes back on Magnus's own move away
  from it; the parameter object and creation through the store answer the costs below.
  - Keeps the applier's use, and a unit test passes its fake explicitly.
  - **Costs:** every taggregate class takes a clock and passes it on, and every creation passes one, though most never
    read the time. The tevent store must build the instances it loads through the container, as the memory image state
    store does, so every taggregate class is declared with a registration. A taggregate created with a different clock
    than its container's diverges silently, as the sample's did.

### 2. Where the clock is wired: the container, `TimeProvider.System` by default

**Decided (2026-12-08):** recommended to Magnus, who gave his go to build it; compze-owner-rep agreed: "That
Compze.DependencyInjection knows .NET's own clock costs nothing that matters."

Every Compze component that reads the consumer's clock takes `TimeProvider` from its container. A container in which
nothing registers a `TimeProvider` gives `TimeProvider.System`; the consumer's registration, wherever it comes in the
registrations, replaces it.

- **Why the container decides it at build:** Compze's container refuses a second registration of a service, so a
  component that registered `TimeProvider.System` itself would collide with the consumer's, depending on the order.
  ASP.NET Core does the same with Microsoft's container, whose later registration wins: `AddAuthentication` calls
  `TryAddSingleton(TimeProvider.System)`. Compze's `ContainerBuilder` already adds registrations at build, the component
  sets', in the same way.
- **A testing container cloned from a suite root** must not inherit the root's default as a registration of its own, or a
  test couldn't register its fake: the clone decides again at its own build.
- **Cost:** Compze.DependencyInjection knows the BCL's clock. The alternative: an endpoint registers
  `TimeProvider.System` unless its declaration registered one, and a plain container that holds a component needing the
  clock must register one itself, or its build fails.

Today `IUtcTimeTimeSource` is wired in one place: `EndpointBuilder.UseInboxTimeSource` sets `InboxClock.TimeSource`,
which a specification's `ManualUtcTimeSource` fills. `InboxClock` takes the container's `TimeProvider` instead.

### 3. Which times go through the consumer's clock

The line: **what is stored with the consumer's data, and when the consumer's work comes due, goes through their clock;
Compze's own machinery stays on real time.** A test that freezes its clock then can't freeze a lock wait or a connect
timeout that must fire.

| Time | Today | After |
|---|---|---|
| A taggregate tevent's stamp | static `UtcTimeSource` | consumer's clock ([decision 1](#1-how-a-taggregates-tevents-get-their-time)) |
| A document's write time (`DocumentDb`, `WriteRow`) | static | consumer's clock. No API reads it, but it is stored with the consumer's documents. |
| When a scheduled tevent comes due (`PublishAt`) | `InboxClock` | consumer's clock |
| A failure mark's time, and the tuery `FailedTessagesMarkedSince` | `InboxClock` | consumer's clock |
| The delay before a failed tessage is tried again (`Task.Delay`) | real time | consumer's clock |
| How long a tessage has been failing, which the retry policy's time limit is measured against | `Stopwatch` | consumer's clock |
| A non-transactional tommand's try limit (`CancelTryAfter`, `TommandTryLifetime`) | `InboxClock`, or `Stopwatch` and a `Timer` | consumer's clock |
| The interners' `FirstSeenUtc` | static | real time: it describes Compze's type map, not the consumer's data |
| The endpoint catalog's entry time (`EndpointProcessLock`) | static | real time |
| The outbox's `LastAttemptTime` | `DateTime.UtcNow` | real time, unchanged |
| Handler availability patience, transport deadlines (`RemoteCallDeadline`), lock waits, keepalives, connect timeouts, transaction timeouts | real time | real time, unchanged |

- **Cost: a test that freezes its fake clock also holds back a failing handler's next try,** until it moves the clock.
  That is what makes a retry policy testable at all: a policy that gives up after an hour can be specified by moving the
  clock an hour, where today the specification would wait the hour.
- Compze's own specifications that use the default clock are unaffected.

### 4. `DateTimeOffset` at the public boundary

`TimeProvider.GetUtcNow()` returns a `DateTimeOffset`. Compze's public instants are `DateTime`s whose `Kind` must be
`Utc`: `UtcTimeStamp`, `PublishAt`'s `earliestHandlingTimeUtc`, `FailedTessagesMarkedSince`, `FailedTessagesOf`,
`FailedTessage.MarkedFailedUtc`.

- **Decided (Magnus, 2026-12-08): `DateTimeOffset` for each.** Magnus: "I would assume that when Microsoft finally
  provided an abstraction for this, they spent a lot of time making sure it was the right one". Compze converts every
  instant it takes to offset zero, so that what it gives back serializes the same as what it was given, whatever offset
  the consumer used. A consumer passes `clock.GetUtcNow().AddHours(1)` as it is, an instant
  can't be given in the wrong kind, and the `Kind` assertions go. `ITaggregateTevent` has carried a `todo` asking for this
  since before this work. The SQL layers go on storing UTC `DateTime`s, converting at their boundary. `Utc` leaves the
  snames, which become `review-naming:` choices.
- **Cost:** more breaking change in the same releases: Teventive, Tessaging.Abstractions and Tessaging's administration.

### 5. Truncating to whole microseconds

MySQL and PostgreSQL keep microseconds. `ManualUtcTimeSource` and the frozen test source truncate to them, so that a value
in memory equals the value read back; the production source doesn't, so a tevent's stamp in memory can differ from the
stored one by less than a microsecond.

- **Compze truncates where it stamps or stores a time, never in the clock:** the tevent stamp, the document write time,
  the failure mark, a scheduled tevent's due time. With any `TimeProvider`, what is in memory equals what is read back.
- Most of the `FrozenAtUtcNow()` calls in Compze's specifications exist only to make stamps compare equal; they go, and
  the comparisons hold without them.

### 6. The code that reads real time directly, and the `Task.Delay` calls

Every direct reading of real time in `src` is machinery, so it stays on real time; none moves to the consumer's clock.

- `DateTime.UtcNow`, `DateTime.Now` or `DateTimeOffset.Now`/`UtcNow`: `ConsoleLogBackend`, `PollAwaitExtensions`,
  `DatabaseProcessLockHolder`, `TestingEndpointHost`, the three outbox SQL layers, `RemoteCallDeadline`,
  `RemoteCallLifetime`, `TransportRequestHandlerMap`, `FileSystemInMemory`, `FilesOnDisk`, `TeventStore.PersistMigrations`.
- `Task.Delay`: the retry delay in `QueuedTessage` moves to the consumer's clock (decision 3). `TommandRunnerLockDomain`,
  `SubscriptionNotificationRetry`, `DatabaseServerProcessLocks`, `DatabaseProcessLockSession`, `TestingEndpointHost`,
  `TimeAsserter` and `PollAwaitExtensions` stay on real time.

### 7. The inbox's clock machinery gets simpler

**As built:** `InboxClock` wraps the container's `TimeProvider`. Its `Alarm` rings to the tick, never sooner than a tick
from when it is set, so that a fake clock moved to the very tick something is due at rings it, and never on the thread
that sets it. Specifications rewind with `FakeTimeProvider.AdjustTime`, which moves the time without firing timers, as
a correction of the machine's clock does; they move forward with `SetUtcNow` and `Advance`, which fire them.

`InboxClock` special-cases `ManualUtcTimeSource` (`SignalsTimeChanges`, its `Changed` event), and `TommandTryLifetime`
and the coordinator keep a real-time path beside it: a `Timer` and `Stopwatch` against real time, a manual clock's event
otherwise, and a timed wait rechecked each minute. With `TimeProvider` there is one path: the timers come from
`TimeProvider.CreateTimer`, elapsed time from `GetTimestamp`/`GetElapsedTime`, and the coordinator arms a timer for the
earliest due work. `FakeTimeProvider.Advance` and `SetUtcNow` fire the timers that came due before they return, so moving
the clock still wakes the inbox at once, as moving a `ManualUtcTimeSource` does today.

### 8. A bug the move removes

`TestingTimeSourceAdapter.TimeSourceOverride.RunAsync` keeps its override in a `ThreadLocal`. After an await that resumes
on another thread, it restores the previous override on that thread, and the first thread keeps the frozen time for
whatever it runs next; the awaited code after its first await runs without the override. Found by reading the code
(compze-owner-rep), not reproduced. It goes with the static.

## Build steps, each building and passing

1. The container's default `TimeProvider`, with specifications.
2. The inbox on `TimeProvider`: scheduled tevents, failure marks, retries and the try limit. The Tessaging specifications
   move from `ManualUtcTimeSource` to `FakeTimeProvider`; `UseInboxTimeSource` and `UseFailureMarkTimeSource` go.
3. The document database's write time.
4. Taggregates per decision 1, in steps of their own: `ITaggregateInstantiator` and the stores building every instance
   through it, from one declaration per class; `ITaggregateStoreUpdater.Create`; `TaggregateDependencies` in
   `Taggregate`'s constructor and the stamp from its clock; the consumers of `new` moved over, the docs' creation
   examples included.
5. Interners and the endpoint catalog onto real time.
6. `Compze.Abstractions.Time` deleted.
7. `DateTimeOffset` at the boundary, if decided.
8. The black-box specification: a consumer's `FakeTimeProvider` moves the time for their code and Compze's, a scheduled
   tevent coming due and a tevent stamped with the moved time. Docs (`_docs/scheduled-tevents.md`, the taggregate pages),
   READMEs and changelogs.

## To check while building

- That `FakeTimeProvider` fires due timer callbacks on the thread that moves it, before `Advance` returns, as its source
  reads.
