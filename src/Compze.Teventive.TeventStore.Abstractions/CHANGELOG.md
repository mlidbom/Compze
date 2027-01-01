# Changelog

All notable changes to Compze.Teventive.TeventStore.Abstractions will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/).

## 0.128.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.127.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.126.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.125.0-alpha

- Requires Compze.Abstractions 0.113.0-alpha (was 0.112.0-alpha), which compares taggregates by type and id. Compze.Teventive's
  [changelog](https://github.com/mlidbom/Compze/blob/main/src/Compze.Teventive/CHANGELOG.md) describes the change.

## 0.124.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.123.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.122.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.121.0-alpha

- **Requires Compze.DependencyInjection 0.76.0-alpha (was 0.75.0-alpha).** Nothing else changed in this package.
- **Async work passed to a synchronous unit of work, scope or transaction no longer compiles,** with the new versions of the
  packages that have those methods, which come with this one. Such a call could commit the transaction or end the scope while
  the work was still running, and when the work then failed, nothing rolled back. The compile error, CS0619, names the async
  form to use. Call that form, and await it. Code that still compiles runs as before.

  ```csharp
  // No longer compiles
  scopeFactory.ExecuteUnitOfWork(async unitOfWork => await RegisterAsync(unitOfWork));

  // Use this
  await scopeFactory.ExecuteUnitOfWorkAsync(async unitOfWork => await RegisterAsync(unitOfWork));
  ```

  These methods refuse it. Their packages' changelogs have the details, such as what to do with a `ValueTask`, or with a
  documentation comment that now gives the warning CS0419, that its `cref` is ambiguous:
  - `IScopeFactoryUnitOfWorkRunner.ExecuteUnitOfWork`, in
    [Compze.UnitOfWork](https://github.com/mlidbom/Compze.Infrastructure/blob/main/src/Compze.UnitOfWork/CHANGELOG.md)
  - `IScopeFactoryMI.ExecuteInIsolatedScope`, in
    [Compze.DependencyInjection](https://github.com/mlidbom/Compze.DependencyInjection/blob/main/src/Compze.DependencyInjection/CHANGELOG.md)
  - `TransactionScopeBX.Execute` and `TransactionScopeBX.SuppressAmbient`, in
    [Compze.Internals.TransactionsBX](https://github.com/mlidbom/Compze.Infrastructure/blob/main/src/Compze.Internals.TransactionsBX/CHANGELOG.md)
- **Raise these at the same time if you use them.** Most require one exact version of another package, so a mix of old and
  new gives the warning NU1608, that a package version is outside of what another package accepts:
  - Compze.Tessaging and the packages released with it, all at 0.120.0-alpha: Compze.Tessaging.Abstractions,
    Compze.Tessaging.MicrosoftSql, Compze.Tessaging.MySql, Compze.Tessaging.PostgreSql, Compze.Tessaging.Hosting.Testing,
    Compze.Hosting and Compze.Hosting.Testing. They bring a fix too: a `TypermediaClient` no longer logs a warning when it
    gives up opening a connection. Compze.Tessaging's
    [changelog](https://github.com/mlidbom/Compze.Tessaging/blob/main/src/Compze.Tessaging/CHANGELOG.md) has the details.
  - Compze.DependencyInjection.Autofac or Compze.DependencyInjection.Microsoft 0.76.0-alpha, which require exactly
    Compze.DependencyInjection 0.76.0-alpha
  - Compze.UnitOfWork and Compze.Internals.UnitOfWork, both at 0.84.0-alpha

## 0.120.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.119.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.118.0-alpha

- **This package no longer brings in Compze.Contracts.** If your code uses Compze.Contracts and got it only through this package,
  reference Compze.Contracts 0.8.0 yourself, or move your code to Compze.Internals.Contracts, whose
  [changelog](https://github.com/mlidbom/Compze.Utilities/blob/main/src/Compze.Internals.Contracts/CHANGELOG.md) says how. The two work
  side by side.
- **The assertion exceptions that Compze.Threading and Compze.DependencyInjection throw change type,** as those of Compze's own
  packages did in 0.114.0-alpha. Code that names the old `StateAssertionFailedException` or `ArgumentAssertionFailedException`, those of
  `Compze.Contracts.Exceptions`, may still compile, but a `catch` of one catches nothing. Name `InvalidOperationException`
  for the first and `ArgumentException` for the second, from which the old and the new derive alike.
- **Requires newer versions of the packages that Compze's other repositories release.** Raise those that you pin together with
  Compze's:
  - Compze.DependencyInjection 0.75.0-alpha (was 0.74.0-alpha)
  - Compze.TypeIdentifiers 0.74.0-alpha (was 0.73.0-alpha)
  - Compze.Abstractions 0.112.0-alpha (was 0.111.0-alpha)
  - Compze.Internals.SystemBX 0.112.0-alpha (was 0.111.0-alpha)
- **Raise these at the same time if you use them.** Most require one exact version of another package, so a mix of old and new gives
  the warning NU1608, that a package version is outside of what another package accepts:
  - Compze.Threading.Interprocess 0.34.0-alpha, which requires exactly Compze.Threading 0.33.0
  - Compze.Tessaging and the packages released with it, all at 0.117.0-alpha: Compze.Tessaging.MicrosoftSql,
    Compze.Tessaging.MySql, Compze.Tessaging.PostgreSql, Compze.Tessaging.Hosting.Testing, Compze.Hosting and
    Compze.Hosting.Testing
  - Compze.DependencyInjection.Autofac or Compze.DependencyInjection.Microsoft 0.75.0-alpha, which require exactly
    Compze.DependencyInjection 0.75.0-alpha

## 0.117.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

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
  - Compze.Internals.SystemBX 0.111.0-alpha (was 0.110.0-alpha)

## 0.113.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.112.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.111.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.110.0-alpha

- Requires Compze.Abstractions and Compze.Internals.SystemBX 0.110.0-alpha, which Compze.Infrastructure releases from now on, with
  their code unchanged. Compze.Teventive's changelog says how to raise them.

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

- **Breaking change for compiled consumers: `TeventStoreExtensions` is `TeventStoreMI`.** Rebuild against this version.
  Code that calls `StreamTaggregateIdsInCreationOrder<TTaggregateTevent>()` as a member needs no change.

## 0.95.0-alpha

- **Requires Compze.TypeIdentifiers at 0.73.0-alpha, a breaking release of its.** An assembly that declares its type
  mapper exhaustive writes `IsExhaustive = true` where it wrote `MapsEveryTypeThatCanBeAValue = true`:
  `[assembly: AssemblyTypeMapper(typeof(TheMapper), IsExhaustive = true)]`. The analyzer and its code fix check the same
  types as before. Stored type ids are unchanged.
  See the [Compze.TypeIdentifiers changelog](https://github.com/mlidbom/Compze.TypeIdentifiers/blob/Compze.TypeIdentifiers/v0.73.0-alpha/src/Compze.TypeIdentifiers/CHANGELOG.md#0730-alpha).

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
- **Renamed for the spelling `ReadOnly`, as in .NET's `IReadOnlyList`, with no change in behavior:**
  `ITeventStoreReader.GetReadonlyCopyOfVersion` → `GetReadOnlyCopyOfVersion`.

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

- **Upgrade pinned dependencies with Compze.** Earlier Compze builds can fail at run time with the
  new packages because four members of `TypeIdentifiers.ITypeMap` were renamed and `ITypeMapCE.AssembliesOfItsTypes()`
  was removed. Recompile with Compze.TypeIdentifiers 0.72.0-alpha, Compze.Internals.TypeIdentifiers.Interning 0.73.0-alpha,
  Compze.Internals.Serialization 0.79.0-alpha and the Compze.Internals.Sql and Compze.Sql packages at 0.80.0-alpha.
- `ITypeMap.Assemblies` lists the assemblies the map was built from, including those whose mappers map no types.
  On `TypeIdentifiers.ITypeMap`, use `ITypeMap.MappedTypes` for `ITypeMap.TypesMappedToAGuidOfTheirOwn`,
  `ITypeMap.MappedOpenGenericTypes` for `ITypeMap.OpenGenericTypesMappedToAGuidOfTheirOwn`,
  `ITypeMap.StableNamedAssemblyTypes` for `ITypeMap.TypesOfTheAssembliesDeclaredStableNamed` and
  `ITypeMap.IsStableNamed` for `ITypeMap.KeepsTheNameOf`.
- Remove calls to `TypeMapBuilder.UseStableNameStrategyForAssemblyContaining<T>()` for framework assemblies.
  Those calls now throw. Framework types already use their .NET names.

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

- **Requires Compze.TypeIdentifiers 0.71.0-alpha (was 0.70.2-alpha), and Compze.Internals.TypeIdentifiers.Interning
  0.72.0-alpha (was 0.71.0-alpha),** where it uses the interner; the interner's SQL backends stay at 0.71.0-alpha. The
  interner requires the core's exact version, so an application that pins Compze.TypeIdentifiers or the interner
  raises the two together.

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
- Requires Compze.TypeIdentifiers 0.70.2-alpha (previously 0.70.1-alpha), which grants internal access to
  Compze.Internals.TypeIdentifiers.Interning. If you also reference Compze.TypeIdentifiers.Interning directly,
  switch to Compze.Internals.TypeIdentifiers.Interning 0.71.0-alpha in the same upgrade.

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

- **Requires newer patch versions of other Compze packages:** Compze.TypeIdentifiers 0.70.1-alpha (was 0.70.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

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

## 0.16.0-alpha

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
- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.18.0-alpha (was 0.16.0-alpha), Compze.DependencyInjection 0.25.0-alpha (was 0.23.0-alpha), Compze.Teventive 0.32.0-alpha (was 0.29.0-alpha), Compze.TypeIdentifiers 0.14.0-alpha (was 0.13.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.15.0-alpha

- **Built against Compze.Contracts 0.8.0,** released from [mlidbom/Compze.Utilities](https://github.com/mlidbom/Compze.Utilities). Nothing a consumer of this package sees changed.
- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.16.0-alpha (was 0.14.0-alpha), Compze.Contracts 0.8.0 (was 0.7.3), Compze.DependencyInjection 0.23.0-alpha (was 0.21.0-alpha), Compze.Internals.SystemCE 0.35.0-internal (was 0.32.0-internal), Compze.Teventive 0.29.0-alpha (was 0.26.0-alpha), Compze.TypeIdentifiers 0.13.0-alpha (was 0.11.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.14.1-alpha

- **Internal: the SQL layer reads a history for update with methods of their own, which take a cancellation token,** for Compze.Teventive.TeventStore's get for update. Nothing a consumer of this package sees changed.
- **Requires newer minor versions of other Compze packages:** Compze.Teventive 0.26.0-alpha (was 0.25.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.14.0-alpha

- **`ITeventStoreReader.GetReadonlyCopyOfVersion` says what it throws for an id whose history is another class's:** the `ArgumentOutOfRangeException` of an absent taggregate, as Compze.Teventive.TeventStore now throws.
- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.14.0-alpha (was 0.13.0-alpha), Compze.DependencyInjection 0.21.0-alpha (was 0.20.1-alpha), Compze.Internals.SystemCE 0.32.0-internal (was 0.29.0-internal), Compze.Teventive 0.25.0-alpha (was 0.23.2-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.13.2-alpha

- **Built against Compze.SystemCE 0.1.0-beta,** released from [mlidbom/Compze.Utilities](https://github.com/mlidbom/Compze.Utilities), where the conveniences of Compze.Internals.SystemCE that it uses moved. Nothing a consumer of this package sees changed.
- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.13.0-alpha (was 0.12.0-alpha), Compze.DependencyInjection 0.20.1-alpha (was 0.18.0-alpha), Compze.Internals.SystemCE 0.29.0-internal (was 0.21.1-internal), Compze.Teventive 0.23.2-alpha (was 0.18.1-alpha), Compze.TypeIdentifiers 0.11.0-alpha (was 0.7.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.13.1-alpha

- Internal: the tevent store's SQL packages say whether a failure is a deadlock victim's, for its migrations. Nothing changes for consumers.
- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.12.0-alpha (was 0.10.0-alpha), Compze.DependencyInjection 0.18.0-alpha (was 0.15.0-alpha), Compze.Internals.SystemCE 0.21.1-internal (was 0.20.0-internal), Compze.Teventive 0.18.1-alpha (was 0.16.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.13.0-alpha

- **Built against the Threading family 0.20.0-alpha,** now released from [mlidbom/Compze.Utilities](https://github.com/mlidbom/Compze.Utilities), and with it Compze.Contracts 0.7.3, Compze.Unit 0.6.1-beta and Compze.Underscore 0.6.1-beta. Nothing a consumer of this package sees changed.
- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.10.0-alpha (was 0.9.1-alpha), Compze.DependencyInjection 0.15.0-alpha (was 0.14.1-alpha), Compze.Internals.SystemCE 0.20.0-internal (was 0.19.0-internal), Compze.Teventive 0.16.0-alpha (was 0.15.1-alpha), Compze.TypeIdentifiers 0.7.0-alpha (was 0.6.1-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.12.0-alpha

- **The tevent store keeps its tevents in SQL Server, PostgreSQL or MySQL.** Compze dropped SQLite: it runs one writer at a time, so it could never be a fully supported persistence layer. Compze.Teventive.TeventStore.Sqlite is discontinued: its last version, 0.7.14-alpha, requires this package's 0.11.0-alpha exactly, so an application on SQLite stays there. Nothing public changes.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.19.0-internal (was 0.18.3-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.11.0-alpha

- **Internal: no access to its internals for Compze.Serialization.Newtonsoft,** which Compze no longer supports. Nothing public changes.
- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.9.0-alpha (was 0.6.0-alpha), Compze.DependencyInjection 0.14.0-alpha (was 0.13.0-alpha), Compze.Internals.SystemCE 0.18.3-internal (was 0.17.0-internal), Compze.Teventive 0.15.0-alpha (was 0.11.0-alpha), Compze.TypeIdentifiers 0.6.1-alpha (was 0.4.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.10.0-alpha

- **`ISingleTaggregateQueryModel` is an `IEntity`,** as `IEntity<Guid>` is gone.
- **The ids `ITeventStore` and `ITeventStoreReader` take and return are `EntityId`s,** as `TaggregateId` is gone from Compze.Abstractions.
- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.6.0-alpha (was 0.5.2-alpha), Compze.DependencyInjection 0.13.0-alpha (was 0.12.0-alpha), Compze.Teventive 0.11.0-alpha (was 0.10.0-alpha), Compze.TypeIdentifiers 0.4.0-alpha (was 0.3.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.9.0-alpha

- **Breaking: `ITeventStore.DeleteTaggregate` is gone.** It removed a taggregate's history from the database but only from its own container's cache, so another container on the same database, in any process, went on reading the deleted taggregate from its cache, and a unit of work there that got it for update broke its history for good. To delete a taggregate, have it publish an `ITaggregateDeletedTevent`: its history is kept, ending with that tevent, and every store reads it as deleted.
- **Internal: the exceptions the tevent store threw for an add it can't make are gone,** as it now asserts what it requires; nothing public changes.
- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.12.0-alpha (was 0.10.0-alpha), Compze.Internals.SystemCE 0.17.0-internal (was 0.12.1-internal), Compze.Teventive 0.10.0-alpha (was 0.9.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.8.0-alpha

- **The tevent store's SQL layer reads a taggregate's history for update asynchronously too:** a member of the internal interface that the SQL layer packages implement. Compze.Teventive.TeventStore.MicrosoftSql, .MySql, .PostgreSql and .Sqlite of the versions released with this one implement it, and those released before fail to load beside this version: upgrade them with it.
- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.5.0-alpha (was 0.4.0-alpha), Compze.Internals.SystemCE 0.12.1-internal (was 0.9.0-internal), Compze.Teventive 0.9.0-alpha (was 0.7.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.7.0-alpha

- **`ITeventStoreUpdater` is gone: Compze.Teventive's `ITaggregateStoreUpdater` replaces it,** one updater for every taggregate store of a container. `Get` is `GetForUpdate`, `TryGet` is `TryGetForUpdate`, `Save` is `Add`, without a type parameter, and `Delete(id)` is gone: a taggregate is deleted by publishing an `ITaggregateDeletedTevent`, and the tevent store keeps its history. It isn't `IDisposable`: the unit of work's scope owns it.
- **`ITeventStoreReader.GetReadonlyCopy` is gone: Compze.Teventive's `ITaggregateStoreReader.Get` replaces it,** the one reader of every store's taggregates. Outside a unit of work, a taggregate of the tevent store comes back built from its history, read only: publishing on it throws. So does publishing on what `GetReadonlyCopyOfVersion` returns. `ITeventStoreReader` keeps only what the tevent store adds, `GetHistory` and `GetReadonlyCopyOfVersion`, which are as they were: code that also reads taggregates takes an `ITaggregateStoreReader` beside it.
- **A tevent store keeps only taggregates whose tevents have identity:** `ITeventStoreReader.GetReadonlyCopyOfVersion` constrains its taggregate to `ITaggregate<ITaggregateTeventWithIdentity>`, as does the declaration of the classes a tevent store keeps, so a taggregate whose tevents have none doesn't compile against them. Histories, migrations and the stream mutators are typed `ITaggregateTevent<ITaggregateTeventWithIdentity>`.
- **The failures of `Add` say add, not save,** as the method is now named: adding a taggregate the tevent store already has, or one with no history to persist. Nothing public changes.
- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.10.0-alpha (was 0.9.0-alpha), Compze.Internals.SystemCE 0.9.0-internal (was 0.8.0-internal), Compze.Teventive 0.7.0-alpha (was 0.6.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.6.0-alpha

- **Targets .NET 11 (`net11.0`) instead of .NET 10, and is compiled with runtime async:** the runtime, instead of state machines the compiler generates, suspends and resumes its async methods, so live stack traces show the real call chain. An application that uses this version must target .NET 11.
- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.4.0-alpha (was 0.3.0-alpha), Compze.DependencyInjection 0.9.0-alpha (was 0.8.0-alpha), Compze.Internals.SystemCE 0.8.0-internal (was 0.4.0-internal), Compze.Teventive 0.6.0-alpha (was 0.5.0-alpha), Compze.TypeIdentifiers 0.3.0-alpha (was 0.2.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.5.0-alpha

- `ITeventStoreTeventPublisher` is removed: the tevent store forwards its committed tevents through `IUnitOfWorkTeventPublisher` (Compze.Abstractions) — publishing's one public surface — like any other client, so the store abstractions no longer own a publishing seam.
- **The store's exception family goes internal.** An exception type is public only when a consumer can sanely catch it and recover: `AttemptToAddAlreadyPersistedTaggregateException`, `AttemptToAddEmptyTaggregateException`, `InvalidHistoryException`, `TaggregateNotFoundException` and `TeventDuplicateKeyException` all report a bug or an infrastructure fault, so none of them is API. `NoSuchDocumentException` moves to `Compze.DocumentDb.Exceptions`, where the session that throws it lives.
- **The sql layer and the storage-row family go internal**: `ITeventStoreSqlLayer`, `TeventDataRow`, `CreationTeventRow`, `TeventInsertionSpecification`, `TeventNeighborhood`, `VersionSpecification`, `TaggregateTeventData`, `ReadOrder`, `TeventTableSchemaStrings`, the two stream mutators behind the public migration seam, and `ITeventStoreSerializer`. No consumer of the library ever touches a sql layer; the backends reach them through `InternalsVisibleTo` like every other backend seam.
- The visibility sweep reaches this package: non-public machinery moves below `_internal`/`_private` namespace sections — the markers that replaced the old `Internal`/`Private` spelling — and types and members are narrowed to the least visibility that compiles.

## 0.4.0-alpha

- The namespaces caught up with the package rename: `Compze.Tessaging.Teventive.TeventStore.*` is now `Compze.Teventive.TeventStore.Abstractions.*` — the namespaces this package's name has promised all along.
- The store abstractions now speak wrapped tevents: `ITeventStore` (histories, `SaveSingleTaggregateTevents`, `StreamTevents`), `ITeventStoreReader.GetHistory`, and `ITeventStoreSerializer` all deal in `ITaggregateIdentifyingTevent<ITaggregateTevent>` - the tevent exactly as its taggregate published it, publisher identity included.
- The migration API speaks wrapped tevents: `ISingleTaggregateInstanceHandlingTeventMigrator.MigrateTevent` receives the full persisted wrapped tevent, and `ITeventModifier.Replace`/`InsertBefore` take complete wrapped replacements - the migration author supplies the wrapper, so publisher identity is rewritten as deliberately as the tevent itself.
- `ITeventStoreTeventPublisher` is removed: the tevent store forwards its committed tevents through `ITeventPublisher` (Compze.Abstractions) — publishing's one public surface — like any other client, so the store abstractions no longer own a publishing seam.
- Completed the Aggregate -> Taggregate rename in the save-guard exceptions: `AttemptToSaveAlreadyPersistedAggregateException` -> `AttemptToAddAlreadyPersistedTaggregateException`, `AttemptToSaveEmptyAggregateException` -> `AttemptToAddEmptyTaggregateException`.

## 0.3.1-alpha

- No changes. Released to stay compatible with Compze.Teventive 0.3.1-alpha.

## 0.3.0-alpha

- Initial release of extracted project
