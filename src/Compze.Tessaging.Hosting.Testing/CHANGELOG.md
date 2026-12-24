# Changelog

All notable changes to Compze.Tessaging.Hosting.Testing will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/).

## 0.116.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.115.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.114.0-alpha

- **A failed assertion throws an exception of another type, with the same .NET base type:** the `StateAssertionFailedException` or
  `ArgumentAssertionFailedException` of `Compze.Internals.Contracts.Exceptions`, where it threw the one of
  `Compze.Contracts.Exceptions`. A specification that names the first should name `InvalidOperationException`, and one that names
  the second `ArgumentException`, which works before and after the upgrade. Unchanged, it compiles while another package still
  brings in Compze.Contracts, and fails. A `catch` that names one of them catches nothing.
- **Requires Compze.Infrastructure's packages at the versions that are built on Compze.Internals.Contracts,** the only change in
  them. Raise those that you pin together with Compze's:
  - Compze.Internals.SystemBX 0.111.0-alpha (was 0.110.0-alpha)

## 0.113.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.112.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.111.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.110.0-alpha

- Requires Compze.Internals.SystemBX 0.110.0-alpha, which Compze.Infrastructure releases from now on, with
  its code unchanged. Compze.Tessaging's changelog says how to raise it.

## 0.109.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.108.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.107.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.106.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.105.0-alpha

- **`AllowHandlersWithMissingDependencies()` now works on every `ILocalTessagingEngineBuilder`:** that of a container without an
  endpoint, whose `LocalTessagingEngine` checks its handlers' dependencies since this version, and an `EndpointBuilder`, as
  before. It moved from `EndpointBuilderTestingExtensions` to `LocalTessagingEngineBuilderTestingExtensions`. Calls on an
  endpoint's builder stay as they are, and need to be recompiled.

## 0.104.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.103.0-alpha

- **`EndpointBuilder.AllowHandlersWithMissingDependencies()` lets a test build an endpoint whose container can't supply what
  some of its handlers take as parameters.** Building such an endpoint fails since this version. The method is for a test
  that builds an application's whole endpoint, and registers only the components that the part it tests needs. A handler
  that lacks something fails when it runs, as before.

## 0.102.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.101.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.100.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.99.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.98.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.97.0-alpha

- **Requires Compze.Threading 0.32.1 and the packages built on 0.32. Raise them all in one move.** Compze.Threading 0.32.0
  was a binary break: a package built on 0.31 fails at run time on 0.32 wherever it awaits through `caf()`, and NuGet
  doesn't warn of it. The set: Compze.Threading.Interprocess 0.33.2-alpha, Compze.DependencyInjection 0.73.0-alpha, the
  Compze.Internals.Sql packages 0.83.0-alpha, Compze.UnitOfWork 0.81.0-alpha, Compze.SerializedData 0.3.0-alpha,
  Compze.Internals.Logging 0.76.0-alpha and Compze.Internals.TransactionsBX 0.79.0-alpha, and in tests Compze.Must 0.21.0,
  Compze.Threading.Testing 0.30.0-alpha and Compze.DbPool 0.42.0-alpha with its service tool.
  Code that names what these renamed renames it:
  - Compze.Threading: `IProcessLock.FindLastHolderDescription()`, `IProcessLockFamily.CreateLock(lockName)`, `NewGlobal` and
    `NewLocal` on `IMutex`, `IAwaitableMutex`, `IProcessShared` and `IAwaitableProcessShared`, `LockTimeoutException`,
    `ConditionWaitTimeoutException`, `TestingTaskRunner.Create(timeout)`, and `IAwaitableMonitor.New()` for the removed
    `WithDefaultTimeout()`.
  - Compze.DependencyInjection: its four classes of extension members end in `MI` where they ended in `CE`.
  - Compze.DbPool: `IDbPool.GetDatabase`, `IReservedDatabase.ShareReservation` and `ShareReservationAsync`, and the pool
    factories `IDbPool.NewMsSql()`, `NewPgSql()` and `NewMySql()`.
  See the [Compze.Threading changelog](https://github.com/mlidbom/Compze.Threading/blob/Compze.Threading/v0.32.1/src/Compze.Threading/CHANGELOG.md#0320).

## 0.96.0-alpha

- **Breaking change for compiled consumers: `EndpointBuilderCE` is `EndpointBuilderTestingExtensions`, and `EndpointCE` is
  `EndpointTestingExtensions`.** Rebuild against this version. Code that calls `LimitAdministrationTeventQueuesTo` and
  `SimulateDowntimeAsync` as members needs no change.

## 0.95.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.94.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.93.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.92.0-alpha

- **Breaking change. Compze now requires Compze.DependencyInjection 0.72.0-alpha.** Rebuild consumers against the new
  version. `ContainerBuilder.Build`, `MicrosoftContainerBuilder.Build` and `AutofacContainerBuilder.Build` return
  `IDependencyInjectionContainer`. Code that named `MicrosoftContainer`, `AutofacContainer` or
  `DependencyInjectionContainer`, which are internal now, names `IDependencyInjectionContainer` instead. Code that named
  `ServiceResolver` or `ScopeResolver` depends on `IServiceResolver` or `IScopeResolver`. The interfaces
  `IMicrosoftBuilderInternals`, `IMicrosoftContainerInternals`, `IAutofacBuilderInternals` and
  `IAutofacContainerInternals` are gone.
  See the [Compze.DependencyInjection changelog](https://github.com/mlidbom/Compze.DependencyInjection/blob/Compze.DependencyInjection/v0.72.0-alpha/src/Compze.DependencyInjection/CHANGELOG.md#0720-alpha).

## 0.91.0-alpha

- **Breaking change. Compze now requires Compze.DependencyInjection 0.71.0-alpha.** Rebuild consumers against the new
  version. Resolve components and sets through `container.RootResolver` or `scope.Resolver`. Use
  `container.ScopeFactory.BeginScope()` and `container.ScopeFactory.ExecuteInIsolatedScope(...)` to start scopes.
  Pass the corresponding property wherever code expects `Abstractions.IRootResolver` or `Abstractions.IScopeFactory`.
  See the [Compze.DependencyInjection changelog](https://github.com/mlidbom/Compze.DependencyInjection/blob/Compze.DependencyInjection/v0.71.0-alpha/src/Compze.DependencyInjection/CHANGELOG.md#0710-alpha).

## 0.90.0-alpha

- **Renamed for standard terms, with no change in behavior.** Replace each sname on the left with the one on the right:
  - `TestingEndpointHost.AwaitFatalStopOfAsync` → `AwaitFatalStopAsync`
  - `TestingEndpointHost.AwaitHandlingFailureOfAsync` → `AwaitHandlingFailureAsync`
  - `HandlingFailure`, the type of this package → `EndpointHandlingFailure`
  - `TestingEndpointHost.DatabaseByEndpointId` → `UseDatabasePerEndpointId`
  - `IEndpointThatFailsItsConnections` → `IConnectionFailingEndpoint`, its `ListeningOnANamedPipe` →
    `StartListeningOnNamedPipe`, and its `ListeningOverTcp` → `StartListeningOnTcp`
  - The parameter `asEachClientConnects` of both → `onClientConnected`, and the parameter `listenOn` of
    `StartListeningOnTcp` → `listenAddress`
  - `ConnectionFailure.BreakEachConnection` → `ImmediateDisconnect`

## 0.89.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.88.0-alpha

- **Renamed for standard terms, with no change in behavior.** Replace each sname on the left with the one on the right:
  - `TestingEndpointHost.AwaitEndpointsHaveMetEachOtherAsync` → `AwaitEndpointsHaveDiscoveredEachOtherAsync`
  - `TestingEndpointHost.AwaitEndpointsAtRestAsync` → `AwaitNoTessagesInFlightAsync`
  - `TestingEndpointHost.DisposeWithoutWaitingForEndpointsToBeAtRestAsync` → `DisposeWithoutAwaitingTessagesInFlightAsync`
  - `TestingEndpointHost.EnvironmentWithoutItsEndpointRegistry` → `EnvironmentWithoutEndpointRegistry`
- **Exception, log and diagnostic messages say the standard terms,** as the documentation now does: "stores" and
  "persists" for "keeps", "handling attempt" for "try", "rejects" for "refuses", "requests" for "asks", "responds" for
  "answers", "timeout" for "patience", "handover" for "hand-over". A specification that asserts on a message's text
  needs the new words. No behavior changed.

## 0.87.1-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.87.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.86.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.85.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.84.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.83.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.82.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.81.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.80.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.79.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.78.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.77.0-alpha

- Requires Compze.DependencyInjection 0.70.0-alpha (previously 0.69.2-alpha). Upgrade any DI adapters to the same version.
  At shutdown the container reports failures of asynchronous scope cleanup it accepted. If cleanup fails after
  the container stops accepting it, DI rethrows the exception on the thread pool, which normally ends the process.
  Compze.DependencyInjection.ComponentSetExclusivityGuard is now internal.

## 0.76.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.75.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.74.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.73.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.72.0-alpha

- Requires Compze.DependencyInjection 0.69.2-alpha, up from 0.69.1-alpha, so a synchronous scope can finish
  after its container closes.

## 0.71.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.70.1-alpha

- **Fixed: the host's disposal and `TestingEndpointHost.AwaitEndpointsAtRestAsync` could declare the endpoints at rest while an
  endpoint was still installing its connection to a peer it had just met.** What the endpoint published meanwhile fanned out to the
  peer, and was left undelivered as the host stopped, until the endpoint's next start. The wait now includes each such connection,
  until its delivery has started.

## 0.70.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.69.1-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.69.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.68.1-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.68.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.67.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.66.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.65.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.64.0-alpha

- **Every Compze package now releases at one version, and requires the Compze packages it depends on at exactly that
  version:** each release publishes all of them. Upgrade them together, all to one version: NuGet refuses a mix of
  versions.

## 0.25.2-alpha

- **A testing host whose disposal timed out now releases its registry and any root container it owns after the last
  endpoint finishes disposal.** No retry is needed. A root supplied by the caller remains the caller's to dispose.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Hosting 0.25.4-alpha (was 0.25.3-alpha), Compze.Tessaging 0.63.2-alpha (was 0.63.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.25.1-alpha

- Fixed a timeout in `TestingEndpointHost.AwaitEndpointsAtRestAsync` and disposal after sending a best-effort tevent to another host. The sender now counts delivery until the transport acknowledges it or the sender drops it.
- A receiving testing host now counts a best-effort tevent from another host while handling it. Previously it could report rest too soon and throw `System.Collections.Generic.KeyNotFoundException` when handling ended.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Hosting 0.25.3-alpha (was 0.25.2-alpha), Compze.Tessaging 0.63.1-alpha (was 0.63.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.25.0-alpha

- `TestingEndpointHost.AwaitEndpointsAtRestAsync(TimeSpan? timeout = null)` waits until no tessage is in flight in any of the host's endpoints, leaving them running. A test can check that something did not happen and then go on. The wait throws after 10 seconds by default.

## 0.24.11-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Hosting 0.25.2-alpha (was 0.25.1-alpha), Compze.Tessaging 0.63.0-alpha (was 0.62.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.24.10-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Hosting 0.25.1-alpha (was 0.25.0-alpha), Compze.Tessaging 0.62.0-alpha (was 0.61.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.24.9-alpha

- The testing host's shared endpoint registry times membership waits and hand-overs on the root container's clock.
- **Requires newer minor versions of other Compze packages:** Compze.Threading 0.30.0 (was 0.29.0). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Hosting 0.25.0-alpha (was 0.24.4-alpha), Compze.Tessaging 0.61.0-alpha (was 0.60.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.24.8-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Hosting 0.24.4-alpha (was 0.24.3-alpha), Compze.Tessaging 0.60.1-alpha (was 0.60.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.24.7-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Hosting 0.24.3-alpha (was 0.24.2-alpha), Compze.Tessaging 0.60.0-alpha (was 0.59.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.24.6-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Hosting 0.24.2-alpha (was 0.24.1-alpha), Compze.Tessaging 0.59.1-alpha (was 0.59.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.24.5-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Hosting 0.24.1-alpha (was 0.24.0-alpha), Compze.Tessaging 0.59.0-alpha (was 0.58.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.24.4-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Hosting 0.24.0-alpha (was 0.23.0-alpha), Compze.Tessaging 0.58.0-alpha (was 0.57.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.24.3-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Hosting 0.23.0-alpha (was 0.22.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.24.2-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Hosting 0.22.2-alpha (was 0.22.1-alpha), Compze.Tessaging 0.57.2-alpha (was 0.57.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.24.1-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Hosting 0.22.1-alpha (was 0.22.0-alpha), Compze.Tessaging 0.57.1-alpha (was 0.57.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.24.0-alpha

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
- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.25.0-alpha (was 0.24.0-alpha), Compze.Threading 0.29.0 (was 0.28.0), Compze.Underscore 0.8.0 (was 0.7.0). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Hosting 0.22.0-alpha (was 0.21.12-alpha), Compze.Tessaging 0.57.0-alpha (was 0.56.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.23.12-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Hosting 0.21.12-alpha (was 0.21.11-alpha), Compze.Tessaging 0.56.2-alpha (was 0.56.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.23.11-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Hosting 0.21.11-alpha (was 0.21.10-alpha), Compze.Tessaging 0.56.1-alpha (was 0.56.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.23.10-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Hosting 0.21.10-alpha (was 0.21.9-alpha), Compze.Tessaging 0.56.0-alpha (was 0.55.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.23.9-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Hosting 0.21.9-alpha (was 0.21.8-alpha), Compze.Tessaging 0.55.1-alpha (was 0.55.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.23.8-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Hosting 0.21.8-alpha (was 0.21.7-alpha), Compze.Tessaging 0.55.0-alpha (was 0.54.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.23.7-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Hosting 0.21.7-alpha (was 0.21.6-alpha), Compze.Tessaging 0.54.1-alpha (was 0.54.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.23.6-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Hosting 0.21.6-alpha (was 0.21.5-alpha), Compze.Tessaging 0.54.0-alpha (was 0.53.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.23.5-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Hosting 0.21.5-alpha (was 0.21.4-alpha), Compze.Tessaging 0.53.0-alpha (was 0.52.4-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.23.4-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Hosting 0.21.4-alpha (was 0.21.3-alpha), Compze.Tessaging 0.52.4-alpha (was 0.52.3-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.23.3-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Hosting 0.21.3-alpha (was 0.21.2-alpha), Compze.Tessaging 0.52.3-alpha (was 0.52.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.23.2-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Hosting 0.21.2-alpha (was 0.21.1-alpha), Compze.Tessaging 0.52.2-alpha (was 0.52.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.23.1-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Hosting 0.21.1-alpha (was 0.21.0-alpha), Compze.Tessaging 0.52.1-alpha (was 0.52.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.23.0-alpha

- Compze.Threading now releases independently of Compze.Threading.Interprocess. If you also use Interprocess, pair its 0.28.0-alpha release with Threading 0.28.0.
- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.24.0-alpha (was 0.23.0-alpha), Compze.Internals.SystemCE 0.36.0-internal (was 0.35.0-internal), Compze.Threading 0.28.0 (was 0.27.0-alpha), Compze.Underscore 0.7.0 (was 0.6.1-beta). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Hosting 0.21.0-alpha (was 0.20.1-alpha), Compze.Tessaging 0.52.0-alpha (was 0.51.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.22.1-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Hosting 0.20.1-alpha (was 0.20.0-alpha), Compze.Tessaging 0.51.1-alpha (was 0.51.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.22.0-alpha

- **An assertion that passes no longer builds anything of its failure message.** Those whose messages hold values built the
  message's closure on every call, also when the assertion passed; they now take Compze.Contracts 0.8.0's interpolated message,
  which is formatted only when the assertion fails. The exceptions and their messages are as before.
- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.23.0-alpha (was 0.22.0-alpha), Compze.Internals.SystemCE 0.35.0-internal (was 0.34.0-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Hosting 0.20.0-alpha (was 0.19.0-alpha), Compze.Tessaging 0.51.0-alpha (was 0.50.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.21.0-alpha

- **Built against the Threading family 0.27.0-alpha,** released from [mlidbom/Compze.Utilities](https://github.com/mlidbom/Compze.Utilities). Nothing a consumer of this package sees changed.
- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.22.0-alpha (was 0.21.0-alpha), Compze.Internals.SystemCE 0.34.0-internal (was 0.33.0-internal), Compze.Threading 0.27.0-alpha (was 0.26.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Hosting 0.19.0-alpha (was 0.18.8-alpha), Compze.Tessaging 0.50.0-alpha (was 0.49.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.20.9-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Hosting 0.18.8-alpha (was 0.18.7-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.20.8-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Hosting 0.18.7-alpha (was 0.18.6-alpha), Compze.Tessaging 0.49.0-alpha (was 0.48.5-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.20.7-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Hosting 0.18.6-alpha (was 0.18.5-alpha), Compze.Tessaging 0.48.5-alpha (was 0.48.4-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.20.6-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Hosting 0.18.5-alpha (was 0.18.4-alpha), Compze.Tessaging 0.48.4-alpha (was 0.48.3-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.20.5-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Hosting 0.18.4-alpha (was 0.18.3-alpha), Compze.Tessaging 0.48.3-alpha (was 0.48.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.20.4-alpha

- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.33.0-internal (was 0.32.0-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Hosting 0.18.3-alpha (was 0.18.2-alpha), Compze.Tessaging 0.48.2-alpha (was 0.48.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.20.3-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Hosting 0.18.2-alpha (was 0.18.1-alpha), Compze.Tessaging 0.48.1-alpha (was 0.48.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.20.2-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Hosting 0.18.1-alpha (was 0.18.0-alpha), Compze.Tessaging 0.48.0-alpha (was 0.47.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.20.1-alpha

- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.32.0-internal (was 0.30.0-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Hosting 0.18.0-alpha (was 0.17.0-alpha), Compze.Tessaging 0.47.0-alpha (was 0.46.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.20.0-alpha

- **Built against the Threading family 0.26.0-alpha,** released from [mlidbom/Compze.Utilities](https://github.com/mlidbom/Compze.Utilities). Nothing a consumer of this package sees changed.
- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.21.0-alpha (was 0.20.1-alpha), Compze.Internals.SystemCE 0.30.0-internal (was 0.29.0-internal), Compze.Threading 0.26.0-alpha (was 0.24.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Hosting 0.17.0-alpha (was 0.16.10-alpha), Compze.Tessaging 0.46.0-alpha (was 0.45.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.19.10-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Hosting 0.16.10-alpha (was 0.16.9-alpha), Compze.Tessaging 0.45.0-alpha (was 0.44.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.19.9-alpha

- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.29.0-internal (was 0.28.0-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Hosting 0.16.9-alpha (was 0.16.8-alpha), Compze.Tessaging 0.44.1-alpha (was 0.44.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.19.8-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Hosting 0.16.8-alpha (was 0.16.7-alpha), Compze.Tessaging 0.44.0-alpha (was 0.43.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.19.7-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Hosting 0.16.7-alpha (was 0.16.6-alpha), Compze.Tessaging 0.43.1-alpha (was 0.43.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.19.6-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Hosting 0.16.6-alpha (was 0.16.5-alpha), Compze.Tessaging 0.43.0-alpha (was 0.42.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.19.5-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Hosting 0.16.5-alpha (was 0.16.4-alpha), Compze.Tessaging 0.42.0-alpha (was 0.41.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.19.4-alpha

- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.20.0-alpha (was 0.19.1-alpha), Compze.Internals.SystemCE 0.28.0-internal (was 0.26.0-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Hosting 0.16.4-alpha (was 0.16.3-alpha), Compze.Tessaging 0.41.0-alpha (was 0.40.3-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.19.3-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Hosting 0.16.3-alpha (was 0.16.2-alpha), Compze.Tessaging 0.40.3-alpha (was 0.40.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.19.2-alpha

- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.26.0-internal (was 0.24.0-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Hosting 0.16.2-alpha (was 0.16.1-alpha), Compze.Tessaging 0.40.2-alpha (was 0.40.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.19.1-alpha

- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.24.0-internal (was 0.22.0-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Hosting 0.16.1-alpha (was 0.16.0-alpha), Compze.Tessaging 0.40.1-alpha (was 0.40.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.19.0-alpha

- **An endpoint that declares the folder of its tommand runner locks, with `ExactlyOnceEndpointBuilder.KeepTheTommandRunnerLocksIn`, keeps them there in a `TestingEndpointHost` too.** Endpoints that declare none keep them in `Compze/Tests/TommandRunners` under the temp folder, as before. Its lock files are now deleted as each lock is released, by Compze.Tessaging's process lock family.
- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.19.0-alpha (was 0.18.0-alpha), Compze.Internals.SystemCE 0.22.0-internal (was 0.21.1-internal), Compze.Threading 0.24.0-alpha (was 0.20.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Hosting 0.16.0-alpha (was 0.15.15-alpha), Compze.Tessaging 0.40.0-alpha (was 0.39.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.18.8-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Hosting 0.15.15-alpha (was 0.15.14-alpha), Compze.Tessaging 0.39.0-alpha (was 0.38.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.18.7-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Hosting 0.15.14-alpha (was 0.15.13-alpha), Compze.Tessaging 0.38.0-alpha (was 0.37.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.18.6-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Hosting 0.15.13-alpha (was 0.15.12-alpha), Compze.Tessaging 0.37.1-alpha (was 0.37.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.18.5-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Hosting 0.15.12-alpha (was 0.15.11-alpha), Compze.Tessaging 0.37.0-alpha (was 0.36.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.18.4-alpha

- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.18.0-alpha (was 0.17.1-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Hosting 0.15.11-alpha (was 0.15.10-alpha), Compze.Tessaging 0.36.0-alpha (was 0.35.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.18.3-alpha

- **Fixed: a `TestingEndpointHost` keeps the tommand runner locks of every endpoint it hosts in `Compze/Tests/TommandRunners` under the temp folder, whatever environment the endpoint is registered in and however its database is bound.** Before, it set that folder only as it bound an endpoint's database, through `configureDomainDatabase`. An endpoint whose own environment bound its database, without the host's, took its locks in `Compze/TommandRunners` in the local application data folder of the account running the tests: the folder the account's production endpoints use, whose lock every such test process on the machine then waited for.
- **A host created without `configureDomainDatabase` accepts an exactly-once endpoint whose environment binds its database.** Before, it refused every exactly-once endpoint, even one whose environment, a decorator of the host's, bound the database itself. An endpoint that nothing binds a database of still fails as it is registered, now with the endpoint's own message: "The endpoint declares no domain database", rather than one naming `configureDomainDatabase`.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Hosting 0.15.10-alpha (was 0.15.9-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.18.2-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Hosting 0.15.9-alpha (was 0.15.8-alpha), Compze.Tessaging 0.35.0-alpha (was 0.34.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.18.1-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Hosting 0.15.8-alpha (was 0.15.7-alpha), Compze.Tessaging 0.34.1-alpha (was 0.34.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.18.0-alpha

- **Breaking: `UseInboxTimeSource` and `UseFailureMarkTimeSource` are gone.** Register the endpoint's clock in its container instead, such as Microsoft's `FakeTimeProvider` from Microsoft.Extensions.TimeProvider.Testing: `endpoint.Registrar.Register(Singleton.For<TimeProvider>().Instance(clock))`. It governs everything they did, and the delays between tries too.
- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.17.0-alpha (was 0.16.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Hosting 0.15.7-alpha (was 0.15.6-alpha), Compze.Tessaging 0.34.0-alpha (was 0.33.5-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.17.7-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Hosting 0.15.6-alpha (was 0.15.5-alpha), Compze.Tessaging 0.33.5-alpha (was 0.33.4-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.17.6-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Hosting 0.15.5-alpha (was 0.15.4-alpha), Compze.Tessaging 0.33.4-alpha (was 0.33.3-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.17.5-alpha

- **A test process leaves no files of its testing hosts in the temp folder once it exits: each `TestingEndpointHost`'s endpoint registry is kept in a directory of the test process's own, `Compze/Tests/<process id>` under the temp folder, which the process deletes as it exits.** Before, a host whose disposal never ran, as when its test failed first, left its registry in `Compze/Tests/TestingHostEndpointRegistries` for good. The tommand runner locks stay in `Compze/Tests/TommandRunners`, shared by every test process, so that the next test process takes over an endpoint whose test process was killed while it ran. A file still open as the process exits, such as one of a host that was never disposed, can't be deleted on Windows: the process deletes the rest, and names what it left on standard error, which VSTest keeps in the run's TRX file. A process that is killed, or crashes, leaves its directory behind. A process the test process starts inherits the directory through the environment variable `COMPZE_TEST_PROCESS_DIRECTORY`, keeps its testing hosts' files there, and leaves deleting it to the test process. Once no test process of an earlier version runs on the machine, delete `Compze/Tests/TestingHostEndpointRegistries` under the temp folder: nothing uses it any more.

## 0.17.4-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Hosting 0.15.4-alpha (was 0.15.3-alpha), Compze.Tessaging 0.33.3-alpha (was 0.33.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.17.3-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Hosting 0.15.3-alpha (was 0.15.2-alpha), Compze.Tessaging 0.33.2-alpha (was 0.33.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.17.2-alpha

- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.21.0-internal (was 0.20.1-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Hosting 0.15.2-alpha (was 0.15.1-alpha), Compze.Tessaging 0.33.1-alpha (was 0.33.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.17.1-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Hosting 0.15.1-alpha (was 0.15.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.17.0-alpha

- **`TestingEndpointHost.AwaitFatalStopOfAsync(endpoint)` awaits the stop on a fatal failure that a test expects of an endpoint,** and returns what the endpoint's `Stopped` task faulted with. Disposing the host then doesn't throw it: it throws only the fatal stops no test awaited, so that a test still fails when one of its endpoints stops in a way it didn't expect. Only a stop the endpoint's own fatal failure started counts: for one that disposal or a call of `StopAsync` started, it throws an `InvalidOperationException` once the endpoint has stopped. When the endpoint hasn't stopped within its timeout, 30 seconds unless given, it throws a `TimeoutException`. See the README.
- **Disposing a `TestingEndpointHost` no longer throws again what an endpoint's own `StopAsync` threw,** as Compze.Hosting's host no longer does.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Hosting 0.15.0-alpha (was 0.14.4-alpha), Compze.Tessaging 0.33.0-alpha (was 0.32.4-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.16.0-alpha

- **`TestingEndpointHost.AwaitHandlingFailureOfAsync<TTessage>()` awaits the failure a test expects of a tessage's handling,** and returns it as a `HandlingFailure`: the endpoint that marked the tessage failed, and the `Exception` its handling failed with. Disposing the host then doesn't rethrow it: it rethrows only the failures nothing awaited. An interface matches each tessage type that implements it, and an exactly-once tevent matches by its own type, whichever publisher wrapper it travels in. With no such failure within its timeout, 30 seconds unless given, it throws a `TimeoutException` that lists the failures nothing awaited and the tessages still being tried again. See the README.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Hosting 0.14.4-alpha (was 0.14.3-alpha), Compze.Tessaging 0.32.4-alpha (was 0.32.3-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.15.0-alpha

- **`TestingEndpointHost.EnvironmentWithoutItsEndpointRegistry` lets an endpoint discover as its production composition has it discover.** It gives the endpoint everything `Environment` does but a place in the host's private registry: the host's tracking of tessages in flight, the transport and the domain database. Decorate it with the endpoint's own discovery, such as `DiscoverEndpointsThrough` another application's registry, and register the endpoint in the decorator. See the README.
- **`AwaitEndpointsHaveMetEachOtherAsync` awaits only the endpoints in the host's registry:** those registered in `Environment`, or in a decorator of it. An endpoint in `EnvironmentWithoutItsEndpointRegistry` is left out, neither awaited nor waited for.

## 0.14.0-alpha

- **`IEndpointThatFailsItsConnections` stands in for an endpoint whose connections fail,** so that a test can specify what its client does then, knowing nothing of how the transports name their pipes nor of their protocol. It listens on a named pipe (`ListeningOnANamedPipe`) or over TCP (`ListeningOverTcp`), as an endpoint of that transport does, and fails each connection a client opens to it in the way a `ConnectionFailure` says. The first way is `ConnectionFailure.BreakEachConnection`. An optional `asEachClientConnects` runs as each client connects, before its connection fails. See the README.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Hosting 0.14.3-alpha (was 0.14.2-alpha), Compze.Tessaging 0.32.3-alpha (was 0.32.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.13.2-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Hosting 0.14.2-alpha (was 0.14.1-alpha), Compze.Tessaging 0.32.2-alpha (was 0.32.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.13.1-alpha

- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.16.0-alpha (was 0.15.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Hosting 0.14.1-alpha (was 0.14.0-alpha), Compze.Tessaging 0.32.1-alpha (was 0.32.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.13.0-alpha

- **Built against the Threading family 0.20.0-alpha,** now released from [mlidbom/Compze.Utilities](https://github.com/mlidbom/Compze.Utilities), and with it Compze.Contracts 0.7.3, Compze.Unit 0.6.1-beta and Compze.Underscore 0.6.1-beta. Nothing a consumer of this package sees changed.
- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.15.0-alpha (was 0.14.1-alpha), Compze.Internals.SystemCE 0.20.0-internal (was 0.19.1-internal), Compze.Threading 0.20.0-alpha (was 0.17.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Hosting 0.14.0-alpha (was 0.13.0-alpha), Compze.Tessaging 0.32.0-alpha (was 0.31.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.12.14-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Hosting 0.13.0-alpha (was 0.12.3-alpha), Compze.Tessaging 0.31.0-alpha (was 0.30.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.12.13-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Hosting 0.12.3-alpha (was 0.12.2-alpha), Compze.Tessaging 0.30.0-alpha (was 0.29.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.12.12-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Hosting 0.12.2-alpha (was 0.12.1-alpha), Compze.Tessaging 0.29.0-alpha (was 0.28.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.12.11-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Hosting 0.12.1-alpha (was 0.12.0-alpha), Compze.Tessaging 0.28.0-alpha (was 0.27.5-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.12.10-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Hosting 0.12.0-alpha (was 0.11.4-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.12.9-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Hosting 0.11.4-alpha (was 0.11.3-alpha), Compze.Tessaging 0.27.5-alpha (was 0.27.4-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.12.8-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Hosting 0.11.3-alpha (was 0.11.2-alpha), Compze.Tessaging 0.27.4-alpha (was 0.27.3-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.12.7-alpha

- **Awaits through `caf()` from Compze.Threading,** where it moved from Compze.Internals.SystemCE. Code of yours that calls `caf()` needs `using Compze.Threading.Tasks;` once this upgrade brings the new Compze.Internals.SystemCE. Nothing else changed.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.19.0-internal (was 0.18.3-internal), Compze.Threading 0.17.0-alpha (was 0.16.3-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Hosting 0.11.2-alpha (was 0.11.1-alpha), Compze.Tessaging 0.27.3-alpha (was 0.27.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.12.6-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Hosting 0.11.1-alpha (was 0.11.0-alpha), Compze.Tessaging 0.27.2-alpha (was 0.27.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.12.5-alpha

- **`TestingEndpointHost` opens its registry with Compze.Hosting's `InterprocessEndpointRegistry.OpenOrCreate`,** which was `OpenOrCreateSessionLocal`, in a directory of its own, as before.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Hosting 0.11.0-alpha (was 0.10.9-alpha), Compze.Tessaging 0.27.1-alpha (was 0.27.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.12.4-alpha

- **Documentation: a test's transport is named pipes or TCP,** since Compze no longer supports Compze.Tessaging.Transport.AspNetCore. Nothing else changes.
- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.14.0-alpha (was 0.13.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Hosting 0.10.9-alpha (was 0.10.8-alpha), Compze.Tessaging 0.27.0-alpha (was 0.26.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.12.3-alpha

- **The README names Compze.Sql.PostgreSql.Testing** for `PgSqlTestDatabases()`, which moved there from Compze.DbPool.PostgreSql.

## 0.12.2-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Hosting 0.10.8-alpha (was 0.10.7-alpha), Compze.Tessaging 0.26.2-alpha (was 0.26.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.12.1-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Hosting 0.10.7-alpha (was 0.10.6-alpha), Compze.Tessaging 0.26.1-alpha (was 0.26.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.12.0-alpha

- `UseInboxTimeSource` controls the endpoint clock for scheduled publications and failure marks. Moving a `ManualUtcTimeSource` makes due work eligible synchronously.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Hosting 0.10.6-alpha (was 0.10.5-alpha), Compze.Tessaging 0.26.0-alpha (was 0.25.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.11.14-alpha

- Each `TestingEndpointHost` now uses its own registry mutex. Concurrent test hosts with separate registry files can announce and retract endpoint addresses independently.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Hosting 0.10.5-alpha (was 0.10.4-alpha), Compze.Tessaging 0.25.2-alpha (was 0.25.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.11.13-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Hosting 0.10.4-alpha (was 0.10.3-alpha), Compze.Tessaging 0.25.1-alpha (was 0.25.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.11.12-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Hosting 0.10.3-alpha (was 0.10.2-alpha), Compze.Tessaging 0.25.0-alpha (was 0.24.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.11.11-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Hosting 0.10.2-alpha (was 0.10.1-alpha), Compze.Tessaging 0.24.0-alpha (was 0.23.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.11.10-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Hosting 0.10.1-alpha (was 0.10.0-alpha), Compze.Tessaging 0.23.0-alpha (was 0.22.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.11.9-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Hosting 0.10.0-alpha (was 0.9.3-alpha), Compze.Tessaging 0.22.0-alpha (was 0.21.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.11.8-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Hosting 0.9.3-alpha (was 0.9.2-alpha), Compze.Tessaging 0.21.2-alpha (was 0.21.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.11.7-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Hosting 0.9.2-alpha (was 0.9.1-alpha), Compze.Tessaging 0.21.1-alpha (was 0.21.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.11.6-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Hosting 0.9.1-alpha (was 0.9.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.11.5-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Hosting 0.9.0-alpha (was 0.8.3-alpha), Compze.Tessaging 0.21.0-alpha (was 0.20.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.11.4-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Hosting 0.8.3-alpha (was 0.8.2-alpha), Compze.Tessaging 0.20.2-alpha (was 0.20.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.11.3-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Hosting 0.8.2-alpha (was 0.8.1-alpha), Compze.Tessaging 0.20.1-alpha (was 0.20.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.11.2-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Hosting 0.8.1-alpha (was 0.8.0-alpha), Compze.Tessaging 0.20.0-alpha (was 0.19.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.11.1-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Hosting 0.8.0-alpha (was 0.7.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.11.0-alpha

- **Breaking:** `TestingEndpointHost.AwaitEndpointsHaveMetEachOtherAsync` accepts an optional cancellation token. Use the new `Endpoint.SimulateDowntimeAsync()` extension to stop a peer listening while it remains advertised.
- `UseFailureMarkTimeSource` controls an endpoint's clock for failure marks. `LimitAdministrationTeventQueuesTo` sets the capacity of its administration tevent queues so tests can exercise a drop.
- The testing host follows the endpoint host's disposal decision. A timed-out stop keeps the testing root and
  endpoint registry alive until the endpoint finishes and disposal is retried.
- **Breaking change.** Pass a configured builder or caller-owned root, the transport, and an optional exactly-once database binding to `TestingEndpointHost.Create`. Use `DatabaseByEndpointId` to reopen each endpoint's database by its durable id across restarts. A pure client uses `TypermediaClient.Build` and `ConnectAsync`. The package no longer installs every SQL driver and DI adapter.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.18.0-internal (was 0.17.0-internal), Compze.Threading 0.16.0-alpha (was 0.15.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Hosting 0.7.0-alpha (not required directly before), Compze.Tessaging 0.19.0-alpha (was 0.18.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.10.1-alpha

- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.7.0-alpha (was 0.6.0-alpha), Compze.Tessaging.Transport.AspNetCore 0.6.0-alpha (was 0.5.4-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.18.0-alpha (was 0.17.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.10.0-alpha

- **The SQLite test combinations declare their domain database alone,** which now brings its type-id interner and
  auxiliary databases itself: see Compze.Sql.Sqlite's changelog. What a test container holds is unchanged.
- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.6.0-alpha (was 0.5.2-alpha), Compze.DependencyInjection 0.13.0-alpha (was 0.12.0-alpha), Compze.DocumentDb.Sqlite 0.5.0-alpha (was 0.4.0-alpha), Compze.Hosting.Testing 0.5.0-alpha (was 0.4.4-alpha), Compze.Sql.Sqlite 0.10.0-alpha (was 0.9.0-alpha), Compze.Tessaging.Sqlite 0.9.0-alpha (was 0.8.0-alpha), Compze.Teventive.TeventStore.Abstractions 0.10.0-alpha (was 0.9.0-alpha), Compze.Teventive.TeventStore.MicrosoftSql 0.8.0-alpha (was 0.7.0-alpha), Compze.Teventive.TeventStore.MySql 0.8.0-alpha (was 0.7.0-alpha), Compze.Teventive.TeventStore.PostgreSql 0.8.0-alpha (was 0.7.0-alpha), Compze.Teventive.TeventStore.Sqlite 0.7.0-alpha (was 0.6.0-alpha), Compze.TypeIdentifiers.Interning.Sqlite 0.6.0-alpha (was 0.5.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.17.0-alpha (was 0.16.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.9.0-alpha

- **`TypermediaTestClient.Navigator` is an `IRemotableTypermediaNavigator`,** the name Compze.Tessaging now gives what was `IRemoteTypermediaNavigator`.
- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.12.0-alpha (was 0.11.1-alpha), Compze.DocumentDb.MicrosoftSql 0.4.0-alpha (was 0.3.3-alpha), Compze.DocumentDb.Sqlite 0.4.0-alpha (was 0.3.3-alpha), Compze.Internals.SystemCE 0.17.0-internal (was 0.16.0-internal), Compze.Sql.MicrosoftSql 0.9.0-alpha (was 0.8.3-alpha), Compze.Sql.Sqlite 0.9.0-alpha (was 0.8.3-alpha), Compze.Tessaging.MicrosoftSql 0.7.0-alpha (was 0.6.2-alpha), Compze.Tessaging.MySql 0.7.0-alpha (was 0.6.2-alpha), Compze.Tessaging.PostgreSql 0.7.0-alpha (was 0.6.2-alpha), Compze.Tessaging.Sqlite 0.8.0-alpha (was 0.7.2-alpha), Compze.Teventive.TeventStore.Abstractions 0.9.0-alpha (was 0.8.0-alpha), Compze.Teventive.TeventStore.MicrosoftSql 0.7.0-alpha (was 0.6.3-alpha), Compze.Teventive.TeventStore.MySql 0.7.0-alpha (was 0.6.3-alpha), Compze.Teventive.TeventStore.PostgreSql 0.7.0-alpha (was 0.6.3-alpha), Compze.Teventive.TeventStore.Sqlite 0.6.0-alpha (was 0.5.3-alpha), Compze.Threading 0.15.0-alpha (was 0.14.1-alpha), Compze.TypeIdentifiers.Interning.Sqlite 0.5.0-alpha (was 0.4.3-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.16.0-alpha (was 0.15.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.4-alpha

- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.16.0-internal (was 0.15.0-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.15.2-alpha (was 0.15.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.3-alpha

- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.15.0-internal (was 0.14.0-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.15.1-alpha (was 0.15.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.2-alpha

- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.11.0-alpha (was 0.10.0-alpha), Compze.Internals.SystemCE 0.14.0-internal (was 0.13.0-internal), Compze.Tessaging.MicrosoftSql 0.6.0-alpha (was 0.5.0-alpha), Compze.Tessaging.MySql 0.6.0-alpha (was 0.5.0-alpha), Compze.Tessaging.PostgreSql 0.6.0-alpha (was 0.5.0-alpha), Compze.Tessaging.Sqlite 0.7.0-alpha (was 0.6.0-alpha), Compze.Tessaging.Transport.AspNetCore 0.5.0-alpha (was 0.4.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.15.0-alpha (was 0.14.0-alpha or newer). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.1-alpha

- **Disposing the host reports a handler's failure that comes while an endpoint stops.** A stopping exactly-once endpoint lets a try of a tessage's handling that is still running end before it stops, and when that try marked the tessage failed, the host's disposal didn't report the failure: it had collected the failures before stopping its endpoints. A test then passed although a handler failed, such as one whose handler failed while the host was disposed with `DisposeWithoutWaitingForEndpointsToBeAtRestAsync`, or on a tessage that an endpoint recovered from its inbox at its start, which the host doesn't wait for. The host now collects the failures once its endpoints have stopped, and its disposal throws them with the others.

## 0.8.0-alpha

- **Requires the type-id interners that take their connections from a pool of their own,** Compze.TypeIdentifiers.Interning.MicrosoftSql, .MySql and .PostgreSql, so that a testing host's endpoints on those databases don't deadlock a full pool as they store a type new to the database. See their changelogs.
- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.5.0-alpha (was 0.4.1-alpha), Compze.DocumentDb.MySql 0.4.0-alpha (was 0.3.0-alpha), Compze.DocumentDb.PostgreSql 0.4.0-alpha (was 0.3.1-alpha), Compze.Internals.SystemCE 0.13.0-internal (was 0.10.0-internal), Compze.Internals.Testing 0.4.0-alpha (was 0.3.1-alpha), Compze.Sql.MicrosoftSql 0.8.0-alpha (was 0.6.0-alpha), Compze.Sql.MySql 0.9.0-alpha (was 0.7.0-alpha), Compze.Sql.PostgreSql 0.8.0-alpha (was 0.6.0-alpha), Compze.Sql.Sqlite 0.8.0-alpha (was 0.6.0-alpha), Compze.Tessaging 0.14.0-alpha (was 0.11.0-alpha), Compze.Tessaging.MicrosoftSql 0.5.0-alpha (was 0.4.1-alpha), Compze.Tessaging.MySql 0.5.0-alpha (was 0.4.1-alpha), Compze.Tessaging.PostgreSql 0.5.0-alpha (was 0.4.1-alpha), Compze.Tessaging.Sqlite 0.6.0-alpha (was 0.4.1-alpha), Compze.Teventive.TeventStore.Abstractions 0.8.0-alpha (was 0.7.0-alpha), Compze.Teventive.TeventStore.MicrosoftSql 0.6.0-alpha (was 0.4.0-alpha), Compze.Teventive.TeventStore.MySql 0.6.0-alpha (was 0.4.0-alpha), Compze.Teventive.TeventStore.PostgreSql 0.6.0-alpha (was 0.4.1-alpha), Compze.Teventive.TeventStore.Sqlite 0.5.0-alpha (was 0.4.0-alpha), Compze.Threading 0.14.0-alpha (was 0.13.0-alpha), Compze.TypeIdentifiers.Interning.MicrosoftSql 0.4.0-alpha (was 0.3.0-alpha), Compze.TypeIdentifiers.Interning.MySql 0.4.0-alpha (was 0.3.0-alpha), Compze.TypeIdentifiers.Interning.PostgreSql 0.4.0-alpha (was 0.3.1-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.7.0-alpha

- **Breaking: renamed for Microsoft.VisualStudio.Threading.Analyzers' VSTHRD200,** which asks a method that returns a task to end in Async: `TypermediaTestClient.ConnectTo` is `ConnectToAsync`, `AlsoConnectTo` is `AlsoConnectToAsync`, and `TestingEndpointHost.DisposeAsyncWithoutWaitingForEndpointsToBeAtRest` is `DisposeWithoutWaitingForEndpointsToBeAtRestAsync`.
- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.10.0-alpha (was 0.9.0-alpha), Compze.Internals.SystemCE 0.10.0-internal (was 0.8.0-internal), Compze.Sql.MicrosoftSql 0.6.0-alpha (was 0.5.0-alpha), Compze.Sql.MySql 0.7.0-alpha (was 0.5.0-alpha), Compze.Sql.PostgreSql 0.6.0-alpha (was 0.5.0-alpha), Compze.Sql.Sqlite 0.6.0-alpha (was 0.5.0-alpha), Compze.Tessaging 0.11.0-alpha (was 0.9.0-alpha), Compze.Teventive.TeventStore.Abstractions 0.7.0-alpha (was 0.6.0-alpha), Compze.Teventive.TeventStore.MicrosoftSql 0.4.0-alpha (was 0.3.0-alpha), Compze.Teventive.TeventStore.MySql 0.4.0-alpha (was 0.3.0-alpha), Compze.Teventive.TeventStore.PostgreSql 0.4.1-alpha (was 0.3.0-alpha), Compze.Teventive.TeventStore.Sqlite 0.4.0-alpha (was 0.3.0-alpha), Compze.Threading 0.13.0-alpha (was 0.12.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.6.0-alpha

- **Targets .NET 11 (`net11.0`) instead of .NET 10, and is compiled with runtime async:** the runtime, instead of state machines the compiler generates, suspends and resumes its async methods, so live stack traces show the real call chain. An application that uses this version must target .NET 11.
- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.4.0-alpha (was 0.3.0-alpha), Compze.DependencyInjection 0.9.0-alpha (was 0.8.0-alpha), Compze.DocumentDb.MicrosoftSql 0.3.0-alpha (was 0.2.1-alpha), Compze.DocumentDb.MySql 0.3.0-alpha (was 0.2.1-alpha), Compze.DocumentDb.PostgreSql 0.3.0-alpha (was 0.2.1-alpha), Compze.DocumentDb.Sqlite 0.3.0-alpha (was 0.2.1-alpha), Compze.Hosting.Testing 0.4.0-alpha (was 0.3.0-alpha), Compze.Internals.SystemCE 0.8.0-internal (was 0.7.0-internal), Compze.Internals.Testing 0.3.0-alpha (was 0.2.0-alpha), Compze.Sql.MicrosoftSql 0.5.0-alpha (was 0.4.0-alpha), Compze.Sql.MySql 0.5.0-alpha (was 0.4.0-alpha), Compze.Sql.PostgreSql 0.5.0-alpha (was 0.4.0-alpha), Compze.Sql.Sqlite 0.5.0-alpha (was 0.4.0-alpha), Compze.Tessaging 0.9.0-alpha (was 0.6.4-alpha), Compze.Tessaging.MicrosoftSql 0.4.0-alpha (was 0.3.0-alpha), Compze.Tessaging.MySql 0.4.0-alpha (was 0.3.0-alpha), Compze.Tessaging.PostgreSql 0.4.0-alpha (was 0.3.1-alpha), Compze.Tessaging.Sqlite 0.4.0-alpha (was 0.3.0-alpha), Compze.Tessaging.Transport.AspNetCore 0.4.0-alpha (was 0.3.0-alpha), Compze.Teventive.TeventStore.Abstractions 0.6.0-alpha (was 0.5.0-alpha), Compze.Teventive.TeventStore.MicrosoftSql 0.3.0-alpha (was 0.2.1-alpha), Compze.Teventive.TeventStore.MySql 0.3.0-alpha (was 0.2.1-alpha), Compze.Teventive.TeventStore.PostgreSql 0.3.0-alpha (was 0.2.1-alpha), Compze.Teventive.TeventStore.Sqlite 0.3.0-alpha (was 0.2.1-alpha), Compze.Threading 0.12.0-alpha (was 0.11.0-alpha), Compze.TypeIdentifiers.Interning.MicrosoftSql 0.3.0-alpha (was 0.2.1-alpha), Compze.TypeIdentifiers.Interning.MySql 0.3.0-alpha (was 0.2.1-alpha), Compze.TypeIdentifiers.Interning.PostgreSql 0.3.0-alpha (was 0.2.1-alpha), Compze.TypeIdentifiers.Interning.Sqlite 0.4.0-alpha (was 0.3.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.5.1-alpha

- **Disposing the host waits for its endpoints to be at rest without holding a thread.** The wait blocked the disposing thread, so a test that disposed the host while it held an observer at a gate had to dispose on a thread of its own. Requires Compze.Tessaging 0.6.4-alpha, whose at-rest wait it calls.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.7.0-internal (was 0.4.0-internal), Compze.Internals.Testing 0.2.0-alpha (was 0.1.1-alpha), Compze.Tessaging 0.6.4-alpha (was 0.5.0-alpha), Compze.Threading 0.11.0-alpha (was 0.9.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.5.0-alpha

- **Registration is by endpoint-declaration**: `RegisterEndpoint(declaration)` builds an `ExactlyOnceEndpointDeclaration` / `BestEffortEndpointDeclaration` (`Compze.Tessaging`) in the host's environment — the current test's concerns as an `IEndpointEnvironment`: the host's one tessages-in-flight tracker, the current test's transport protocol, the pooled test database keyed by the endpoint's id (exactly-once tier), and participation in the host's real interprocess endpoint registry. The host's `Environment` is public, so a test needing the shared environment plus something extra wraps it in a decorating environment and registers with `RegisterEndpoint(declaration, environment)` — which is also how several endpoints join one shared domain database. The callback registrations (`RegisterExactlyOnceEndpoint`, `RegisterExactlyOnceEndpointInDomainDatabase`, `RegisterBestEffortEndpoint`) are deleted.
- `AwaitEndpointsHaveMetEachOtherAsync()`: awaits every endpoint of the host remembering every other as a peer — mutual first contact. Starting the host completes when every endpoint has started; whether they have *discovered each other* is topology convergence, completing at signal latency after the start. A specification whose very next act rides that discovery — an exactly-once tevent whose fan-out membership is the remembered subscribers (first contact is the boundary), an assertion over peer memory, an ambiguity pin needing every advertising handler visible — awaits this after starting instead of racing the reconciliation; a production composition awaits what it needs through the production surfaces instead (readiness, `RequirePeers`, waiting sends).
- The host's at-rest wait covers tevent observation: the engines' observation dispatch (off-thread since the observation redesign) reports its queued work to the host's tessages-in-flight tracker, so disposal completes only after every queued observation has dispatched — a test cannot pass with observation work in flight — and a throwing observer's failure, reported to the background-exception reporter, is rethrown at disposal like any other background failure. Pinned in `Tevent_observation_at_host_disposal_tests`.
- **The testing host is per-tier, concrete wiring**: `TestingEndpointHost` (moved here from `Compze.Hosting.Testing` — its environment binds the pooled test database, which requires knowing the tiers) hands each registered endpoint its test concerns at build — every test runs the production announce/discover pipeline. On dispose the host waits until no tessages are in flight and rethrows background exceptions no assertion observed. The `ITestingEndpointHostFeature` seam and both features (`ExactlyOnceTessagingTestingEndpointHostFeature`, `DistributedTypermediaTestingEndpointHostFeature`) died with the endpoint feature machinery.
- `TypermediaTestClient` rides the pure client (`TypermediaClient` in `Compze.Tessaging`), declaring the current test's transport-client strategy (`CurrentTestsEndpointTransportClient()`) and serializers into it, and connects to an endpoint's one `Address`.
- The visibility sweep reaches this package: non-public machinery moves below `_internal`/`_private` namespace sections — the markers that replaced the old `Internal`/`Private` spelling — and types and members are narrowed to the least visibility that compiles.

## 0.4.0-alpha

- `ExactlyOnceTessagingTestingEndpointHostFeature` has every endpoint `ParticipateIn` the host's real interprocess endpoint registry (`ITestingEndpointHost.EndpointRegistry`) instead of discovering through a test-only registry listing the host's addresses — every test now runs the production announce/discover pipeline.

## 0.3.0-alpha

- Internal refactoring; updated for the restructured Compze package layout.

## 0.2.0-alpha.1

Refactoring.

## 0.1.0-alpha.3

- Initial pre-release
