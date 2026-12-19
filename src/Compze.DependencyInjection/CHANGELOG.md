# Changelog

All notable changes to Compze.DependencyInjection will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/).

## 0.69.0-alpha

- **A container no longer stops singletons as the first step of its disposal.** Stopping what runs in the background,
  such as Compze.Tessaging's engine, is the application's shutdown, before it disposes the container. A container's
  asynchronous disposal still finishes the asynchronous disposals of the scopes of synchronous runs first, and its
  synchronous disposal still refuses while one of them is running.
- **No longer depends on Compze.Internals.Logging or Compze.Internals.SystemBX.** It logged two lines, on cloning a
  container and on creating a child container's builder, which are gone, and it has copies of the few SystemBX helpers it
  used. Code that used either package through this one references it directly.
- **The unit of work moved to its own package, Compze.UnitOfWork,** into the namespace `Compze.UnitOfWork`:
  `IUnitOfWorkResolver`, `UnitOfWorkId` and the `ExecuteUnitOfWork` and `ExecuteUnitOfWorkAsync` runners. Reference
  Compze.UnitOfWork and add `using Compze.UnitOfWork;` where you use them. Compze.DependencyInjection no longer uses
  `System.Transactions`.
- **`ExecuteInIsolatedScope` and `ExecuteInIsolatedScopeAsync` are on `IScopeFactoryCE`,** in the same namespace as before,
  so calls to them don't change.
- **New: `RequireSynchronousDisposeMethodOfAllResolvedComponents` on `IScopeResolver`,** for a runner that must refuse a scope needing asynchronous
  disposal before its work ends, such as before it commits a transaction. It throws at once if the scope already owns a
  component that implements only `IAsyncDisposable`, and refuses such a component from then on. A factory result it
  refuses is disposed at once, and the scope's own `DisposeAsync` waits for that disposal before disposing the scope's
  other components and reports its failure. The scope's `Dispose` throws while that disposal is still running.
- **A refusal no longer names a runner:** it names the component and says to use the asynchronous form of the runner that
  runs the work.

## 0.68.1-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.68.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.67.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.66.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.65.0-alpha

- **Breaking.** `Abstractions.IScope` now implements `System.IAsyncDisposable`. Asynchronous units of work and isolated
  scopes await disposal. Synchronous disposal of a container or scope refuses before disposing anything if it owns
  a Compze component that only implements `System.IAsyncDisposable`. Use `await using` or call
  `IAsyncDisposable.DisposeAsync`. For components that implement both interfaces, synchronous disposal calls
  `IDisposable.Dispose` on the calling thread.
- Use `IScopeFactoryUnitOfWorkRunner.ExecuteUnitOfWorkAsync` or `IScopeFactoryUnitOfWorkRunner.ExecuteInIsolatedScopeAsync`
  for work that may create an async-only component in its scope. The synchronous unit of work refuses before
  commit and rolls back. A failure of the work itself takes precedence. A transaction completion callback that
  first requests such a component fails at resolution and cannot undo a commit. Cleanup can finish in the
  background. Asynchronous container disposal awaits it. Synchronous container disposal refuses while it is
  pending. Both report cleanup failures.

## 0.64.0-alpha

- **Every Compze package now releases at one version, and requires the Compze packages it depends on at exactly that
  version:** each release publishes all of them. Upgrade them together, all to one version: NuGet refuses a mix of
  versions.

## 0.25.1-alpha

- Uses Compze.Threading 0.30.0, which supports choosing a clock for condition waits.
- **Requires newer minor versions of other Compze packages:** Compze.Threading 0.30.0 (was 0.29.0). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.25.0-alpha

- **Breaking: built against the packages that mark a bux BX, not CE:** BX marks a bux, our word for beautifying,
  simplifying extensions for another library. They are Compze.Internals.SystemBX 0.37.0-internal, which was
  Compze.Internals.SystemCE, and Compze.SystemBX 0.5.0-beta, which was Compze.SystemCE, with Compze.Unit 0.8.0 and the
  Threading family 0.29.0, released from [mlidbom/Compze.Utilities](https://github.com/mlidbom/Compze.Utilities). What code
  of yours that uses them renames:
  - `using Compze.SystemCE;` for `Unit` becomes `using Compze;`, needed only outside a namespace under `Compze`, and
    `using static Compze.SystemCE.UnitStatics;` becomes `using static Compze.UnitStatics;`.
  - The namespaces `Compze.SystemCE` and `Compze.Internals.SystemCE` become `Compze.SystemBX` and
    `Compze.Internals.SystemBX`, and each `CE` below them `BX`, such as `Compze.Internals.SystemBX.LinqBX`.
  - Their classes' `CE` becomes `BX`: `LazyCE` is `LazyBX`, `StringCE` is `StringBX`, and so on; `IAsyncLockCE` is `IAsyncLock`.
  Their changelogs list each.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.Logging 0.14.0-alpha (was 0.13.0-alpha), Compze.Threading 0.29.0 (was 0.28.0), Compze.Underscore 0.8.0 (was 0.7.0), Compze.Unit 0.8.0 (was 0.7.0). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.24.0-alpha

- Compze.Threading now releases independently of Compze.Threading.Interprocess. If you also use Interprocess, pair its 0.28.0-alpha release with Threading 0.28.0.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.Logging 0.13.0-alpha (was 0.12.0-alpha), Compze.Internals.SystemCE 0.36.0-internal (was 0.35.0-internal), Compze.Threading 0.28.0 (was 0.27.0-alpha), Compze.Underscore 0.7.0 (was 0.6.1-beta), Compze.Unit 0.7.0 (was 0.6.1-beta). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.23.0-alpha

- **An assertion that passes no longer builds anything of its failure message.** Those whose messages hold values built the
  message's closure on every call, also when the assertion passed; they now take Compze.Contracts 0.8.0's interpolated message,
  which is formatted only when the assertion fails. The exceptions and their messages are as before.
- **Requires newer minor versions of other Compze packages:** Compze.Contracts 0.8.0 (was 0.7.3), Compze.Internals.Logging 0.12.0-alpha (was 0.11.2-alpha), Compze.Internals.SystemCE 0.35.0-internal (was 0.34.0-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.22.0-alpha

- **Built against the Threading family 0.27.0-alpha,** released from [mlidbom/Compze.Utilities](https://github.com/mlidbom/Compze.Utilities). Nothing a consumer of this package sees changed.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.34.0-internal (was 0.30.0-internal), Compze.Threading 0.27.0-alpha (was 0.26.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.21.0-alpha

- **Built against the Threading family 0.26.0-alpha,** released from [mlidbom/Compze.Utilities](https://github.com/mlidbom/Compze.Utilities). Nothing a consumer of this package sees changed.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.30.0-internal (was 0.29.0-internal), Compze.Threading 0.26.0-alpha (was 0.24.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.20.1-alpha

- **Built against Compze.SystemCE 0.1.0-beta,** released from [mlidbom/Compze.Utilities](https://github.com/mlidbom/Compze.Utilities), where the conveniences of Compze.Internals.SystemCE that it uses moved. Nothing a consumer of this package sees changed.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.29.0-internal (was 0.28.0-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.20.0-alpha

- **A container's disposal that fails both to stop the singletons whose stop needs it and to dispose its components throws an `AggregateException` whose message says so,** where its message was .NET's default, "One or more errors occurred." So does the `AggregateException` of several such stops that failed. What is thrown, and in what order, is unchanged: the disposal goes through Compze.Internals.SystemCE's `FailureGatherer`.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.28.0-internal (was 0.24.0-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.19.1-alpha

- Internal: compares through Compze.Internals.SystemCE's ordinal helpers. Nothing changes for consumers.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.24.0-internal (was 0.22.0-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.19.0-alpha

- **Built against the Threading family 0.24.0-alpha,** released from [mlidbom/Compze.Utilities](https://github.com/mlidbom/Compze.Utilities). Nothing a consumer of this package sees changed.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.22.0-internal (was 0.21.1-internal), Compze.Threading 0.24.0-alpha (was 0.20.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.18.0-alpha

- **A container stops the singletons whose stop needs it, such as Compze.Tessaging's engine, as the first step of its disposal,** while it still begins scopes. It then disposes its components, also when a stop failed, and throws the failures afterwards.
- **Breaking, for a container adapter of your own: `DependencyInjectionContainer.Dispose()` and `DisposeAsync()` can no longer be overridden.** Implement `DisposeComponents()` and `DisposeComponentsAsync()` instead, which the container calls once, after those stops.

## 0.17.1-alpha

- **Internal, for Compze.Teventive: the unit of work that began a transaction is found from the transaction until `ExecuteUnitOfWork` returns,** also after the transaction has aborted, as when the unit of work outlives its timeout. Compze.Teventive then tells a unit of work whose transaction has aborted from a transaction that no `ExecuteUnitOfWork` began. Nothing a consumer of this package sees changed.

## 0.17.0-alpha

- **Every container has a clock: the `TimeProvider` registered in it, or else `TimeProvider.System`.** The container decides when it is built, so a registration of your own clock, such as a test's `FakeTimeProvider`, replaces the default wherever it comes among the registrations. A clone or a child container doesn't copy the default: it decides again when it is built, so a test's clone of a suite's container can register its own clock.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.Logging 0.11.0-alpha (was 0.10.0-alpha), Compze.Internals.SystemCE 0.21.0-internal (was 0.20.1-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.16.0-alpha

- **Breaking: `IComponentRegistrar.TryGetTestingRegistrar<T>()` is gone,** and with it the way a registrar of a consumer's own could answer production wiring with a testing substitute. Nothing in Compze called it. A test composes its components on its root container instead, by calling their published registrations, such as `PgSqlTestDatabases()`, before the production registrations run: [Compze.Tessaging.Hosting.Testing's README](https://github.com/mlidbom/Compze/blob/main/src/Compze.Tessaging.Hosting.Testing/README.md) shows how.
- **Breaking: a container builder creates its own registrar, and a consumer can no longer supply one.** `ComponentRegistrar` is internal, and `IComponentRegistrar.Clone()` is gone. Of what only a container adapter of your own would use, `ContainerBuilder`'s constructor takes no registrar, `DependencyInjectionContainer`'s constructor takes no source registrar, and `DependencyInjectionContainer.CreateConcreteBuilder()` takes no registrar.

## 0.15.0-alpha

- **Built against the Threading family 0.20.0-alpha,** now released from [mlidbom/Compze.Utilities](https://github.com/mlidbom/Compze.Utilities), and with it Compze.Contracts 0.7.3, Compze.Unit 0.6.1-beta and Compze.Underscore 0.6.1-beta. Nothing a consumer of this package sees changed.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.Logging 0.10.0-alpha (was 0.9.1-alpha), Compze.Internals.SystemCE 0.20.0-internal (was 0.19.0-internal), Compze.Threading 0.20.0-alpha (was 0.17.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.14.1-alpha

- **Awaits through `caf()` from Compze.Threading,** where it moved from Compze.Internals.SystemCE. Code of yours that calls `caf()` needs `using Compze.Threading.Tasks;` once this upgrade brings the new Compze.Internals.SystemCE. Nothing else changed.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.19.0-internal (was 0.18.3-internal), Compze.Threading 0.17.0-alpha (was 0.16.3-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.14.0-alpha

- **Compze no longer supports the DryIoc and LightInject containers:** Compze.DependencyInjection.DryIoc, Compze.DependencyInjection.LightInject and their `.Extensions.Hosting` packages get no further releases. Their last versions stay on nuget.org, built against the versions of Compze before this one. Use Compze.DependencyInjection.Microsoft or Compze.DependencyInjection.Autofac.
- **Internal: the tracking of the disposable components of the tracked transient lifestyle that only the DryIoc and LightInject adapters used is gone,** and so is the access to its internals that it granted them. Nothing public changes.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.18.3-internal (was 0.17.0-internal), Compze.Threading 0.16.3-alpha (was 0.15.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.13.0-alpha

- **Faster: registering components no longer checks them against a set rebuilt from every registration before them, and `Build()` no longer searches every registration for each dependency of each,** so both cost time in proportion to the number of registrations, not to its square. A clone's or a child's builder receives each of its source container's registrations in a call of its own: cloning a container of 100 registrations, and building the clone, now takes about a quarter of the time it did. Nothing public changes.

## 0.12.0-alpha

- **Internal: holds the tracking of the disposable components of the tracked transient lifestyle that Compze.DependencyInjection.DryIoc and Compze.DependencyInjection.LightInject share,** as neither container disposes the transient components it creates, and grants both adapters its internals for it. Nothing public changes.
- **Documentation: `ExecuteUnitOfWork` joins an ambient transaction only at `ReadCommitted`, a unit of work's isolation level,** and its remarks now say so, and that a `TransactionScope` of the caller's own begins one at `Serializable` by default. With Compze.Internals.SystemCE's next version, joining one at another level throws an `InvalidOperationException` naming both, and a unit of work's transaction that a participant refuses to commit throws a `TransactionAbortedException` whose message gives the reason.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.Logging 0.9.0-alpha (was 0.8.1-alpha), Compze.Internals.SystemCE 0.17.0-internal (was 0.16.0-internal), Compze.Threading 0.15.0-alpha (was 0.14.1-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.11.1-alpha

- **Internal: built against Compze.Internals.SystemCE 0.16.0-internal, whose `caf()` resumes on the thread pool,** which this version requires. The version before fails at runtime against that SystemCE, whose `caf()` returns an awaitable of Compze's own.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.Logging 0.8.1-alpha (was 0.7.0-alpha), Compze.Internals.SystemCE 0.16.0-internal (was 0.14.0-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.11.0-alpha

- **Internal support for Compze.Tessaging's inbox; nothing public changes:** a unit of work whose transaction times out after a timeout its caller gives, where every unit of work's times out after 45 seconds, for the handlers whose registrations choose their transaction timeout.
- **Documentation: on Linux, the synchronous `ExecuteUnitOfWork` over a server database waits for a free thread-pool thread for each answer,** so synchronous units of work on pool threads that block, waiting for one another, can stall one another's database calls for seconds, on Linux only. Its remarks now say so, and to run such work with `ExecuteUnitOfWorkAsync` there.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.14.0-internal (was 0.9.0-internal), Compze.Threading 0.14.1-alpha (was 0.12.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.10.0-alpha

- **Internal support for Compze.Teventive's units of work; nothing public changes:** a unit of work that `ExecuteUnitOfWork` begins a transaction for can be found from that transaction until it completes, so that a taggregate store reached through a reference a caller holds works in the unit of work's scope. Compze.Teventive's new version requires this one.
- **Internal support for Compze.Teventive.MemoryImageStateStore; nothing public changes:** a component can declare the services it resolves from the container's root while it runs, and `Build()` refuses one that is scoped, or takes a scoped service directly or through the tracked transients it takes, with an `InvalidLifeStyleCombinationException` naming the component, the service and the scoped service, the same with every container. The memory image state store declares the taggregate classes it builds through the container. Compze.Teventive.MemoryImageStateStore requires this version.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.9.0-internal (was 0.8.0-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.9.0-alpha

- **Targets .NET 11 (`net11.0`) instead of .NET 10, and is compiled with runtime async:** the runtime, instead of state machines the compiler generates, suspends and resumes its async methods, so live stack traces show the real call chain. An application that uses this version must target .NET 11.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.Logging 0.7.0-alpha (was 0.4.1-alpha), Compze.Internals.SystemCE 0.8.0-internal (was 0.4.0-internal), Compze.Threading 0.12.0-alpha (was 0.9.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.8.0-alpha

- **The async unit-of-work envelope**: `ExecuteUnitOfWorkAsync` (action and result forms) pairs one fresh scope with one transaction whose ambient flows across the function's awaits — one unit of work legitimately migrates across pool threads, its identity its transaction — and `ExecuteInIsolatedScopeAsync` (both forms) is its no-transaction sibling for reads. See `dev_docs/unit-of-work.md`, which now records the async-flow-safety contract and the session-affinity consequence: session usage guards assert transaction affinity, never thread affinity.
- The unit of work is a first-class concept (see `dev_docs/unit-of-work.md`): `ExecuteUnitOfWork` (formerly `ExecuteTransactionInIsolatedScope` — that name described the mechanics; this one names the concept: one scope and one transaction, begun and completed together, committing or rolling back as a whole) hands its callback an `IUnitOfWorkResolver : IScopeResolver` — the typed statement that code runs inside a unit of work. The container never grants the typing (a scope is not necessarily a unit of work); only `ExecuteUnitOfWork` and `UnitOfWorkResolver.From`, which asserts the ambient transaction, do. `ExecuteInIsolatedScope` stays as the deliberately-not-a-unit-of-work context for work that changes nothing. `ExecuteInIsolatedScopeAsync` deleted: zero callers.
- **`IUnitOfWorkResolver` is the unit of work's handle, not only its resolver.** `Id` — a `UnitOfWorkId`, value-equal exactly when it identifies the same unit of work (backed by the transaction's `LocalIdentifier`) — keys logs, caches, and idempotence checks on "which unit of work did this". `OnCommittedSuccessfully(action)` runs after the unit of work commits and never on rollback (the send-on-commit pattern); `OnCompleted(action)` runs however it ends (the cleanup pattern) — the same `TransactionCompleted`-based callbacks the outbox and the connection cleanup already trusted, surfaced on the unit of work's own handle. All three operate on the transaction captured when the resolver was created, never on `Transaction.Current`, so they bind to the unit of work the resolver certifies even where the ambient transaction has drifted.
- `IScopeFactoryTransactionRunner` is `IScopeFactoryUnitOfWorkRunner`: the vocabulary follows the concept the runner serves.
- The container-interface idiom dissolves. Machinery that hid behind an interface only so that its implementation could stay out of sight is plain internal now, below the `_internal`/`_private` sections that superseded the idiom.
- The visibility sweep reaches this package: non-public machinery moves below `_internal`/`_private` namespace sections — the markers that replaced the old `Internal`/`Private` spelling — and types and members are narrowed to the least visibility that compiles.

## 0.7.0-alpha

### Added

- **`IComponentSet<TService>` — component sets as ordinary constructor dependencies.** The injectable counterpart of `ResolveSet`: a component takes `IComponentSet<TService>` through `CreatedBy(...)` and receives the whole set. The container synthesizes the one `IComponentSet<TService>` registration per set service type at `Build()`; its lifestyle follows the members' (Singleton when every member is, Scoped otherwise), so lifestyle validation guards a set dependency exactly like a member dependency; members resolve on enumeration, staying transparent to scope — the `IServiceResolver<TService>` thin-view philosophy. Hand-written `IComponentSet` registrations are rejected (the type is container vocabulary; clone and child containers pass because their registrations carry the container's own `ComponentSet<TService>` implementation), and the raw-member-dependency `Build()` error now recommends `IComponentSet<T>`. A set nothing contributed to is still a set — the empty one: a `CreatedBy(...)` dependency on an `IComponentSet<TService>` with no `ForSet(...)` members receives the empty set (synthesized as a singleton), because zero contributions is a legitimate state for a contribution seam, not a wiring error.

## 0.6.0-alpha

### Added

- **Component sets — `ForSet<TService>()` and `ResolveSet<TComponent>()`.** A component can register as a member of a component set instead of a singular service: `Singleton.ForSet<TService>()` (and the `Scoped`/`TrackedTransient` equivalents) joins many registrations under one contract type, all returned together by `ResolveSet<TComponent>()` on `IServiceResolver`/`IScopeResolver`/`IRootResolver`/`IDependencyInjectionContainer`/`IScope`. A service type is exclusively singular or a component-set type, container-wide — `ContainerBuilder` rejects a type registered as both, in either order, while multiple set-member registrations sharing a type is the entire point and is unrestricted. A component that needs to be both independently resolvable and a set member gets there by composing two registrations (a normal one plus a set registration whose `CreatedBy(...)` depends on the first) — not by relaxing the exclusivity rule.
- **`CreatedBy(...)` constructor dependencies on a component-set type are now rejected at `Build()`.** Such a dependency is always resolved singularly, which would silently bind to whichever set member the container resolves first rather than the whole set — this is now a clear `Build()`-time error instead of a runtime surprise.

### Fixed

- **Component sets now cross into child containers.** `CreateChildContainerBuilder()` delegated every singleton to the parent by resolving it singularly — forbidden (and ambiguous) for a component set's service type, so any set member broke child-container creation. Singleton set members now delegate like every other singleton — same instances, not disposed by the child — fetched through the parent's `ResolveSet`; non-singleton members are copied like their singular counterparts. A set mixing singleton and non-singleton members is rejected with a clear message, since fetching its singleton instances would force the non-singleton members to instantiate from the parent's root scope.

### Note

- **`ResolveSet<TComponent>()` makes no promise about result order.** Registrations are handed to the underlying container in the order they were received, but what order they come back out in during collection resolution is up to that container — this varies across the supported containers and is not part of Compze's contract.

## 0.5.0-alpha

### Changed

- **Polish the fluent registration API so that CreatedBy always comes last.** 

## 0.4.2-alpha

### Fixed

- **The `AllowSingletonDependent()`/`AllowScopedDependent()` opt-ins now travel to the `IServiceResolver<TService>` registrations that `WithServiceResolver()` adds.** Previously the resolver registrations were always created without the opt-ins, so a singleton could depend on an opted-in transient directly but was rejected when depending on its resolver instead.

## 0.4.1-alpha

### Changed

- **`WithAssociatedRegistrations()` now expands recursively.** An associated registration may itself carry associated registrations — every registration reachable this way is added to the container exactly once. Previously only one level was expanded and deeper levels were silently dropped.

### Fixed

- **Duplicate service types within a single `Register()` call — or among associated registrations — were not detected.** Duplicate-registration validation only checked new registrations against those already registered, never the new batch against itself. Both now throw the same "already registered" `InvalidOperationException`.

## 0.4.0-alpha

### Added

- **`WithAssociatedRegistrations()` — a general registration extension point.** A registration can carry extra registrations that are added to the container alongside it (validated and lifestyle-checked like any other). Feature helpers build on this instead of being baked into the core as special cases, and consumers can write their own such helpers.
- **`IServiceResolver<TService>` — the supported way to break a constructor-injection cycle.** Opt a component in with `.WithServiceResolver()` on its registration, then depend on `IServiceResolver<TService>` instead of the service itself; the depending side is constructed immediately holding only the resolver and obtains the real service later via `Resolve()`. A resolver is exposed for each service type the component is registered under. Each is registered at the target's own lifestyle, so a dependency on it is subject to exactly the same lifestyle validation as a direct dependency (a singleton still may not take an `IServiceResolver<TScoped>`). Implemented as an ordinary extension on top of `WithAssociatedRegistrations()`, not a core special case. Replaces the old kludge of injecting the whole `IServiceResolver`/`IRootResolver` and resolving by hand.

### Fixed

- **Autofac adapter: the resolver handed to singleton and transient factory methods is now valid for the created component's lifetime, not just the resolve operation** (it wraps the owning `ILifetimeScope` rather than the operation-scoped `IComponentContext`). Required for deferred `IServiceResolver<TService>` resolution, which stores the resolver and uses it after construction; the other adapters already behaved this way.

## 0.3.0-alpha

### Changed

- **Migrated from the Ambient Composition Model (ACM) to the Closure Composition Model (CCM).** AsyncLocal scope tracking is gone; callers resolve from an explicit `IScope` / `IScopeResolver` they hold. Container adapters are now thin wrappers — no more `AsyncLocal`, scope stacks, or `PushExternalScope`/`PopExternalScope`. This aligns Compze with the dominant .NET containers (Microsoft.Extensions.DependencyInjection, Autofac) and eliminates the disposal races, event-subscription pain, and scope push/pop bugs the ambient model produced.
- **Builder/container type split.** `IContainerBuilder` (configure phase) and `IDependencyInjectionContainer` (use phase) are now separate types. The type system enforces the boundary: builders can't resolve, built containers can't register. Enables ASP.NET integration where multiple Kestrel instances share a parent container via child containers.
- **New interface hierarchy** replacing the conflated `IServiceLocator`:
	- `IComponentRegistrar` — registration only
	- `IContainerBuilder` — registrar + `Build()`
	- `IDependencyInjectionContainer` — composes `IRootResolver`, `IScopeFactory`, `Clone()`
	- `IRootResolver` — root-level resolution (singletons, transients)
	- `IScopeFactory` — `BeginScope() → IScope`
	- `IScopeResolver` — resolution within a scope (all lifestyles)
	- `IScope` — owns scope lifetime, exposes its resolver
	- Each consumer receives exactly the capability it needs (ISP at the foundation).

### Added

- **Child container support.** Each child gets its own `IServiceProviderFactory` lifecycle — required for ASP.NET Core scenarios where the host's DI integration finalizes the container.
- **Captive dependency validation.** Singleton→TrackedTransient and Scoped→TrackedTransient dependencies are rejected by default.
	- Opt-in via `.AllowSingletonDependent()` and `.AllowScopedDependent()` on transient registrations.
- **TrackedTransient lifestyle** (formerly UntrackedTransient): every resolve returns a new instance; the container disposes it with the resolving scope, or with the container itself when resolved from the root — matching Microsoft.Extensions.DependencyInjection's transient semantics. (A caller-owns-disposal plain `Transient` lifestyle was considered but judged too complex to be worth implementing.)
- Throws on resolving scoped services from the root (with opt-out for MS DI compliance).

### Removed

- **`IServiceLocator` and `ILegacyContainer`** — replaced by the new interface hierarchy above.
- **SimpleInjector adapter** — no longer maintained; use Autofac, DryIoc, LightInject, or Microsoft.Extensions.DependencyInjection.

### Renamed

- Package renamed from [Compze.Utilities.DependencyInjection](https://www.nuget.org/packages/Compze.Utilities.DependencyInjection/). Previous releases under the old name: up to 0.2.0-alpha.1.

## 0.2.0-alpha.1 *(as Compze.Utilities.DependencyInjection)*

Refactoring.

## 0.1.0-alpha.3 *(as Compze.Utilities.DependencyInjection)*

- Initial pre-release
