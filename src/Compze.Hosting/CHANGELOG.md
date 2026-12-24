# Changelog

All notable changes to Compze.Hosting will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/).

## 0.116.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.115.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.114.0-alpha

- **Requires Compze.Internals.Contracts 0.9.0 instead of Compze.Contracts, which it replaces.** It is for Compze's internal use. If
  your code uses Compze.Contracts and got it only through this package, reference Compze.Contracts 0.8.0 yourself. The two work
  side by side.
- **A failed assertion throws an exception of another type, with the same .NET base type:** the `StateAssertionFailedException` or
  `ArgumentAssertionFailedException` of `Compze.Internals.Contracts.Exceptions`, where it threw the one of
  `Compze.Contracts.Exceptions`. A specification that names the first should name `InvalidOperationException`, and one that names
  the second `ArgumentException`, which works before and after the upgrade. Unchanged, it compiles while another package still
  brings in Compze.Contracts, and fails. A `catch` that names one of them catches nothing.
- **Requires Compze.Infrastructure's packages at the versions that are built on Compze.Internals.Contracts,** the only change in
  them. Raise those that you pin together with Compze's:
  - Compze.Abstractions 0.111.0-alpha (was 0.110.0-alpha)
  - Compze.Internals.Logging 0.77.0-alpha (was 0.76.0-alpha)
  - Compze.Internals.SystemBX 0.111.0-alpha (was 0.110.0-alpha)
  - Compze.Internals.TransactionsBX 0.80.0-alpha (was 0.79.0-alpha)

## 0.113.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.112.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.111.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.110.0-alpha

- Requires Compze.Abstractions and Compze.Internals.SystemBX 0.110.0-alpha, which Compze.Infrastructure releases from now on, with
  their code unchanged. Compze.Tessaging's changelog says how to raise them.

## 0.109.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.108.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.107.0-alpha

- **Fixed: a host started inside a `TransactionScope` that suppresses the transaction could fail to stop its other endpoints when
  one of them stopped on a fatal failure,** once the scope had ended. `IEndpointHost.Stopped` then didn't complete until the
  application had stopped the others itself.

## 0.106.0-alpha

- **Starting a host inside a transaction now throws an `InvalidOperationException`,** before any of its endpoints has started:
  starting an endpoint can't take part in a transaction, since a rollback couldn't undo it. An application that starts its
  host while a transaction is ambient gets the exception with this version: in a unit of work, or in a `TransactionScope` of its
  own. Start the host before the transaction begins, or after it has ended. The same host can be started then.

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

- **Renamed for standard terms, with no change in behavior.** Replace each sname on the left with the one on the right:
  - `EndpointRegistryServer.ListensAt` → `Address`
  - The parameter `listenAt` of `EndpointRegistryServer.StartListeningAt` → `address`
  - `NetworkEndpointRegistry.OpenOnServerAt` → `Open`, and its parameter `registryServerListensAt` → `serverAddress`

## 0.89.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.88.0-alpha

- **Renamed for standard terms, with no change in behavior.** Replace each sname on the left with the one on the right:
  - `InterprocessEndpointRegistry.AddressOfAsync` → `GetAddressAsync`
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

## 0.25.4-alpha

- **When a stop times out during host disposal, each endpoint releases its resources as soon as its work ends.**
  The host reports the timeout. A later `EndpointHost.DisposeAsync` waits for the releases and reports any failures.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.63.2-alpha (was 0.63.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.25.3-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.63.1-alpha (was 0.63.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.25.2-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.63.0-alpha (was 0.62.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.25.1-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.62.0-alpha (was 0.61.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.25.0-alpha

- **Time a hand-over on a test clock.** Pass it to `InterprocessEndpointRegistry.OpenOrCreate(registryName, directory, clock)`
  for hand-over deadlines and membership waits. Every participant using that registry must agree on UTC and advance
  together. The original overload uses system time.
- **Requires newer minor versions of other Compze packages:** Compze.Threading 0.30.0 (was 0.29.0), Compze.Threading.Interprocess 0.30.0-alpha (was 0.29.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.61.0-alpha (was 0.60.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.24.4-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.60.1-alpha (was 0.60.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.24.3-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.60.0-alpha (was 0.59.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.24.2-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.59.1-alpha (was 0.59.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.24.1-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.59.0-alpha (was 0.58.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.24.0-alpha

- **`InterprocessEndpointRegistry.AddressOfAsync(endpointId)` looks an endpoint up by its id,** for a process that hosts
  no endpoint, such as one that connects a `TypermediaClient` to it. While the endpoint is handed over to a successor
  (`IEndpoint.HandOverToASuccessorAsync`, or an exactly-once endpoint asked to hand over between processes), it waits
  for the successor to announce the endpoint, for at most the time the successor has. Otherwise it answers at once: with
  the endpoint's address, or with none.
- **Breaking: the registry's file format is v3,** which holds the hand-overs. Processes on this version and processes on
  an earlier one use separate registries, so they don't discover each other's endpoints until they run the same version.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.58.0-alpha (was 0.57.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.23.0-alpha

- Removed `AppSettingsJsonConfigurationParameterProvider` and its registrar extension
  `JSonAppConfigFileConfigurationParameterProvider()`. Compze.Hosting no longer depends on
  `Microsoft.Extensions.Configuration.Json`. Read the connection string in your application and pass it to the
  SQL declaration, for example `PgSqlDomainDatabase("Accounts", connectionString)`. To keep declaring a database
  by its connection string's name, register your own `IConfigurationParameterProvider`.

## 0.22.2-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.57.2-alpha (was 0.57.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.22.1-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.57.1-alpha (was 0.57.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.22.0-alpha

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
- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.18.0-alpha (was 0.17.0-alpha), Compze.DependencyInjection 0.25.0-alpha (was 0.24.0-alpha), Compze.Internals.Logging 0.14.0-alpha (was 0.13.0-alpha), Compze.Threading 0.29.0 (was 0.28.0), Compze.Threading.Interprocess 0.29.0-alpha (was 0.28.0-alpha), Compze.Underscore 0.8.0 (was 0.7.0), Compze.Unit 0.8.0 (was 0.7.0). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.57.0-alpha (was 0.56.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.21.12-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.56.2-alpha (was 0.56.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.21.11-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.56.1-alpha (was 0.56.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.21.10-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.56.0-alpha (was 0.55.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.21.9-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.55.1-alpha (was 0.55.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.21.8-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.55.0-alpha (was 0.54.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.21.7-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.54.1-alpha (was 0.54.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.21.6-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.54.0-alpha (was 0.53.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.21.5-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.53.0-alpha (was 0.52.4-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.21.4-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.52.4-alpha (was 0.52.3-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.21.3-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.52.3-alpha (was 0.52.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.21.2-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.52.2-alpha (was 0.52.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.21.1-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.52.1-alpha (was 0.52.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.21.0-alpha

- Compze.Threading.Interprocess now releases independently. Its 0.28.0-alpha release requires exactly Compze.Threading 0.28.0.
- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.17.0-alpha (was 0.16.0-alpha), Compze.DependencyInjection 0.24.0-alpha (was 0.23.0-alpha), Compze.Internals.Logging 0.13.0-alpha (was 0.12.0-alpha), Compze.Internals.SystemCE 0.36.0-internal (was 0.35.0-internal), Compze.Threading 0.28.0 (was 0.27.0-alpha), Compze.Threading.Interprocess 0.28.0-alpha (was 0.27.0-alpha), Compze.Underscore 0.7.0 (was 0.6.1-beta), Compze.Unit 0.7.0 (was 0.6.1-beta). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.52.0-alpha (was 0.51.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.20.1-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.51.1-alpha (was 0.51.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.20.0-alpha

- **An assertion that passes no longer builds anything of its failure message.** Those whose messages hold values built the
  message's closure on every call, also when the assertion passed; they now take Compze.Contracts 0.8.0's interpolated message,
  which is formatted only when the assertion fails. The exceptions and their messages are as before.
- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.16.0-alpha (was 0.15.0-alpha), Compze.Contracts 0.8.0 (was 0.7.3), Compze.DependencyInjection 0.23.0-alpha (was 0.22.0-alpha), Compze.Internals.Logging 0.12.0-alpha (was 0.11.2-alpha), Compze.Internals.SystemCE 0.35.0-internal (was 0.34.0-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.51.0-alpha (was 0.50.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.19.0-alpha

- **Built against the Threading family 0.27.0-alpha,** released from [mlidbom/Compze.Utilities](https://github.com/mlidbom/Compze.Utilities). Nothing a consumer of this package sees changed.
- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.15.0-alpha (was 0.14.0-alpha), Compze.DependencyInjection 0.22.0-alpha (was 0.21.0-alpha), Compze.Internals.SystemCE 0.34.0-internal (was 0.33.0-internal), Compze.Threading 0.27.0-alpha (was 0.26.0-alpha), Compze.Threading.Interprocess 0.27.0-alpha (was 0.26.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.50.0-alpha (was 0.49.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.18.8-alpha

- **A host's start that fails leaves no endpoint running:** when an endpoint fails to start, `EndpointHost.StartAsync` stops the host's endpoints that started, gracefully, before it throws, as a cancelled start already did. Before, they kept running until the host was disposed. It throws the same `AggregateException` of the failures to start, followed now by any failures to stop, and the host's disposal doesn't throw those again.

## 0.18.7-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.49.0-alpha (was 0.48.5-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.18.6-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.48.5-alpha (was 0.48.4-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.18.5-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.48.4-alpha (was 0.48.3-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.18.4-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.48.3-alpha (was 0.48.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.18.3-alpha

- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.33.0-internal (was 0.32.0-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.48.2-alpha (was 0.48.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.18.2-alpha

- **`EndpointHost.StartAsync` names the endpoints that failed to start:** the `AggregateException` it throws when endpoints fail to start, one or several, says which endpoint failed with which type of failure, where its message was .NET's default, "One or more errors occurred.", followed by each failure's message. It still holds each failure, and .NET still appends their messages: "Endpoint 'Hub' (…) failed to start with IOException. (The file is in use.)" The same when a cancelled start's endpoints fail to start or to stop.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.48.1-alpha (was 0.48.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.18.1-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.48.0-alpha (was 0.47.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.18.0-alpha

- **`NetworkEndpointRegistry` logs again an attempt to connect that fails another way:** it logged only the first attempt that found its registry server not there, at Warning, until it connected. It still logs that first one, and now also each later attempt that fails another way than the one logged before it, such as a refused connect after one that timed out, so the log tells why the server is still out of reach.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.32.0-internal (was 0.30.0-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.47.0-alpha (was 0.46.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.17.0-alpha

- **Built against the Threading family 0.26.0-alpha,** released from [mlidbom/Compze.Utilities](https://github.com/mlidbom/Compze.Utilities). Nothing a consumer of this package sees changed.
- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.14.0-alpha (was 0.13.0-alpha), Compze.DependencyInjection 0.21.0-alpha (was 0.20.1-alpha), Compze.Internals.SystemCE 0.30.0-internal (was 0.29.0-internal), Compze.Threading 0.26.0-alpha (was 0.24.0-alpha), Compze.Threading.Interprocess 0.26.0-alpha (was 0.24.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.46.0-alpha (was 0.45.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.16.10-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.45.0-alpha (was 0.44.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.16.9-alpha

- **Built against Compze.SystemCE 0.1.0-beta,** released from [mlidbom/Compze.Utilities](https://github.com/mlidbom/Compze.Utilities), where the conveniences of Compze.Internals.SystemCE that it uses moved. Nothing a consumer of this package sees changed.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.29.0-internal (was 0.28.0-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.44.1-alpha (was 0.44.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.16.8-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.44.0-alpha (was 0.43.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.16.7-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.43.1-alpha (was 0.43.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.16.6-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.43.0-alpha (was 0.42.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.16.5-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.42.0-alpha (was 0.41.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.16.4-alpha

- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.20.0-alpha (was 0.19.1-alpha), Compze.Internals.SystemCE 0.28.0-internal (was 0.26.0-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.41.0-alpha (was 0.40.3-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.16.3-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.40.3-alpha (was 0.40.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.16.2-alpha

- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.26.0-internal (was 0.24.0-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.40.2-alpha (was 0.40.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.16.1-alpha

- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.24.0-internal (was 0.22.0-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.40.1-alpha (was 0.40.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.16.0-alpha

- **Built against the Threading family 0.24.0-alpha,** released from [mlidbom/Compze.Utilities](https://github.com/mlidbom/Compze.Utilities). Nothing a consumer of this package sees changed.
- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.13.0-alpha (was 0.12.0-alpha), Compze.DependencyInjection 0.19.0-alpha (was 0.18.0-alpha), Compze.Internals.SystemCE 0.22.0-internal (was 0.21.1-internal), Compze.Threading 0.24.0-alpha (was 0.20.0-alpha), Compze.Threading.Interprocess 0.24.0-alpha (was 0.20.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.40.0-alpha (was 0.39.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.15.15-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.39.0-alpha (was 0.38.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.15.14-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.38.0-alpha (was 0.37.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.15.13-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.37.1-alpha (was 0.37.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.15.12-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.37.0-alpha (was 0.36.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.15.11-alpha

- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.18.0-alpha (was 0.17.1-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.36.0-alpha (was 0.35.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.15.10-alpha

- **Internal: the host can build each endpoint in a decorator of the environment it is registered in, whatever that environment is,** which Compze.Tessaging.Hosting.Testing of this release requires, to keep the tommand runner locks of every endpoint it hosts in its folder for tests. Nothing public changes.

## 0.15.9-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.35.0-alpha (was 0.34.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.15.8-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.34.1-alpha (was 0.34.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.15.7-alpha

- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.12.0-alpha (was 0.11.0-alpha), Compze.DependencyInjection 0.17.0-alpha (was 0.16.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.34.0-alpha (was 0.33.5-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.15.6-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.33.5-alpha (was 0.33.4-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.15.5-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.33.4-alpha (was 0.33.3-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.15.4-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.33.3-alpha (was 0.33.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.15.3-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.33.2-alpha (was 0.33.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.15.2-alpha

- **An `EndpointRegistryServer` started on port 0 binds once more when Windows fails the bind with WSAENOBUFS (10055),** as Compze.Tessaging's TCP endpoints now do: see its changelog. On Windows machines with Hyper-V, about one start in 16,000 failed so.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.21.0-internal (was 0.20.1-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.33.1-alpha (was 0.33.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.15.1-alpha

- Disposing an `EndpointRegistryServer` just after it started or just after it accepted a participant could throw a `SocketException` on Windows. Once disposal has requested the stop, any failure to accept a connection counts as the stop. Neither `Stopped` nor `DisposeAsync` reports that failure.

## 0.15.0-alpha

- **Disposing an `EndpointHost` throws what an endpoint's stop failed on only when the host's disposal stopped that endpoint.** What an endpoint's own `StopAsync` threw, or a fatal failure an endpoint stopped on by itself, which `IEndpointHost.Stopped` reports, is no longer thrown again: see Compze.Tessaging's changelog.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.Logging 0.11.0-alpha (was 0.10.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.33.0-alpha (was 0.32.4-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.14.4-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.32.4-alpha (was 0.32.3-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.14.3-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.32.3-alpha (was 0.32.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.14.2-alpha

- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.11.0-alpha (was 0.10.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.32.2-alpha (was 0.32.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.14.1-alpha

- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.16.0-alpha (was 0.15.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.32.1-alpha (was 0.32.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.14.0-alpha

- **Breaking: every process that shares an `InterprocessEndpointRegistry` must move to this version together.** It runs on Compze.Threading.Interprocess 0.20.0-alpha, whose interprocess object keeps its file in format version 3, which the versions before it refuse, as it refuses theirs. So the registry's file is named by that format, `InterprocessEndpointRegistry/{name}_v2_f{IInterprocessObject.FileFormatVersion}.mmf`, where it was `{name}_v2.mmf`: endpoints in processes of this version and of an earlier one don't discover each other, until every process has moved.
- **Built against the Threading family 0.20.0-alpha,** now released from [mlidbom/Compze.Utilities](https://github.com/mlidbom/Compze.Utilities), and with it Compze.Contracts 0.7.3, Compze.Unit 0.6.1-beta and Compze.Underscore 0.6.1-beta.
- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.10.0-alpha (was 0.9.1-alpha), Compze.DependencyInjection 0.15.0-alpha (was 0.14.1-alpha), Compze.Internals.Logging 0.10.0-alpha (was 0.9.1-alpha), Compze.Internals.SystemCE 0.20.0-internal (was 0.19.1-internal), Compze.Threading 0.20.0-alpha (was 0.17.0-alpha), Compze.Threading.Interprocess 0.20.0-alpha (was 0.18.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.32.0-alpha (was 0.31.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.13.0-alpha

- **A process that starts a new instance of an endpoint before it stops the old one keeps the endpoint listed when the old instance stops.** Before, the old instance's stop removed the new instance's address from the `InterprocessEndpointRegistry` or `NetworkEndpointRegistry` of the process, and the endpoint was listed nowhere.
- **Breaking: `InterprocessEndpointRegistry.RetractEndpointAddress` and `NetworkEndpointRegistry.RetractEndpointAddress` take the `EndpointAddress` they retract,** and remove only that address: so does the overload of `InterprocessEndpointRegistry` that takes the announcing process.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.31.0-alpha (was 0.30.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.12.3-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.30.0-alpha (was 0.29.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.12.2-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.29.0-alpha (was 0.28.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.12.1-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.28.0-alpha (was 0.27.5-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.12.0-alpha

- **An `EndpointRegistryServer` that fails to accept a connection stops at once, as disposal stops it, and its new `Stopped` task fails with that failure, so that its owner sees it and can act, such as by starting a new server at the same address.** Every registry opened on the server then lists nothing, and keeps trying to reach a server at the address. Before, the failure ended accepting unnoticed: the registries already connected went on being served, one opened after it was served by no one, and only disposal threw the failure. A connection that its client reset before the server accepted it is still skipped, with a warning. `Stopped` completes when the server is disposed.

## 0.11.4-alpha

- **Requires newer minor versions of other Compze packages:** Compze.Threading.Interprocess 0.18.0-alpha (was 0.17.1-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.27.5-alpha (was 0.27.4-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.11.3-alpha

- **When one of an `EndpointHost`'s endpoints stops on a failure, the critical log line the host writes about it carries that failure.** Before, the line said only that an endpoint had stopped on a failure.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.27.4-alpha (was 0.27.3-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.11.2-alpha

- **Awaits through `caf()` from Compze.Threading,** where it moved from Compze.Internals.SystemCE. Code of yours that calls `caf()` needs `using Compze.Threading.Tasks;` once this upgrade brings the new Compze.Internals.SystemCE. Nothing else changed.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.19.0-internal (was 0.18.3-internal), Compze.Threading 0.17.0-alpha (was 0.16.3-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.27.3-alpha (was 0.27.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.11.1-alpha

- **An `EndpointRegistryServer` goes on accepting connections past one that its client reset before the server accepted it.** On Windows, accepting such a connection fails, and the server stopped accepting at that failure: no registry opened on it from then on was served, until it was disposed. It now logs a warning and accepts the next connection. A connection waits to be accepted while the server's process is too busy to accept, and a client resets a connection when it aborts it.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.27.2-alpha (was 0.27.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.11.0-alpha

- **Breaking: `InterprocessEndpointRegistry.OpenOrCreateSessionLocal` is `OpenOrCreate`, and every process on the machine that opens a registry of the same name in the same directory shares it,** whichever user's and in whichever login session, as Compze.Threading.Interprocess's interprocess object now is. Its file is of discovery format v2, `InterprocessEndpointRegistry/{name}_v2.mmf`: processes of an earlier version take another lock over the v1 file, so they and processes of this version don't discover each other's endpoints, as during any format-changing upgrade.
- **Breaking: a registry's name must be a file name, with neither `/` nor `\` in it,** or opening it throws an `ArgumentException`. Before, what a file name can't hold was replaced with `_`, so `a:b` and `a_b` were one registry.
- **Requires newer minor versions of other Compze packages:** Compze.Threading.Interprocess 0.17.0-alpha (was 0.16.4-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.27.1-alpha (was 0.27.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.10.9-alpha

- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.9.0-alpha (was 0.8.1-alpha), Compze.DependencyInjection 0.14.0-alpha (was 0.13.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.27.0-alpha (was 0.26.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.10.8-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.26.2-alpha (was 0.26.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.10.7-alpha

- `NetworkEndpointRegistry.OpenOnServerAt` can reach a registry server by machine name when the first IP address is unresponsive and another address answers. An unreachable IPv6 address no longer prevents discovery of a server listening on IPv4.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.26.1-alpha (was 0.26.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.10.6-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.26.0-alpha (was 0.25.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.10.5-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.25.2-alpha (was 0.25.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.10.4-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.25.1-alpha (was 0.25.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.10.3-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.25.0-alpha (was 0.24.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.10.2-alpha

- **Fixed: `NetworkEndpointRegistry` needs no thread-pool thread.** It connected to its registry server and conversed with it asynchronously, on the pool, so in a process whose pool threads were all busy, such as with synchronous callers waiting for what it lists, it listed nothing until a pool thread came free. It connects and converses with blocking calls now, on two threads of its own for each open registry, and comes to list the server's endpoints with every pool thread held. What it announces and lists, and how it reconnects, is as before. The registry server is served as before.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.24.0-alpha (was 0.23.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.10.1-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.23.0-alpha (was 0.22.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.10.0-alpha

- **Breaking: `EndpointHost.Start()` is removed.** It only blocked on `StartAsync`, holding a thread meanwhile: await `StartAsync` instead.
- **`EndpointHost.StartAsync(cancellationToken)` takes a cancellation token.** Cancelling it before every endpoint has started stops every endpoint of the host, those that had already started too, and the start then throws an `OperationCanceledException`, or an `AggregateException` of the failures when an endpoint failed to start or to stop.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.22.0-alpha (was 0.21.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.9.3-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.21.2-alpha (was 0.21.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.9.2-alpha

- **Requires newer minor versions of other Compze packages:** Compze.Threading.Interprocess 0.16.0-alpha (was 0.15.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.21.1-alpha (was 0.21.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.9.1-alpha

- **Fixed:** on Windows, disposing an `EndpointRegistryServer` at the moment it started to wait for its next participant threw a `SocketException`, "The I/O operation has been aborted". The server now takes that for its own stop.
  - A `NetworkEndpointRegistry` that is being disposed no longer logs that its registry server is not there: what ended its connection then is the disposal.

## 0.9.0-alpha

- **A registry that reaches across machines** (`Compze.Hosting.AcrossMachines`): what `InterprocessEndpointRegistry` is on one machine, for endpoints that no shared file can reach.
  - `EndpointRegistryServer.StartListeningAt(listenAt)` starts a server that keeps registries for processes on any number of machines. It listens at an IP address and a port; port 0 has the operating system pick one, which `ListensAt` tells.
  - `NetworkEndpointRegistry.OpenOnServerAt(registryName, registryServerListensAt)` opens a registry on it by name. It is an `IEndpointRegistry` and an `IEndpointAddressAnnouncer`, so an endpoint participates in it as in any registry: `endpointBuilder.ParticipateIn(registry)`. Nothing but the server's address is configured.
  - **What a process announces is in the registry for as long as its connection to the server lasts.** When the process ends, its addresses leave the registry at once; when its machine vanishes without closing anything, TCP keepalive ends the connection within about ten seconds. Every other process is told as it happens, so its routers reconcile at network latency.
  - **Registries of different names share nothing but the server.** The name, with the server's address, is the boundary of an application suite.
  - **The server need not be up first.** A registry opened while the server is not there lists nothing, keeps trying to reach it every second, and announces what was announced to it once it does. The same goes for a server that goes away and comes back.
  - **The server authenticates nobody and encrypts nothing**, as the TCP transport: whatever can connect to it can announce an address in any registry it names, and read what the others announced.
  - The endpoints converse over whatever transport they declare, such as the TCP transport of Compze.Tessaging (`TcpEndpointTransport(listenOn)`). The server is reached over TCP, and needs no ASP.NET Core.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.21.0-alpha (was 0.20.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.3-alpha

- **Requires newer minor versions of other Compze packages:** Compze.Threading.Interprocess 0.15.0-alpha (was 0.14.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.20.2-alpha (was 0.20.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.2-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.20.1-alpha (was 0.20.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.1-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.20.0-alpha (was 0.19.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.0-alpha

- Same-machine endpoint discovery now keeps a separate registry for each discovery format. An upgrade leaves the old registry intact. Endpoints using different formats discover one another again once they share the same format.
- An unreadable current-format registry stops reconciliation and reports the file and repair procedure. Reading it preserves every announcement. An interrupted write leaves a complete registry for the other processes.
- **Requires newer minor versions of other Compze packages:** Compze.Threading.Interprocess 0.14.0-alpha (was 0.13.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.7.0-alpha

- InterprocessEndpointRegistry.AwaitPossibleMembershipChange honours cancellation while waiting to read the initial membership. Reconciliation can also interrupt its membership snapshot.
- `IEndpointHost.Stopped` immediately reports a hosted endpoint's fatal timeout while stopping the other endpoints.
  Disposal still follows each endpoint's actual cleanup.
- A host whose endpoint outlives a stop attempt reports the timeout and can be disposed again after the endpoint finishes.
- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.8.0-alpha (was 0.6.0-alpha), Compze.Internals.SystemCE 0.18.0-internal (was 0.17.0-internal), Compze.Threading 0.16.0-alpha (was 0.15.0-alpha), Compze.Threading.Interprocess 0.13.0-alpha (was 0.12.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.19.0-alpha (was 0.17.0-alpha or newer). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.6.1-alpha

- **Built against Compze.Abstractions' sealed `EndpointId`,** which no longer derives from `ValueWrapper<Guid>`. The
  previous version fails at runtime against it. Nothing else changed.
- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.6.0-alpha (was 0.5.2-alpha), Compze.DependencyInjection 0.13.0-alpha (was 0.12.0-alpha), Compze.Tessaging 0.17.0-alpha (was 0.16.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.6.0-alpha

- **When one of an `EndpointHost`'s endpoints stops on a failure, the host stops its other endpoints, and its `Stopped` faults with the failure.** `IEndpointHost.Stopped`, new in Compze.Tessaging, completes when every endpoint the host started has stopped. An endpoint stops on its own on a fatal failure in its own machinery (see `IEndpoint.Stopped`): the host then stops the others rather than run on with a part missing. What happens to the process is the application's to decide: await `Stopped` to learn of it.
- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.12.0-alpha (was 0.11.1-alpha), Compze.Internals.Logging 0.9.0-alpha (was 0.8.1-alpha), Compze.Internals.SystemCE 0.17.0-internal (was 0.16.0-internal), Compze.Tessaging 0.16.0-alpha (was 0.15.2-alpha), Compze.Threading 0.15.0-alpha (was 0.14.1-alpha), Compze.Threading.Interprocess 0.12.0-alpha (was 0.11.3-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.5.2-alpha

- **Internal: built against Compze.Internals.SystemCE 0.16.0-internal, whose `caf()` resumes on the thread pool,** which this version requires. The version before fails at runtime against that SystemCE, whose `caf()` returns an awaitable of Compze's own.
- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.11.1-alpha (was 0.10.0-alpha), Compze.Internals.Logging 0.8.1-alpha (was 0.7.0-alpha), Compze.Internals.SystemCE 0.16.0-internal (was 0.12.0-internal), Compze.Tessaging 0.15.2-alpha (was 0.12.0-alpha), Compze.Threading.Interprocess 0.11.3-alpha (was 0.9.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.5.1-alpha

- **Depends on Compze.Threading.Interprocess instead of Compze.InterprocessObject, which is retired:** `IInterprocessObject<T>`, which it keeps its `InterprocessEndpointRegistry`'s state in, moved to Compze.Threading.Interprocess. Nothing public changes.
- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.5.0-alpha (was 0.4.1-alpha), Compze.Internals.SystemCE 0.12.0-internal (was 0.10.0-internal), Compze.Tessaging 0.12.0-alpha (was 0.11.0-alpha), Compze.Threading 0.14.0-alpha (was 0.13.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.5.0-alpha

- **Built against `LazyCE` in Compze.Threading, where it moved from Compze.Internals.SystemCE, and against SystemCE's `WithAggregateExceptionsAsync`, which was `WithAggregateExceptions`:** the released version uses both where they were, and would fail beside the new packages with a `TypeLoadException` or a `MissingMethodException`.
- **`InterprocessEndpointRegistry.RetractEndpointAddress` retracts only the address this process announced,** and a new overload retracts the one a given process announced. Before, it removed the endpoint's address whichever process had announced it. So a process that handed its endpoint over to a successor, which announced the endpoint under the same id while the old process still ran, removed the successor's address as it stopped, and nothing listed the endpoint until the successor announced again: routers dropped it, and sends to it waited out their patience and failed.
- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.10.0-alpha (was 0.9.0-alpha), Compze.Internals.SystemCE 0.10.0-internal (was 0.8.0-internal), Compze.InterprocessObject 0.10.0-alpha (was 0.9.0-alpha), Compze.Tessaging 0.11.0-alpha (was 0.9.0-alpha), Compze.Threading 0.13.0-alpha (was 0.12.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.4.0-alpha

- **Targets .NET 11 (`net11.0`) instead of .NET 10, and is compiled with runtime async:** the runtime, instead of state machines the compiler generates, suspends and resumes its async methods, so live stack traces show the real call chain. An application that uses this version must target .NET 11.
- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.4.0-alpha (was 0.3.0-alpha), Compze.DependencyInjection 0.9.0-alpha (was 0.8.0-alpha), Compze.Internals.Logging 0.7.0-alpha (was 0.4.1-alpha), Compze.Internals.SystemCE 0.8.0-internal (was 0.4.0-internal), Compze.InterprocessObject 0.9.0-alpha (was 0.7.1-alpha), Compze.Tessaging 0.9.0-alpha (was 0.5.0-alpha), Compze.Threading 0.12.0-alpha (was 0.9.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.3.0-alpha

- **Hosts build endpoint-declarations in an environment.** `EndpointHost.Production.Create(containerFactory, environment)` takes the deployment's `IEndpointEnvironment`; `RegisterEndpoint(declaration)` builds each registered declaration in it, and `RegisterEndpoint(declaration, environment)` overrides it per registration — for an endpoint whose environment differs from its co-hosted neighbors', usually a decorating environment wrapping the host's (`Environment` is public for exactly that). The callback registration (`RegisterEndpoint(container => ...)`) leaves the public surface.
- **The Host demotion: endpoints are first-class; `EndpointHost` is a convenience.** Starting the host starts every registered endpoint — each driving its own phase ordering (`IEndpoint.StartAsync`: listen → announce → send) — and disposing it disposes them, each endpoint's disposal driving its own mirror phases. The host-wide phase barrier (every endpoint's phase N before any endpoint's phase N+1) is gone: its headline guarantee — a router's first look at the registry sees every endpoint the host announced — held only inside one process's `StartAsync` and silently degraded to reconciliation-based convergence the moment a second host existed; per-endpoint ordering keeps what is honest in every process topology (an announced address is always one that is actually listening), and startup completeness is carried by the mechanisms that already carry it cross-process — readiness, waiting sends, queue-while-down, `RequirePeers`.
- The host never looks inside an endpoint anymore: `EndpointHost` builds registered endpoint-declarations (the concrete endpoint types live in `Compze.Tessaging`), starts them, and disposes them. The generic `Endpoint` that drove `IEndpointComponent` lists and the `ServerEndpointBuilder` behind `IEndpointBuilder` are deleted with the endpoint feature machinery.
- The announcing/retracting lifecycle phases: an endpoint announces its address after its listening phase and before its sending phase, and retracts it before its sending stops — so an announced address is always one that is actually listening, in every process topology.
- The visibility sweep reaches this package: non-public machinery moves below `_internal`/`_private` namespace sections — the markers that replaced the old `Internal`/`Private` spelling — and types and members are narrowed to the least visibility that compiles.

## 0.2.0-alpha

- `InterprocessEndpointRegistry` implements `IEndpointRegistry.AwaitPossibleMembershipChange` on its backing interprocess object's cross-process change signal: every announcement and retraction — from any process sharing the registry — wakes every waiting router on the machine, so topology changes propagate at signal latency (tens of milliseconds at most) instead of at the routers' periodic reconciliation interval. A crashed process raises no signal — its addresses just stop being listed — which is one reason the periodic pass remains.
- The host drives the new announcing/retracting lifecycle phases: every endpoint's listening completes before any endpoint announces its address, and every announcement before any endpoint's sending components start; on stop, addresses are retracted before any sending stops. A router's first reconciliation against an `IEndpointRegistry` therefore sees every endpoint its host announced.
- `InterprocessEndpointRegistry` (`Compze.Hosting.SameMachine`): a same-machine `IEndpointRegistry` and `IEndpointAddressAnnouncer` backed by an `IInterprocessObject` — endpoints announce the address they listen on, every process opening the same registry name and directory sees them, with no configuration and no server. Each entry records its announcing process's `ProcessIdentity` (process id + start time, because the OS recycles ids — with cross-OS-tolerant start-time comparison, since Unix reconstructs another process's start time from a per-reader boot-time estimate), so a crashed process's stale addresses are never routed to and are pruned on the next announcement.

## 0.1.1-alpha

- Fixed packaging: the `_docs` markdown files were packed into the NuGet package as contentFiles, so installing the package injected linked `_docs\*.md` items into consuming projects. They no longer ship in the package.

## 0.1.0-alpha

- Initial pre-release
