# Tessaging

This document takes a developer who is new to the Tessaging code from zero to understanding what the system
*is* — the paradigm, its consistency model, the engine at its heart, and the endpoints built around it. Its
companions each take one part deeper: [the tevent delivery model](tevent-delivery-model.md) (how tevents
travel and what each guarantee means), [peers](peers.md) (which peers an endpoint knows
and how it uses their advertisements), [storage](storage.md)
(the domain database and what Tessaging stores in it), [the wire protocol](the-wire-protocol.md) (what the
transports send each other), and
[Compze hosting](../../Compze.Hosting/dev_docs/hosting.md) (what running all of this looks
like, in production and in tests).

## Tessaging and its two siblings

**Tessaging** is the common paradigm: conversation through **tessages** — messages routed by their .NET
type. A tessage's type is its whole contract: its kind, its delivery guarantee, its transactionality, its
remotability, and its synchrony are all declared by the interfaces the type extends
(`Compze.Tessaging.Abstractions`, `_TessageTypes..Interfaces.cs`), and the machinery that carries a tessage is chosen
by reading its type.

Two siblings are built on the paradigm:

- **Typermedia** — the request/response style: hypermedia re-founded on types. A caller executes
  **tueries** and **typermedia tommands** and follows the typed results to the next step. Ask now, get an
  answer now.
- **TessageBus** — the asynchronous style: the message bus re-founded on tessages. Handlers publish
  **tevents** (multi-subscriber facts, routed by type compatibility) and send **tommands** (single-handler
  instructions). Tell the world what happened — or direct one receiver — and trust it arrives.

The delivery-guarantee ladder — best-effort, at-most-once, exactly-once — is declared in the shared type
hierarchy and spans both siblings: a typermedia tommand is at-most-once; a TessageBus tommand is
exactly-once; a tevent's type declares whether it is best-effort or exactly-once.

## The consistency law

**The consistency boundary is the endpoint in space and the execution in time: after each completed
execution, the endpoint is consistent. Not eventually consistent — consistent.**

The law is definitional and universal: every endpoint, of every tier, obeys it, which is what lets a
reader determine the consistency model of any system by reading its topology and its handler registrations,
and nothing else.

What the law means concretely:

- **Consistency is decided by where a handler lives, and how it is registered there:** which side of the
  endpoint boundary it lives on, and, on an exactly-once endpoint, whether its registration defers it. A
  tessage's kind decides the *shape* of the conversation — a fact fans out, an instruction has one
  receiver, a tuery returns a value. The handler's *home* and *registration* decide the when and the
  atomicity.
- **In-boundary is immediate and transactional.** Every handler in the endpoint's handler map that responds to
  something raised within an execution runs *inside* that execution: tevent handlers participate in the
  publisher's transaction; a tommand whose handler is in the handler map executes inline, in the sender's
  execution. The endpoint's entire state — domain consequences, query models, tessaging bookkeeping —
  commits atomically, once, per execution. In-boundary failure fails the execution: everything rolls back
  together, which is precisely what the law demands.
- **Unless the handler is deferred.** A deferred tommand handler (`RegisterDeferredTessageBusHandlers`, on
  an exactly-once endpoint) never runs in its sender's execution. The endpoint admits the tommand to its
  own inbox inside the sender's transaction — no outbox, no delivery stream, no transport — and handles it
  in an execution of its own once the sender has committed: exactly once, the endpoint's sends to itself in
  the order their senders committed, retried on failure according to the endpoint's retry policy. The
  endpoint is consistent after each of the two executions, one after the other. It is how work of several
  durable steps runs on one endpoint: each step's handler sends the next step to the endpoint itself.
- **Cross-boundary is eventual, carried by the guarantee the tessage's type declares** and the delivery
  machinery the receiving tier provides. Cross-boundary failure retries at the receiver; the sender's
  execution is unaffected.
- **The delivery-guarantee ladder is the orthogonal axis.** The tier (best-effort vs exactly-once) governs
  what crossing the boundary guarantees; the law governs what happens within. A best-effort endpoint with
  no durable state satisfies the law trivially — inline handling *is* its consistency.

Because the handler map is fixed per endpoint instance, a given tommand type is *always*-inline,
*always*-deferred or *never*-inline for that instance — there is no per-send lottery. Moving a handler
across an endpoint boundary, and deferring a tommand handler, are therefore the framework's two consistency
levers, and both are deliberately visible: in the topology, and where the handler is registered. Moving a
handler is a real consistency refactoring, identical in meaning for tevents and tommands. `IStrictlyLocalTessage` kinds are
the *pinned* ones — the type-level promise that their handlers may never leave the boundary at all — where
an ordinary tommand is location-flexible and inherits whatever consistency its current home implies.

**The price tag, stated up front:** an execution is one transaction, so everything in-boundary sums — every
participating handler adds latency and lock-hold time, and locks are held across the awaits of async
handlers. The boundary is a performance boundary too. The sanctioned responses all live inside the model,
at per-relationship granularity, each visible in structure:

1. **Split the endpoint** — buy an eventual-consistency seam, deliberately, exactly where scale demands
   it. Endpoints are cheap by design (see "Domains, endpoints, processes").
2. **Observe instead of participate** — for reactions the endpoint's consistency does not depend on.
3. **Defer across the seam** — send a tommand to another endpoint (including a purpose-built worker
   endpoint) when the work is genuinely new work.

**The law's limit, stated plainly:** it is a *handling* boundary, not a data prison. The framework enforces
it absolutely over its own machinery — in-boundary there is no eventual path at all, and every endpoint's
tessaging state is segregated — but domain data is the domain designers' business, and nothing stops domain
code in one endpoint from touching tables another endpoint considers its own. The boundary has the same
status as an aggregate boundary in DDD: a discipline the framework supports structurally and cannot police.

## The LocalTessagingEngine

The **LocalTessagingEngine** is the tessage-conversing heart of one container — one set of wiring. It is
what every Tessaging application composes, and for many applications it is all of Tessaging they ever
compose: tevents restructuring the internal flow of one process, local navigation structuring its request
handling, all of it on the caller's execution, in the caller's execution context.

- **Exactly one per container.** Composing a second explodes at build time.
- **It is not an endpoint.** It has no identity, no address, no peers, no advertisement. An endpoint is
  an engine plus identity and a wire (see "Endpoints" below).
- **It has no lifecycle phases.** Its only background machinery is observation dispatch — created with it,
  drained at its disposal; everything else it does happens on its callers' executions.

The engine owns four things:

1. **The handler map** — the closed set of what this component understands.
2. **The executor** — the one implementation of handler execution.
3. **The application-facing interfaces** — the publishers and navigators application code injects.
4. **Tevent observation** — the transaction-ignoring watch surface.

### The handler map

The `TessageHandlerMap` is an immutable map from tessage type to handler, produced when the engine is
built and never modified afterward:

- **Tevent handlers** are multi-subscriber: a published tevent reaches every handler whose subscribed type
  it is compatible with, through the type hierarchy.
- **Tueries and tommands** (of either sibling) have exactly one handler each; declaring a second handler
  for the same type explodes at build.
- The handler map is the single source of truth for the engine's **advertisement**: the remotable types it
  serves, as canonical type-id strings, computed once. An engine's advertisement can only change by
  building a new engine — which is what a process restart does.

### The executor

One choreography — the `TessageHandlerExecutor` — executes **the handler map's full response** to a tessage in
one execution context:

- a **tevent**'s response is *every* compatible handler, all within the one unit of work — the tessage is
  the unit of handling, so its handlers commit or retry as a whole; partial handling is unrepresentable;
- a **tommand** handler runs in a unit of work — it receives an `IUnitOfWorkResolver`;
- a **tuery** handler runs in a scope — it receives an `IScopeResolver`.

Every arrival path calls this one executor: the application-facing interfaces (including a tommand send whose handler is in
the handler map — the inline path the consistency law mandates), an endpoint's inbox, an endpoint's transport
server. There is exactly one implementation of "run this handler map's response correctly", and therefore
exactly one policy for its failures: a tessage of a single-handler kind that reaches an engine with no
handler for it raises the no-handler exception family — which, per
[peers](peers.md), indicates that the handler-availability timeout expired.

### The application-facing interfaces

Application code never touches the engine directly; it injects these interfaces:

- `IUnitOfWorkTeventPublisher` / `IIndependentTeventPublisher` — publishing tevents from inside a unit of
  work, or from code that must not be inside one.
- `ILocalTypermediaNavigatorSession` / `IIndependentLocalTypermediaNavigator` — executing strictly-local
  tueries and tommands in the caller's session, or independently.

The UnitOfWork/Independent axis is
[the unit of work](https://github.com/mlidbom/Compze.Infrastructure/blob/main/src/Compze.UnitOfWork/dev_docs/unit-of-work.md): the prefix
names the weakest context the whole surface requires, and the Independent* interfaces assert no ambient transaction.

Every published tevent gets in-boundary participation — delivery to this engine's subscribed handlers,
inside the publisher's execution, per the consistency law. Whether a tevent *also* travels further is a
property of its type, honored by whatever delivery machinery the composition possesses; the publisher
is the same either way (see [the tevent delivery model](tevent-delivery-model.md)).

The whole set — including the remote-facing interfaces an endpoint adds — by need:

| Need | Interface | Requires |
|---|---|---|
| Publish a tevent inside my unit of work | `IUnitOfWorkTeventPublisher` | Ambient transaction (asserted) |
| Publish a tevent as its own unit of work | `IIndependentTeventPublisher` | No ambient transaction (asserted) |
| Send an exactly-once tommand inside my unit of work | `IUnitOfWorkTommandSender` | Exactly-once tier |
| Send an exactly-once tommand as its own unit of work | `IIndependentTommandSender` | Exactly-once tier |
| Execute strictly-local tueries/tommands in my session | `ILocalTypermediaNavigatorSession` | — |
| Execute strictly-local tueries/tommands independently | `IIndependentLocalTypermediaNavigator` | — |
| Navigate another endpoint's typermedia | `IRemotableTypermediaNavigator` | An endpoint (any tier) |
| Navigate typermedia from outside any endpoint | `TypermediaClient` | An explicitly known address |

### Tevent observation

Observation is the deliberately transaction-ignoring watch surface — and it is the one in-boundary surface
*explicitly outside the consistency model*: watching, never participating.

- **Observers observe committed facts only.** A tevent published within an execution is queued for its
  observers at commit and dispatched after — an uncommitted tevent is not yet a fact, and an observer must
  never watch an execution that never happened.
- **Observation runs off-thread** (the engine's `TeventObservationDispatcher`), isolated from the caller in
  both directions: an observer's failure never fails the caller, and an observer's latency never blocks the
  caller. Dispatch is per-observer FIFO, so an observing read model still sees order.
- **Observer failures are never swallowed**: they route to the background-exception reporter — production
  logs loud, and the testing host's disposal rethrows them. The testing host's wait for no tessages in flight covers the
  observation queues, so a test cannot pass with observation work in flight.

Observation is declared through the same builder as everything else, under its own verb (`ObserveTevents`),
so the distinct semantics are visible at the declaration site. The full observation contract — what an
observer accepts by dropping to this rung — is in
[the tevent delivery model](tevent-delivery-model.md).

## Building an engine

The engine is declared through its **builder** in one visible block, and the declaration is the one and
only way anything gets into the engine.

**Every registration surface follows one idiom**: a builder method takes an `Action` over a short-lived
registrar and returns the builder —

```csharp
ILocalTessagingEngineBuilder RegisterTessageBusHandlers(Action<ITessageBusHandlerRegistrar> register);
ILocalTessagingEngineBuilder RegisterTypermediaHandlers(Action<ITypermediaHandlerRegistrar> register);
ILocalTessagingEngineBuilder ObserveTevents(Action<ITeventObservationRegistrar> observe);
```

`ILocalTessagingEngineBuilder` is what a plain container's engine is declared through, and `EndpointBuilder`
implements it too, retaining methods of its own that return `EndpointBuilder` for its chains: one method that
takes it declares an application's handlers for either composition.

The registrar exists only inside the callback. Nothing can hold a registrar and mutate the engine later:
the callback's end is the registration's end, the build closes the handler map, and any attempt to register
afterward explodes. Encapsulation and chainability come from the same shape.

There is one handler registrar per communication style: the TessageBus's takes tevents and exactly-once
tommands, Typermedia's takes tueries and typermedia tommands. Within each, the tessage's own type carries its
kind, guarantee, and synchrony, so the verbs differ only by handler shape:

```csharp
container.Registrar.LocalTessagingEngine(engine => engine
   .RegisterTessageBusHandlers(handle =>
   {
      handle.ExactlyOnceTevents.ForTevent(async (IAccountTevent tevent, IUnitOfWorkResolver unitOfWork) => ...);
      handle.ExactlyOnceTommands.ForTommand(async (DeactivateAccount tommand, IUnitOfWorkResolver unitOfWork) => ...);
   })
   .RegisterTypermediaHandlers(handle =>
   {
      handle.Tueries.ForTuery((GetAccountTuery tuery, IScopeResolver scope) => ...);
      handle.Tommands.ForTommand((Register tommand, IUnitOfWorkResolver unitOfWork) => new RegistrationResult(...));
   })
   .ObserveTevents(observe => observe
      .ForTevent((IAccountTevent tevent) => ...)));
```

Type mappings are not declared on the engine builder: a component declares the assemblies whose type
identities it needs where it is registered, through the registrar
(`registrar.RequireMappedTypesFromAssemblyContaining<T>()`), and the container composes one type map from every
such declaration — serving persistent stores and, when an endpoint wraps the engine, the wire. Store integrations (a tevent store's `HandleTaggregate`, a document db's
`HandleDocumentType`) plug into this same registration surface: they are handler contributors like any
other, arriving before the build like everything else.

The same declaration block is the surface *everywhere* — a plain container, a best-effort endpoint, an
exactly-once endpoint — so an application's handler registrations run unchanged under any composition.

## Synchrony follows the call

Every door has a synchronous form beside its asynchronous one — `Publish`/`PublishAsync`, `Send`/`SendAsync`,
`Execute`/`ExecuteAsync`, `Get`/`GetAsync`, `Post`/`PostAsync` — and every handler kind has a synchronous
registration form beside its asynchronous one, exactly-once kinds included:

- **A synchronous call runs only handlers registered in their synchronous form.** It runs them on the calling
  thread, and waiting there for an asynchronous one would need a free thread-pool thread, which stalls while
  the pool is busy. If it encounters an asynchronous registration, it fails before any handler runs, saying to make
  the asynchronous call or register the synchronous form. The check goes by the form a handler was
  registered in, never by whether its task happened to be complete, so it fails the same way every time.
- **An asynchronous call runs either kind.**
- **The synchronous paths are synchronous down to the database:** an exactly-once tevent's outbox rows, a
  tommand's outbox or inbox rows, and the bind of a tommand to its receiver, each on the calling thread,
  with the same rows, transaction and order as the asynchronous path. Never a multi-statement command on
  PostgreSQL, whose second statement Npgsql would send from the pool.
- **The administration surfaces are async** — readiness is an awaitable by nature.

The unit-of-work choreography is async-flow-safe: the ambient transaction flows across awaits. The
consequence the consistency law makes explicit — locks held across the awaits of in-boundary handlers — is
part of the law's price tag, addressed by its three alternatives, never by weakening a handler's transactionality.

The Teventive taggregate model raises tevents synchronously from constructors and domain methods, and the
store publishes them with `Publish` where they are raised, exactly-once tevents too. So a participation
handler of a taggregate's tevents is registered in its synchronous form.

## Domains, endpoints, processes

Three concepts, deliberately orthogonal:

- **The domain (or subdomain)** owns the database and the model. **A database belongs to a domain — never
  to an endpoint.** The domain's aggregates, query models, and stores live in it, shared among the domain's
  endpoints as the domain designers see fit — domain data is not Tessaging's business.
- **The endpoint** is a consistency-and-handling unit *within* a domain: its own container, engine, handler map,
  identity, address, and segregated tessaging state. An endpoint can be a microservice inside a
  potentially huge domain, knowing almost nothing of the rest of it — it declares its own type mappings and
  its own serializer, which is what makes extracting it to its own process a deployment act rather than an
  untangling. **Any number of endpoints live in one domain, and adding one is a handful of lines of code.**
- **The process** is pure deployment. A domain's endpoints may span processes; one process may host
  endpoints of several domains; the choice is free — except that **an endpoint runs in exactly one
  process at a time**. Two processes claiming the same endpoint is a misconfiguration that fails loud
  at startup (the endpoint catalog's process lock — see [storage](storage.md));
  tolerating it — failover, fault tolerance — is its own future design effort.

A **host** (`EndpointHost`, in `Compze.Hosting`) is an optional convenience owning several endpoints'
lifecycles in one process. Endpoints are first-class; a host adds nothing an endpoint cannot do alone, and
co-hosted endpoints converse exactly as separated ones do — through real transport connections, never
through a same-process shortcut.

## Tessaging storage within the domain database

The exactly-once machinery's atomicity *is* its co-location with domain data: the outbox row commits inside
the sending execution's transaction, and the inbox's handled-bookkeeping commits inside the receiving
execution's transaction. Every endpoint's tessaging state therefore lives in the **same database as the
domain data its executions touch** — segregated per endpoint: each endpoint owns a prefixed table-set (its
inbox, outbox, and durably stored known peers, under the endpoint's name as prefix), the domain-level tables
(type-id interner, tevent store, document db, endpoint catalog) are shared by every endpoint that joins,
and the endpoint catalog enforces name uniqueness and the one-process-per-endpoint rule. A best-effort
endpoint has no database and none of the above; the law and the boundary hold for it unchanged. The whole
story — the prefix rule, the catalog, the process lock, schema creation — is
[storage](storage.md).

## Endpoints

An **endpoint** is an engine given identity and a wire: an `EndpointId` (stable identity across restarts),
one transport server with one address, discovery and announcement, the router, known peers, and the
TessageBus delivery machinery of its tier. There are exactly two endpoint types
(`Compze.Tessaging.Endpoints`), and they differ **only in their TessageBus rung** — what crossing the
boundary guarantees:

- **`BestEffortEndpoint`.** No database. Known peers tracked for the process's lifetime; per-peer best-effort tevent
  queues that outlive connections (queue-while-down, `RequirePeers` queues for peers that must be discovered before
  anything is dropped, a bound per peer, `DoNotQueueTeventsFor` opt-down); arriving tessages dispatch
  through the engine's executor.
- **`ExactlyOnceEndpoint`.** Everything above, plus the durable vertical in its domain's database:
  the inbox (receiver dedup, transactional retry), the outbox (durable rows, recovery backlog, per-peer
  exactly-once in-order delivery streams, and tevents held for `RequirePeers` peers until they are discovered), durably
  stored known peers, and the tommand senders —
  `IUnitOfWorkTommandSender` / `IIndependentTommandSender`.

Both endpoint types serve **all four message kinds, unconditionally**. What an endpoint understands is its
handler map; what it announces to peers is its advertisement; which machinery carries a given tessage is decided by the
tessage's type *and the consistency law*: a send whose handler is in the handler map executes inline, in the
sender's execution — exactly-once by construction, no delivery machinery involved — unless the handler is
deferred, when the endpoint's own inbox handles it after the sender commits, and a send whose handler lives
elsewhere crosses the boundary through the tier's machinery. Typermedia behaves identically
on both tiers — request/response neither queues nor persists. A send whose guarantee the composition cannot
honor fails loud, never silently downgrades.

An endpoint also extends the set with the remote-facing interfaces: `IRemotableTypermediaNavigator` for
navigating other endpoints' typermedia, and (on the exactly-once tier) the tommand senders.

The third composed shape is the **pure client** — `TypermediaClient`: a navigator and a transport client
with no server — an external application navigating an endpoint's typermedia at a known address.

Each endpoint type is a plain composition root: it openly lists its parts, and composition choices are
parameters filled through its builder (`ExactlyOnceEndpointBuilder` /
`BestEffortEndpointBuilder`) — see the composition walk-through in
[Compze hosting](../../Compze.Hosting/dev_docs/hosting.md).

### One router, one advertisement

Each endpoint runs one router (`TessagingRouter`). Connections are keyed by `EndpointId`; routes are
derived from peers' advertisements — tevent subscriptions by type-assignability, single-handler kinds by
exact type — with one route policy across all kinds: several known handlers for a single-handler type
is a diagnosable send-time condition whose remedy is bringing the current handler up, never a crash and
never a silent pick.

Discovery is one question: every endpoint serves the endpoint-information query over its one transport
server, responding with its name, its `EndpointId`, and its advertisement. One advertisement describes
everything the endpoint serves, for every message kind.

Routes lead only to *other* endpoints. Nothing self-addressed ever crosses the wire: the handler map serves
tommands inline and tevents by in-boundary participation, so the router maintains no connection to self.

### Known peers and administration

An endpoint records the identity and latest advertisement of every peer it discovers. A best-effort endpoint
holds these in memory for the process's lifetime. An exactly-once endpoint stores them in its database.
The endpoint uses known peers for fan-out, receiver binding, queue-while-down and waiting. When
a peer removes types from its advertisement, pending tessages of those types are stranded and reported. The
whole story is
[peers](peers.md).

Administration surfaces:

- **Known peers, read-only** (`IKnownPeers`): the known peers, for observation and waiting. Retiring a
  departed peer deliberately — resolving what is held for it, removing it from the peer registry — is future design,
  deliberately unimplemented: [removing known peers](peers.md#removing-known-peers-future-design-deliberately-unimplemented).
- **Readiness** (`IEndpoint.AwaitReadinessAsync`): awaitable "handlers for these types are available" —
  safe to start taking traffic.
- **The administration bus** (`ITessagingAdministration`): every endpoint's own administration. Today, in the
  endpoint's own process: its tessages marked failed, listed and retried through a typermedia API of its own
  (`IAdministrationNavigator`), and administration tevents (`ITessageHandlingAttemptFailed`, `ITessageMarkedFailed`) delivered to the
  observers it declares with `ObserveAdministrationTevents`. Increment 1 of
  [the administration bus's design](TODO/tessaging-administration-bus.md), which grows it into a bus of its own, beside
  the application's, sharing nothing with it.

Readiness's sibling on the way down — quiescence, an awaitable "no volatile work is in flight across the
suite" — is sketched in
[the style-substrate evaluation](DONE/style-substrate-and-hosting-evaluation.md) and awaits its own design
effort; today the testing host's tessages-in-flight tracker serves the need for tests only.

## What is parameterized

Composition choices are parameters and strategies, not plugins:

- **The tier** — best-effort or exactly-once endpoint (or no endpoint at all: just the engine).
- **The transport protocol** — named pipes or TCP; a strategy behind the one transport server and
  client.
- **The domain database an exactly-once endpoint joins** — which engine backs it; typed so the pairing is
  routed by the compiler (`MsSqlDomainDatabase(...)` and kin).
- **The serializer** — one parameter, per endpoint.
- **Topology declarations** — `ParticipateIn(registry)` / `DiscoverEndpointsThrough` / `AnnounceAddressTo`;
  `RequirePeers`; `DoNotQueueTeventsFor`.
- **The DI container** — pluggable underneath everything, orthogonal to all of the above.

## Lifecycle and topology

Each endpoint drives its own phases: `StartAsync` runs listen → announce → send in order, and `StopAsync` —
which disposal runs unless the endpoint already stopped — runs the mirror: retract → stop sending → stop
listening. An announced address is always one that is actually
listening, in every process topology, because the ordering is per-endpoint; there is deliberately no
ordering *between* endpoints, co-hosted or not. Startup order is nobody's problem: readiness fronts the
wait where an application wants it paid, waiting sends absorb the churn windows, and queue-while-down and
`RequirePeers` hold one-way tessages for peers not yet discovered (see [peers](peers.md)).

**Addresses come in two deployment strategies; identity is the `EndpointId` in both:**

- **Generated** — the same-machine deployment: a fresh address per start (a new pipe name, a dynamic
  port), distributed by the interprocess registry, zero configuration. The address is the instance;
  restarts move it; discovery follows.
- **Configured** — the network deployment: the endpoint listens at the configured address — a stable hostname and
  port, DNS, a load balancer — and discovery is a fixed address list or whatever registry the environment
  provides. No firewall rule ever chases a random port. **Not built yet** (2026-11-24): every transport on main
  listens on a generated address; the work toward it is
  [TCP transport and discovery across machines](TODO/tcp-transport-and-discovery-across-machines.md).

Topology is continuous convergence either way: every router continuously reconciles its connections
against what its registry says now, so endpoints appearing, disappearing, and restarting are followed — at
signal latency where the registry signals, at the reconcile interval where it cannot. A fixed address list
converges once and stays. The same-machine story — the named-pipe transport, the interprocess registry, the
reconciliation — is
[on one machine](https://compze.net/docs/tessaging/on-one-machine.html). An endpoint behaves
identically whether its peers share its process, its machine, or neither.

## Testing

Tests host real endpoints with the real pipelines: the production announce/discover registry, real
transports, real (throwaway, pooled) databases — no mocks. Per-tier test wiring passes each endpoint its
test concerns (the tessages-in-flight tracker, the pooled database, the matrix-selected transport and
serializer) at construction. A test cannot pass while work is silently in flight: disposal waits until the
tracker reports no tessages in flight, including in observation queues, and rethrows background exceptions no assertion
observed. The testing host and the pluggable-component matrix are described in
[Compze hosting](../../Compze.Hosting/dev_docs/hosting.md). The specs live in
`test/Compze.Tessaging.Specifications` (the project's own: storage rules, typermedia navigation, the pure
client) and `test/Compze.Tessaging.IntegrationSpecifications` (the black-box conversation suite, known peer specifications, readiness,
same-machine real-process specs), on shared fixtures from `test/Compze.Tessaging.Tests.Infrastructure`.
