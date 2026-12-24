# Endpoints

An *endpoint* is what lets tessages cross between parts of a system that don't share a container. It is the engine of
[one process](in-one-process.md) given an identity and a wire: a container of its own, the handlers its declaration
declares, and a transport server through which the other endpoints reach it. One process may host one endpoint or
several. Endpoints in the same process converse through their transport, exactly as endpoints in different processes
do, so moving an endpoint to a process of its own changes nothing about how it converses.

## Two kinds of endpoint

| | Best-effort endpoint | Exactly-once endpoint |
|---|---|---|
| Declared by inheriting | `BestEffortEndpointDeclaration<TIdentity>` | `ExactlyOnceEndpointDeclaration<TIdentity>` |
| Needs a database | No. | Yes: it joins a domain database. |
| Tevents it publishes | Local ones (`ITevent`) and best-effort ones (`IRemotableTevent`). | Every kind, exactly-once ones (`IExactlyOnceTevent`) included. |
| Tevents it receives | Best-effort ones. | Best-effort ones and exactly-once ones. |
| Tommands it sends and handles | None of the TessageBus's. | Exactly-once tommands. |
| What it knows about other endpoints | For as long as its process runs. | In its database, across restarts. |

Both serve tueries and typermedia tommands. An exactly-once endpoint has an inbox and an outbox in its domain
database: they are what make its deliveries exactly-once. A best-effort endpoint given an exactly-once tevent to publish
rejects it: a guarantee is never silently weakened.

## Declaring an endpoint

An endpoint is declared as a class. These declare two endpoints that converse with each other through these tessages:

[!code-csharp[](endpoints.cs#tessages)]

The Accounts endpoint registers accounts, and records that their welcome emails were sent:

[!code-csharp[](endpoints.cs#accounts_endpoint)]

The WelcomeEmails endpoint sends a welcome email for each registered account, and notifies the Accounts endpoint that it
did:

[!code-csharp[](endpoints.cs#welcome_emails_endpoint)]

### Identity

A declaration usually is its own identity: it implements `IEndpointIdentity`, whose static `Name` and `Id` it builds
under. The `Name` is for humans. The `EndpointId` is the endpoint's identity across processes and restarts, so it is a
fixed `Guid`, written once and never changed. Code that refers to another endpoint refers to its identity type, such as
`AccountsEndpoint.Id`, and the compiler checks the reference.

When several processes must refer to an endpoint that only one of them declares, its identity can be a type of its own,
in a [tapi](~/docs/concepts.md#tapi) they share: see [Processes on one machine](on-one-machine.md).

An exactly-once endpoint's name prefixes its tables in the domain database, so it is a letter followed by letters,
digits and underscores, at most 28 characters long.

### What a declaration overrides

A declaration overrides only what its endpoint uses. Each kind of handler has its override, which gets a registrar
that can register only that kind, so a handler of the wrong kind can't be registered:

| Override | Registers | Endpoint |
|---|---|---|
| `RegisterExactlyOnceTommandHandlers` | handlers of exactly-once tommands | exactly-once |
| `RegisterDeferredTommandHandlers` | handlers of exactly-once tommands that never run in their sender's unit of work: see [Delivery guarantees](delivery-guarantees.md) | exactly-once |
| `RegisterExactlyOnceTeventHandlers` | handlers of exactly-once tevents | exactly-once |
| `RegisterBestEffortTeventHandlers` | handlers of the other tevents | both |
| `ObserveTevents` | [observers](observing-tevents.md) | both |
| `RegisterTueryHandlers`, `RegisterTypermediaTommandHandlers` | Typermedia's handlers | both |
| `RegisterComponents` | the endpoint's other components, and the type identities it needs | both |
| `RequiredPeers`, `UnqueuedPeers`, `HandlerAvailabilityTimeout` | how it treats other endpoints: see [Delivery guarantees](delivery-guarantees.md) and [Readiness and waiting sends](readiness-and-waiting-sends.md) | both |
| `Declare` | anything else, on the endpoint's whole builder, such as a tevent store | both |

The builder `Declare` gets is an `ILocalTessagingEngineBuilder` too, the interface a container without endpoints
declares its engine through: so a method that takes one declares an application's handlers for both. See
[Tessaging in one process](in-one-process.md#composing-the-engine).

A best-effort endpoint's declaration has no overrides for exactly-once handlers: it has no database to deliver them
exactly once with. A subscription in the wrong override fails when the endpoint is built, naming the override it
belongs in.

### What handlers depend on

A handler takes the components it needs as parameters after its tessage. A handler that runs in a unit of work can take
the unit of work beside them, as an `IUnitOfWorkResolver`.

**Building the endpoint fails when the container can't supply what a handler or an observer takes.** Such a handler would
fail every time it runs. The error names each such handler, and the path to what is missing: a component that nobody
registered may be needed by one that the handler takes, or by one further away.

- **Only what handlers need is checked.** A registered component that no handler depends on may lack anything.
- **What a handler resolves itself isn't checked:** what it gets with `unitOfWork.Resolve<T>()` fails when the handler
  runs. Prefer parameters.
- **What resolves only when used isn't checked either:** what a component gets through an `IServiceResolver<T>`, and the
  members of an `IComponentSet<T>`.
- **A test can turn the check off,** when it builds a large endpoint to test a part of it: with
  `AllowHandlersWithMissingDependencies()` from Compze.Tessaging.Hosting.Testing.

> [!NOTE]
> An exactly-once handler's effects within its transaction happen exactly once. A side effect outside the transaction,
> such as the email above, happens again if the handler fails after it and is retried.

## Type identities

A tessage that crosses between endpoints carries the identity of its type, and that identity must survive renaming and
moving the type. So every type that crosses is mapped to a `Guid`, its [type id](~/docs/type-ids.md),
in a class its assembly declares:

[!code-csharp[](type-mappings.cs#type_mapper)]

Map the tommands sent, the tevent interfaces subscribed to, and the tevent classes published. Each endpoint then
declares, in `RegisterComponents`, the assemblies whose types it needs, with
`RequireMappedTypesFromAssemblyContaining<T>()`: those of the types it sends, handles and subscribes to, and those in
the type-closure of each tevent it publishes: every type in the tevent's type hierarchy, its interfaces' type arguments
included, since another endpoint may subscribe through any of them. An endpoint that handles or subscribes to a type it
can't map fails when it is built, naming the type, and publishing a tevent with a type in its type-closure that the
endpoint can't map throws, naming the type and its assembly. The other types that the endpoints it converses with
handle or subscribe to, it needn't map: none of them can match what it sends or publishes.

A tevent type whose interfaces have a contravariant (`in`) type parameter can't be published to other endpoints:
a subscription could then replace the type argument with any type derived from it, in any assembly.

### Evolving a tapi

Upgrade the endpoint that serves a [tapi](~/docs/concepts.md#tapi) and publishes its tevents first. It can add types
and supertypes. It can also add members to a typermedia result or an existing tevent. Older clients and subscribers
read the members they know and skip the rest, including inside nested values. For example, an older WelcomeEmails
endpoint can still welcome a new account when Accounts adds a display name to the registration tevent.
Retain the members older readers use. Removing or renaming one can still break them.

An endpoint rejects a tommand or tuery with an unknown member because ignoring an option could change what the
caller requested. A typermedia caller gets a `TessageNotExecutedException` identifying the member. For a durable
tommand the receiver records the handling failure in its inbox.

An exactly-once subscriber stores the body as it arrived in its inbox. The object its handler receives retains no
skipped data. A type that declares `[JsonExtensionData]` explicitly takes in extra members. When the publisher
reads its own tevent from the tevent store, unknown members still fail the read, as they do for snapshots and documents.

> [!WARNING]
> Upgrade endpoints that subscribe through a supertype before publishing a new tevent **type**. An endpoint that receives a
> tevent of a type it doesn't map stops, and `IEndpoint.Stopped` faults with the reason. An exactly-once tevent waits in
> its publisher's outbox until the endpoint runs a version that has the type.

## The environment

What a declaration doesn't say is where its endpoint runs: the transport, how it finds the other
endpoints, and, for an exactly-once endpoint, the domain database it joins. An `IEndpointEnvironment` says that, once
for every endpoint of a deployment:

[!code-csharp[](endpoints.cs#environment)]

> [!NOTE]
> In an ASP.NET Core project, whose implicit usings include `Microsoft.AspNetCore.Builder`, the name `EndpointBuilder` is
> ambiguous. `using EndpointBuilder = Compze.Tessaging.Endpoints.EndpointBuilder;` resolves it.

The same declaration builds in any environment, so production and tests host the same endpoint, in different
environments.

The domain database is the domain's, not the endpoint's: any number of exactly-once endpoints join one, each with tables
of its own, and the database holds the domain's own data too, so that an endpoint's handlers change the domain and
record their tessages in one transaction. The environment above declares the PostgreSQL database `Accounts` with
the connection string the application reads at startup. An application that registers its `IConfiguration` in the
container can also declare the database by its connection string's name with `PgSqlDomainDatabase("Accounts")`, which
reads `ConnectionStrings:Accounts`.
`PgSqlTessagingSqlLayer()` adds the endpoint's tables to it. Compze.Tessaging.MicrosoftSql and .MySql have the same for
SQL Server and MySQL.

## Hosting

An `EndpointHost` builds each registered declaration in its environment, on a new container builder from the factory
it was given, and starts and disposes them together:

[!code-csharp[](endpoints.cs#hosting)]

The sent `RegisterAccountTommand` is handled at once, within the send's own unit of work, since its handler is in the sending
endpoint; the `AccountRegistered` that its handler publishes crosses to the WelcomeEmails endpoint, and the
`RecordWelcomeEmailSentTommand` that WelcomeEmails sends crosses back. [Delivery guarantees](delivery-guarantees.md) explains why the first stays and the
others cross.

Application code outside any handler reaches an endpoint's components through its `ServiceLocator`, as the sending code
above does. The host is a convenience: an endpoint's declaration can build it without one, with
`Build(containerBuilder, environment)`, and the endpoint starts and stops itself.

## The lifecycle

- **Starting** runs three phases in order: the endpoint *listens* on a new address, *announces* the address, and starts
  *sending*. An announced address is therefore always one that is listening. When `StartAsync` completes the endpoint
  has started; finding the other endpoints goes on from there, and
  [readiness](readiness-and-waiting-sends.md) awaits it.
- **Not inside a transaction.** Starting an endpoint, or a host, inside a transaction throws an
  `InvalidOperationException` before anything has started, since a rollback couldn't undo a start. The same endpoint or
  host can then be started outside the transaction.
- **Cancelling a start.** Cancelling the token passed to `StartAsync` before the start completes stops the endpoint, as
  a stop with a cancelled token does: its address is retracted, and it stops listening. The start then throws
  `OperationCanceledException`. An exactly-once endpoint holds its process lock until it is disposed, as after any
  stop. A host's `StartAsync` takes a token
  too, and cancelling it stops every endpoint of the host, those that had already started too.
- **A start that fails.** A start that fails once it has claimed the endpoint stops the endpoint, then throws the
  failure. When one of a host's endpoints fails to start, the host's `StartAsync` stops the endpoints of the
  host that started, then throws an `AggregateException` of the failures to start, followed by any failures to stop. A
  host's start either completes with every endpoint started, or leaves none running.
- **Stopping.** Disposing an endpoint stops it first. A stopped endpoint never starts again. The endpoint closes remote admission, retracts its address and drains the work it accepted.
  Its inbox handlers and tevent observers can still use loopback as they finish. The whole stop has a 30-second
  grace period. Cancelling the token passed to `IEndpoint.StopAsync` ends that grace period early and signals
  active calls and inbox handling attempts. The grace period, and the stop's other limits below, pass on the endpoint's clock: the
  `TimeProvider` registered in its container. A test that registers a `FakeTimeProvider` ends them by advancing it.
- **A normal stop loses no call.** The endpoint finishes and answers the calls that had arrived from other endpoints and
  clients when its stop began. Every later call waits for the endpoint's next process: see
  [Calls during a restart](readiness-and-waiting-sends.md#calls-during-a-restart). The stop waits until each caller has its
  replies. If the process of a caller hangs, that can take up to five seconds longer, within the 30-second grace
  period. The endpoint then closes that caller's connection itself, and logs a warning.
- **A forced stop can leave a caller without an answer.** The stop is forced once the grace period has ended, when the
  token passed to `StopAsync` is cancelled, and when the endpoint stops on a fatal failure. It closes every connection at
  once, so the caller of a tommand that was still being executed gets a `TessageOutcomeUnknownException`.
- **Stopping for a successor.** `IEndpoint.HandOverToSuccessorAsync(successorAnnouncementTimeout)` stops the endpoint as
  `StopAsync` does, for a new instance of it that announces it within that time, as when the application restarts to
  update itself. A program that looks the endpoint up in the interprocess registry meanwhile waits
  for the successor rather than find the endpoint gone: see
  [Processes on one machine](on-one-machine.md#handing-an-endpoint-over-to-its-successor).
- **Not within a unit of work that has published or sent through the endpoint.** Calling `StopAsync`, or disposing the
  endpoint, in such a unit of work throws at once and leaves the endpoint running: the stop would wait for that unit of
  work, which can't end before the stop does.
- **Observers that publish.** Once the stop has drained the inbox, the endpoint rejects every publication, an
  observer's too. A dynamic observer whose publications must be done first is ended with `EndAsync` before the stop:
  see [dynamic observers](observing-tevents.md#dynamic-observers).
- **The application's own units of work aren't stopped by the endpoint's stop.** A stop cancels and joins the units of
  work the endpoint runs: its handlers' in its inbox, and those of the calls it admitted. A unit of work the application
  runs itself, such as through `IIndependentLocalTypermediaNavigator` or `IIndependentTommandSender`, is neither
  cancelled nor joined, except that a stop waits for each that sent the endpoint a tessage to end, so that none commits
  once the endpoint's next process may own its inbox. Stop that work, or wait for it to end, before stopping the endpoint:
  at a handover to another process, in the endpoint's work when requested to hand over (below).
- **A handler can outlive the stop attempt.** Five seconds after forced stop, `StopAsync` throws a
  `TimeoutException` if work still holds endpoint resources. The exception names the outstanding phase, and when each
  phase began; when the stop waits for units of work the application runs itself, it names what each sent the endpoint.
  On an ordinary timeout, `IEndpoint.Stopped` stays pending until cleanup finishes. If the endpoint has a fatal
  failure, both `IEndpoint.Stopped` and `IEndpointHost.Stopped` fault at the end of the five-second join. If a fatal
  failure arrives after that join expires, both report it immediately. The exception includes the failure, the
  phase still running, and whether the endpoint still holds its process lock. Other hosted endpoints begin stopping.
  Active work retains its scopes. An exactly-once endpoint retains any process lock it still owns until its writers finish.
  A failed writer join retains the process lock until exit.
- **Disposal after a timeout.** If the stop still has work running when you dispose the endpoint or its host, disposal
  throws the timeout. Once that work ends, the endpoint disposes its container on the thread pool, then releases its
  process lock. The host releases its own resources after all its endpoints finish disposal. No retry is needed.
  Calling `IAsyncDisposable.DisposeAsync` again waits for that release and reports any failure, which is also logged.
  If components must be disposed on their owning thread, let `IEndpoint.StopAsync` finish before disposing on that
  thread. A stop alone, even one that times out, leaves the container open.
- **A failed stop.** `IEndpoint.Stopped` faults with what the stop failed on, and `IEndpoint.StopAsync` throws it.
  Once the stop finishes, disposal throws the stop failure only if disposal started the stop. A host's disposal
  does the same for each of its endpoints.
- **One process at a time.** An exactly-once endpoint runs in one process at a time: starting it in a second process
  fails with `EndpointAlreadyRunningInAnotherProcessException`. The lock that ensures it dies with its process, so after
  a crash the endpoint can start again at once. Otherwise the endpoint holds it until it is disposed: its disposal
  disposes its container, then releases the lock, so whatever the container held, such as a memory image state store,
  is free once another instance can claim the endpoint. A stopped endpoint holds the lock until then: to start the
  endpoint anew in the same process, dispose the old instance first.
- **Handing over to a new process.** An exactly-once endpoint declared with `EnableProcessHandover(timeout)`
  hands itself over when a new process of it starts, as when a new version of an application replaces the running one.
  The new process's start requests the endpoint from the running one, through the endpoint's database, so the two may run on different
  machines, and waits at most `timeout`. The running endpoint then runs its work when requested to hand over (below),
  stops as `StopAsync` does, disposes its container, then releases its process lock, and its `Stopped` task completes:
  the application ends its process on it. As it stops, it marks the handover in the interprocess registry, so that a
  process that looks the endpoint up there meanwhile waits for the new process, for at most `timeout`.
  The new process's start then claims the endpoint, and finds free whatever the old one's container held, such as a
  [memory image state store](~/Compze/Teventive/Taggregates/_docs/the-memory-image-state-store.md). Tessages the old
  process hadn't handled are handled by the new one, in their order. Each process that should take the endpoint over,
  or give it up, declares it: one that doesn't is rejected at once, as above, and receives no request. `timeout` is finite,
  and must cover the running process's whole handover: its work when requested to hand over, its stop's 30 seconds of grace, and its
  container's disposal, which has up to two minutes of its own. A start rejected after its request says the running process didn't respond; one that waited
  behind another process's request all the time says it never made its own. A process that receives a request while its own start still runs, such
  as during its `OnClaimed` work (below), hands the endpoint over at once: its start throws an exception that says so.
  The running endpoint looks for a request every half second on its registered `TimeProvider`. A specification
  that freezes that clock must advance it to let the endpoint see a request. The new process's wait, `timeout`,
  passes on its own registered `TimeProvider`, while it tries to take the database lock in real time: on a clock a
  specification freezes, its start never gives up, and still claims the endpoint once the running process releases it.
- **Work when claimed.** `OnClaimed(work)` runs `work` as the endpoint starts, once its process holds the endpoint
  and its storage is ready, and before it handles anything or listens: work that must run while that process alone runs
  the endpoint, and before any handler, such as a memory image state store's first load. What the work publishes or
  sends in a unit of work is delivered as from any other, the tommands the endpoint sends itself behind what its
  previous process left unhandled. It reaches the peers the endpoint already knows: it discovers peers anew only once it has
  started. Work that throws fails the start, which stops the endpoint.
- **Work when requested to hand over.** An endpoint that hands over stops itself when requested, so the application can't stop
  its own work first, as it does before `StopAsync`. `OnHandoverRequested(work)` runs `work` when another process requests the endpoint,
  before the endpoint stops: work that stops what the application runs through the endpoint outside its handlers, such
  as loops, timers or hosted services that publish or send through it. It runs while the endpoint still runs fully, so it
  can still publish and send, and the endpoint waits for it to end, however long it takes. Its time counts against the
  requesting process's `timeout`. Its cancellation token is cancelled once no process requests the endpoint any more, as when the
  requesting process gave up waiting, and once a stop of the endpoint that began meanwhile is forced. Once it has ended,
  the endpoint stops and hands itself over all the same. What it throws, `Stopped` reports. Several run in the order
  declared. A request during the endpoint's start interrupts the start without running it, and only an endpoint that
  declares `EnableProcessHandover` may declare it.
- **A best-effort endpoint started again while it runs.** A best-effort endpoint has no such lock, so a new instance of
  it can start while the old one still runs, as in a handover to a new process. When the two discover each other through the registry
  they share, the instance that started last runs on, and the registry lists it alone. The other one stops: its
  `Stopped` task faults with a failure that names the newer instance and the address it listens at, or its start fails
  with it, when the two discover each other while it starts. Which instance started last is decided by the clocks of their machines: on
  two machines whose clocks differ by more than the time between the two starts, the instance that actually started
  last can be the one that stops.
