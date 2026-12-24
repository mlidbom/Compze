# Changelog

All notable changes to Compze.Hosting.Testing will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/).

## 0.116.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.115.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.114.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.113.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.112.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.111.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.110.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.109.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.108.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.107.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.106.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.105.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.104.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.103.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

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

- No changes of its own: every release publishes all of Compze's packages.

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

- No changes of its own: every release publishes all of Compze's packages.

## 0.89.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.88.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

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

- **Breaking.** `DummyConfigurationParameterProvider()` is gone, with `IConfigurationParameterProvider`. The package no longer
  depends on Compze.Abstractions.

## 0.72.0-alpha

- Requires Compze.DependencyInjection 0.69.2-alpha, up from 0.69.1-alpha, so a synchronous scope can finish
  after its container closes.

## 0.71.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.70.1-alpha

- No changes of its own: every release publishes all of Compze's packages.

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

## 0.6.2-alpha

- **The README no longer names `SqliteTestDatabases()` and `SqliteMemoryTestDatabases()`:** Compze dropped SQLite, and Compze.Sql.Sqlite.Testing is discontinued.
- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.9.1-alpha (was 0.8.1-alpha), Compze.DependencyInjection 0.14.1-alpha (was 0.13.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.6.1-alpha

- **The README names Compze.Sql.PostgreSql.Testing** for `PgSqlTestDatabases()`, which moved there from Compze.DbPool.PostgreSql.

## 0.6.0-alpha

- **Breaking change.** Tests choose database pools through their provider's registration on an ordinary container builder. The matrix enums, current-test selectors, builder factory and `TestingComponentRegistrar` have left this package. The package retains `CloneAndBuild` and `DummyConfigurationParameterProvider` and restores no concrete SQL, DI, serializer or transport provider.
- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.8.0-alpha (was 0.6.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.5.0-alpha

- **`Serializer.SystemTextJson` runs tests on Compze's System.Text.Json serializer,** from the new Compze.Serialization.SystemTextJson, in a combination such as `SqliteMemory:Microsoft:SystemTextJson:AspNetCore`, and a `[PCTSerializer]` test runs on it beside Newtonsoft.
- **The current test's serializers include the serializer of taggregate snapshots,** and registering them again in the same container does nothing: so a container whose test database pool registered them can also hold a component that registers them itself, such as a memory image state store's.
- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.6.0-alpha (was 0.5.2-alpha), Compze.DependencyInjection 0.13.0-alpha (was 0.12.0-alpha), Compze.Serialization.Newtonsoft 0.8.0-alpha (was 0.7.0-alpha), Compze.Tessaging 0.17.0-alpha (was 0.16.0-alpha), Compze.TypeIdentifiers 0.4.0-alpha (was 0.3.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Sqlite 0.10.0-alpha (was 0.9.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.4.4-alpha

- **Requires newer minor versions of other Compze packages:** Compze.DbPool 0.5.0-alpha (was 0.4.0-alpha), Compze.DbPool.Sqlite 0.5.0-alpha (was 0.4.0-alpha), Compze.DependencyInjection 0.12.0-alpha (was 0.11.1-alpha), Compze.DependencyInjection.DryIoc 0.7.0-alpha (was 0.6.0-alpha), Compze.DependencyInjection.LightInject 0.7.0-alpha (was 0.6.0-alpha), Compze.Hosting 0.6.0-alpha (was 0.5.2-alpha), Compze.Internals.SystemCE 0.17.0-internal (was 0.16.0-internal), Compze.Serialization.Newtonsoft 0.7.0-alpha (was 0.6.4-alpha), Compze.Tessaging 0.16.0-alpha (was 0.15.2-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.MicrosoftSql 0.9.0-alpha (was 0.8.3-alpha), Compze.Sql.MySql 0.9.4-alpha (was 0.9.3-alpha), Compze.Sql.PostgreSql 0.8.4-alpha (was 0.8.3-alpha), Compze.Sql.Sqlite 0.9.0-alpha (was 0.8.3-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.4.3-alpha

- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.16.0-internal (was 0.15.0-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.MicrosoftSql 0.8.3-alpha (was 0.8.2-alpha), Compze.Sql.MySql 0.9.3-alpha (was 0.9.2-alpha), Compze.Sql.PostgreSql 0.8.3-alpha (was 0.8.2-alpha), Compze.Sql.Sqlite 0.8.3-alpha (was 0.8.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.4.2-alpha

- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.15.0-internal (was 0.14.0-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.MicrosoftSql 0.8.2-alpha (was 0.8.1-alpha), Compze.Sql.MySql 0.9.2-alpha (was 0.9.1-alpha), Compze.Sql.PostgreSql 0.8.2-alpha (was 0.8.1-alpha), Compze.Sql.Sqlite 0.8.2-alpha (was 0.8.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.4.1-alpha

- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.5.0-alpha (was 0.4.0-alpha), Compze.DbPool 0.4.0-alpha (was 0.3.0-alpha), Compze.DbPool.MicrosoftSql 0.4.1-alpha (was 0.3.0-alpha), Compze.DbPool.MySql 0.5.1-alpha (was 0.3.0-alpha), Compze.DbPool.PostgreSql 0.4.1-alpha (was 0.3.0-alpha), Compze.DbPool.Sqlite 0.4.0-alpha (was 0.3.0-alpha), Compze.DependencyInjection 0.11.0-alpha (was 0.9.0-alpha), Compze.Hosting 0.5.1-alpha (was 0.4.0-alpha), Compze.Internals.SystemCE 0.14.0-internal (was 0.8.0-internal), Compze.Internals.Testing 0.4.0-alpha (was 0.3.0-alpha), Compze.Serialization.Newtonsoft 0.6.2-alpha (was 0.5.0-alpha), Compze.Tessaging 0.15.0-alpha (was 0.9.0-alpha), Compze.Tessaging.Transport.AspNetCore 0.5.0-alpha (was 0.4.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.MicrosoftSql 0.8.1-alpha (was 0.5.0-alpha or newer), Compze.Sql.MySql 0.9.1-alpha (was 0.5.0-alpha or newer), Compze.Sql.PostgreSql 0.8.1-alpha (was 0.5.0-alpha or newer), Compze.Sql.Sqlite 0.8.1-alpha (was 0.5.0-alpha or newer). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.4.0-alpha

- **Targets .NET 11 (`net11.0`) instead of .NET 10, and is compiled with runtime async:** the runtime, instead of state machines the compiler generates, suspends and resumes its async methods, so live stack traces show the real call chain. An application that uses this version must target .NET 11.
- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.4.0-alpha (was 0.3.0-alpha), Compze.DbPool 0.3.0-alpha (was 0.2.2-alpha), Compze.DbPool.MicrosoftSql 0.3.0-alpha (was 0.2.2-alpha), Compze.DbPool.MySql 0.3.0-alpha (was 0.2.2-alpha), Compze.DbPool.PostgreSql 0.3.0-alpha (was 0.2.2-alpha), Compze.DbPool.Sqlite 0.3.0-alpha (was 0.2.2-alpha), Compze.DependencyInjection 0.9.0-alpha (was 0.8.0-alpha), Compze.DependencyInjection.Autofac 0.6.0-alpha (was 0.5.1-alpha), Compze.DependencyInjection.Autofac.Extensions.Hosting 0.5.0-alpha (was 0.4.0-alpha), Compze.DependencyInjection.DryIoc 0.6.0-alpha (was 0.5.1-alpha), Compze.DependencyInjection.DryIoc.Extensions.Hosting 0.5.0-alpha (was 0.4.0-alpha), Compze.DependencyInjection.LightInject 0.6.0-alpha (was 0.5.1-alpha), Compze.DependencyInjection.LightInject.Extensions.Hosting 0.5.0-alpha (was 0.4.0-alpha), Compze.DependencyInjection.Microsoft 0.6.0-alpha (was 0.5.1-alpha), Compze.DependencyInjection.Microsoft.Extensions.Hosting 0.5.0-alpha (was 0.4.0-alpha), Compze.Hosting 0.4.0-alpha (was 0.3.0-alpha), Compze.Internals.SystemCE 0.8.0-internal (was 0.4.0-internal), Compze.Internals.Testing 0.3.0-alpha (was 0.1.1-alpha), Compze.Serialization.Newtonsoft 0.5.0-alpha (was 0.4.0-alpha), Compze.Sql.MicrosoftSql 0.5.0-alpha (was 0.4.0-alpha), Compze.Sql.MySql 0.5.0-alpha (was 0.4.0-alpha), Compze.Sql.PostgreSql 0.5.0-alpha (was 0.4.0-alpha), Compze.Sql.Sqlite 0.5.0-alpha (was 0.4.0-alpha), Compze.Tessaging 0.9.0-alpha (was 0.5.0-alpha), Compze.Tessaging.Transport.AspNetCore 0.4.0-alpha (was 0.3.0-alpha), Compze.TypeIdentifiers 0.3.0-alpha (was 0.2.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.3.0-alpha

- The package narrows to the pluggable-component test wiring (DI containers, serializers, database pools, `TestingComponentRegistrar`). The testing endpoint host and its `ITestingEndpointHostFeature` seam are gone: the seam died with the endpoint feature machinery, and the surviving testing host lives in `Compze.Tessaging.Hosting.Testing`, registering the concrete endpoint types with per-tier test wiring — which requires knowing the tiers.
- **The test-matrix vocabulary lives here now**: `DIContainer`, `Serializer`, `SqlLayer`, `Transport` and their `ValueFor` helpers moved from `Compze.Abstractions`, beside the `PluggableComponents` record that aggregates them. Which components a test run exercises is QA vocabulary, not a core abstraction — it sat in `Compze.Abstractions` only because that is the one assembly every test project already referenced.
- The visibility sweep reaches this package: non-public machinery moves below `_internal`/`_private` namespace sections — the markers that replaced the old `Internal`/`Private` spelling — and types and members are narrowed to the least visibility that compiles.

## 0.2.0-alpha

- `TestingEndpointHost` owns a real `InterprocessEndpointRegistry` (`ITestingEndpointHost.EndpointRegistry`), created per host in a unique temp directory and deleted when the host is disposed. The testing features have every endpoint `ParticipateIn` it, so every test runs the production announce/discover pipeline — announcement, signal-driven reconciliation, retraction — instead of a test-only in-memory registry.

## 0.1.0-alpha.1

- Initial release: the `TestingEndpointHost` with its `ITestingEndpointHostFeature` seam, and the pluggable-component test wiring (DI containers, serializers, database pools) extracted from `Compze.Tessaging.Hosting.Testing`.
