# Changelog

All notable changes to Compze.Teventive.TeventStore.Typermedia will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/).

## 0.128.0-alpha

- **Requires newer versions of the packages that Compze's other repositories release.** Nothing else changed in this package.
  Raise those that you reference yourself together with Compze's:
  - Compze.Tessaging 0.122.0-alpha (was 0.121.3-alpha)
- **Raise all the packages released with Compze.Tessaging at once,** since each requires those of the others that it uses at
  exactly its own version.
- **If you store data in SQL Server, MySQL or PostgreSQL, raise the SQL packages too, all together.** A mix of old and new
  can throw a `TypeLoadException` at run time, and the restore may give no warning. The changelog of the package for your
  database, such as Compze.Teventive.TeventStore.MySql, lists them.

## 0.127.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.126.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.125.0-alpha

- Requires Compze.Abstractions 0.113.0-alpha (was 0.112.0-alpha), which compares taggregates by type and id. Compze.Teventive's
  [changelog](https://github.com/mlidbom/Compze/blob/main/src/Compze.Teventive/CHANGELOG.md) describes the change.
- **Requires Compze.Tessaging 0.121.3-alpha (was 0.121.0-alpha).** Compze.Tessaging's
  [changelog](https://github.com/mlidbom/Compze.Tessaging/blob/main/src/Compze.Tessaging/CHANGELOG.md) describes the bugs it
  fixes, in connecting endpoints and in publishing tevents to other endpoints. Two changes may need something from you:
  - **The texts of its exceptions and log messages are reworded.** If your code, your tests or a log monitor look for one,
    check it.
  - **Publishing a tevent to other endpoints can require a type mapping that it didn't require before.** The exception names
    the type to map.
- **Raise all the packages released with Compze.Tessaging at once,** since each requires those of the others that it uses at
  exactly its own version.

## 0.124.0-alpha

- **`TeventStoreRegistrationBuilder.HandleTaggregate` takes a registration too,** for a taggregate class whose constructor takes
  services of the container: `HandleTaggregate<Invoice, IInvoiceTevent>(TrackedTransient.For<Invoice>().CreatedBy((TaggregateDependencies
  dependencies, TaxRates taxRates) => new Invoice(dependencies, taxRates)))`.

## 0.123.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.122.0-alpha

- **Requires Compze.Tessaging 0.121.0-alpha (was 0.120.0-alpha).** Nothing else changed in this package.
- **Upgrade all of an application's processes together.** Compze.Tessaging 0.121.0-alpha changes what the processes send each
  other, so a process that has it can't call one that has 0.120.0-alpha or earlier, nor be called by it. Such a call fails
  with a `TessageNotExecutedException`, and exactly-once tessages wait in the outbox. What is stored is unchanged, and so
  is Compze.Tessaging's public API.
- **An endpoint that stops normally no longer loses any call.** A tommand posted just as another endpoint finished its stop
  could fail with a `TessageOutcomeUnknownException`. Now the endpoint finishes and answers what had arrived when its stop
  began, and every later call waits for its next process.
  [Calls during a restart](https://compze.net/docs/tessaging/readiness-and-waiting-sends.html#calls-during-a-restart) says
  what a caller can rely on, and Compze.Tessaging's
  [changelog](https://github.com/mlidbom/Compze.Tessaging/blob/main/src/Compze.Tessaging/CHANGELOG.md) has the details.
- **Raise all the packages released with Compze.Tessaging at once,** since each requires those of the others that it
  uses at exactly its own version: Compze.Tessaging, Compze.Tessaging.Abstractions, Compze.Tessaging.MicrosoftSql,
  Compze.Tessaging.MySql, Compze.Tessaging.PostgreSql, Compze.Tessaging.Hosting.Testing, Compze.Hosting and
  Compze.Hosting.Testing.

## 0.121.0-alpha

- **Requires newer versions of the packages that Compze's other repositories release.** Nothing else changed in this package.
  Raise those that you reference yourself together with Compze's:
  - Compze.DependencyInjection 0.76.0-alpha (was 0.75.0-alpha)
  - Compze.Tessaging 0.120.0-alpha (was 0.119.0-alpha)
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

- **Requires Compze.Tessaging 0.119.0-alpha (was 0.118.0-alpha).** Nothing else changed in this package.
- **Compze.Tessaging 0.119.0-alpha has a breaking change that the compiler doesn't point out:** a tuery or typermedia
  tommand whose endpoint is known but down throws the new `HandlerUnavailableException`, where it threw a
  `NoHandlerForTypermediaTypeException`. If your code catches `NoHandlerForTypermediaTypeException` because an endpoint
  can be down, catch `HandlerUnavailableException` too. You need both, since a caller that has never discovered the
  endpoint still gets the first. Compze.Tessaging's
  [changelog](https://github.com/mlidbom/Compze.Tessaging/blob/main/src/Compze.Tessaging/CHANGELOG.md) has the details.
- **Raise all the packages released with Compze.Tessaging at once,** since each requires those of the others that it
  uses at exactly its own version: Compze.Tessaging, Compze.Tessaging.Abstractions, Compze.Tessaging.MicrosoftSql,
  Compze.Tessaging.MySql, Compze.Tessaging.PostgreSql, Compze.Tessaging.Hosting.Testing, Compze.Hosting and
  Compze.Hosting.Testing.

## 0.119.0-alpha

- **Requires Compze.Tessaging 0.118.0-alpha (was 0.117.0-alpha).** Nothing else changed in this package.
- **Compze.Tessaging 0.118.0-alpha has breaking changes, above all if you use a `TypermediaClient`:** it finds the
  endpoints that it calls through a registry, and waits for them. Its
  [changelog](https://github.com/mlidbom/Compze.Tessaging/blob/main/src/Compze.Tessaging/CHANGELOG.md) says what to
  change in your code.
- **Raise all the packages released with Compze.Tessaging at once,** since each requires those of the others that it
  uses at exactly its own version: Compze.Tessaging, Compze.Tessaging.Abstractions, Compze.Tessaging.MicrosoftSql,
  Compze.Tessaging.MySql, Compze.Tessaging.PostgreSql, Compze.Tessaging.Hosting.Testing, Compze.Hosting and
  Compze.Hosting.Testing.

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
  - Compze.TypeIdentifiers.DependencyInjection 0.71.0-alpha (was 0.70.1-alpha)
  - Compze.Tessaging 0.117.0-alpha (was 0.116.0-alpha)
  - Compze.Abstractions 0.112.0-alpha (was 0.111.0-alpha)
- **Raise these at the same time if you use them.** Most require one exact version of another package, so a mix of old and new gives
  the warning NU1608, that a package version is outside of what another package accepts:
  - Compze.Threading.Interprocess 0.34.0-alpha, which requires exactly Compze.Threading 0.33.0
  - The packages released with Compze.Tessaging, all at 0.117.0-alpha: Compze.Tessaging.MicrosoftSql,
    Compze.Tessaging.MySql, Compze.Tessaging.PostgreSql, Compze.Tessaging.Hosting.Testing, Compze.Hosting and
    Compze.Hosting.Testing
  - Compze.DependencyInjection.Autofac or Compze.DependencyInjection.Microsoft 0.75.0-alpha, which require exactly
    Compze.DependencyInjection 0.75.0-alpha

## 0.117.0-alpha

- **Compze.Tessaging has versions of its own now.** It is released from [Compze.Tessaging](https://github.com/mlidbom/Compze.Tessaging), with the other
  Compze.Tessaging.* packages, Compze.Hosting and Compze.Hosting.Testing, and no longer with Compze. This package requires it at 0.116.0-alpha or
  later, where it required exactly its own version. Nothing changes in your code: the package ids and namespaces stay. If one version in
  your build sets all of Compze's packages, give those packages a version of their own.

## 0.116.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.115.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.114.0-alpha

- **Requires Compze.Infrastructure's packages at the versions that are built on Compze.Internals.Contracts,** the only change in
  them. Raise those that you pin together with Compze's:
  - Compze.Abstractions 0.111.0-alpha (was 0.110.0-alpha)

## 0.113.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.112.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.111.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.110.0-alpha

- Requires Compze.Abstractions 0.110.0-alpha, which Compze.Infrastructure releases from now on, with
  its code unchanged. Compze.Teventive's changelog says how to raise it.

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

- **Breaking: `TeventStoreApi`'s tueries and tommand are named for their kind.** Code that names the types renames them.
  Code that only calls the methods that create them, such as `Tueries.GetForUpdate`, compiles unchanged. Stored type ids
  are unchanged.
  - `TeventStoreApi.TueryApi.TaggregateLink` is `GetTaggregateForUpdateTuery`: it gets the taggregate for update.
  - `TeventStoreApi.TueryApi`: `GetTaggregateTuery`, `GetTaggregateHistoryTuery` and
    `GetReadOnlyCopyOfTaggregateVersionTuery`, where each lacked `Tuery`.
  - `TeventStoreApi.TommandApi.CreateTaggregate` is `CreateTaggregateTommand`.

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
- **Renamed for the spelling `ReadOnly`, as in .NET's `IReadOnlyList`, with no change in behavior:** the tuery
  `TeventStoreApi.TueryApi.GetReadonlyCopyOfTaggregateVersion<TTaggregate>` →
  `GetReadOnlyCopyOfTaggregateVersion<TTaggregate>`. It is a strictly local tuery, never stored or sent.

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

- No changes of its own: every release publishes all of Compze's packages.

## 0.72.0-alpha

- Requires Compze.DependencyInjection 0.69.2-alpha, up from 0.69.1-alpha, so a synchronous scope can finish
  after its container closes.

## 0.71.0-alpha

- **Requires newer patch versions of other Compze packages:** Compze.TypeIdentifiers.DependencyInjection 0.70.1-alpha (was 0.70.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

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

## 0.11.1-alpha

- **Built against Compze.Teventive's gets for update that take a cancellation token:** `TueryApi.GetForUpdate` calls `ITaggregateStoreUpdater.GetForUpdate`, whose signature changed, so this version requires the Compze.Teventive that has it. Nothing a consumer of this package sees changed.
- **Requires newer minor versions of other Compze packages:** Compze.Teventive 0.26.0-alpha (was 0.25.0-alpha), Compze.Teventive.TeventStore 0.20.0-alpha (was 0.19.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.11.0-alpha

- **Breaking: `TueryApi.GetHistory<TTevent>` of an id whose history is another taggregate class's gives no tevents,** as for an id the store keeps no history of, where enumerating what it gave threw an `InvalidCastException`.
- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.14.0-alpha (was 0.12.0-alpha), Compze.DependencyInjection 0.21.0-alpha (was 0.17.0-alpha), Compze.Tessaging 0.47.0-alpha (was 0.34.0-alpha), Compze.Teventive 0.25.0-alpha (was 0.17.0-alpha), Compze.Teventive.TeventStore 0.19.0-alpha (was 0.15.0-alpha), Compze.Teventive.TeventStore.Abstractions 0.14.0-alpha (was 0.13.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.10.0-alpha

- **Breaking: `HandleTaggregate<TTaggregate, TTevent>` takes the factory of empty instances the tevent store declares the class with,** handed the container's `TaggregateDependencies`: `HandleTaggregate<User, IUserTevent>(dependencies => new User(dependencies))`.
- **Breaking: `TommandApi.Add(taggregate)` becomes `TommandApi.Create<TTaggregate>()`,** a tommand whose result is a new, empty taggregate that the unit of work holds, as `ITaggregateStoreUpdater.Create` gives.
- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.12.0-alpha (was 0.8.0-alpha), Compze.DependencyInjection 0.17.0-alpha (was 0.13.0-alpha), Compze.Tessaging 0.34.0-alpha (was 0.19.0-alpha), Compze.Teventive 0.17.0-alpha (was 0.12.0-alpha), Compze.Teventive.TeventStore 0.15.0-alpha (was 0.11.1-alpha), Compze.Teventive.TeventStore.Abstractions 0.13.0-alpha (was 0.10.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.9.0-alpha

- **Breaking:** `TeventStoreApi.RegisterHandlersForTaggregate` takes `ITypermediaHandlerRegistrar`. It can still be passed directly to `RegisterTypermediaHandlers`.
- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.8.0-alpha (was 0.6.0-alpha), Compze.Tessaging 0.19.0-alpha (was 0.17.0-alpha), Compze.Teventive 0.12.0-alpha (was 0.11.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.8.0-alpha

- **The ids its tueries and tommands take and return are `EntityId`s,** as `TaggregateId` is gone from Compze.Abstractions.
- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.6.0-alpha (was 0.5.2-alpha), Compze.DependencyInjection 0.13.0-alpha (was 0.12.0-alpha), Compze.Tessaging 0.17.0-alpha (was 0.16.0-alpha), Compze.Teventive 0.11.0-alpha (was 0.10.0-alpha), Compze.Teventive.TeventStore 0.11.0-alpha (was 0.10.0-alpha), Compze.Teventive.TeventStore.Abstractions 0.10.0-alpha (was 0.9.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.7.0-alpha

- **Internal: `RegisterTeventStore` no longer passes the endpoint's connection string name to `TeventStore`,** which no longer takes one.
- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.5.2-alpha (was 0.4.0-alpha), Compze.DependencyInjection 0.12.0-alpha (was 0.10.0-alpha), Compze.Tessaging 0.16.0-alpha (was 0.10.0-alpha), Compze.Teventive 0.10.0-alpha (was 0.7.0-alpha), Compze.Teventive.TeventStore 0.10.0-alpha (was 0.7.0-alpha), Compze.Teventive.TeventStore.Abstractions 0.9.0-alpha (was 0.7.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.6.0-alpha

- **Changed without a signature changing:** the `GetForUpdate` tuery and the `Add` tommand change taggregates through Compze.Teventive's `ITaggregateStoreUpdater`, so they need a unit of work that `ExecuteUnitOfWork` began, as Compze.Teventive.TeventStore's changelog says.
- The tevent store's typermedia API constrains its taggregates to `ITaggregate<ITaggregateTeventWithIdentity>`, and `HandleTaggregate` its tevent type to `ITaggregateTeventWithIdentity`.
- **`HandleTaggregate` also declares that the tevent store keeps the class.** Its handlers use Compze.Teventive's `ITaggregateStoreUpdater` and `ITaggregateStoreReader`: the `GetForUpdate` tuery gets the taggregate in the caller's unit of work, which gets the instance it already holds, if it holds one.
- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.10.0-alpha (was 0.9.0-alpha), Compze.Tessaging 0.10.0-alpha (was 0.9.0-alpha), Compze.Teventive 0.7.0-alpha (was 0.6.0-alpha), Compze.Teventive.TeventStore 0.7.0-alpha (was 0.6.0-alpha), Compze.Teventive.TeventStore.Abstractions 0.7.0-alpha (was 0.6.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.5.0-alpha

- **Targets .NET 11 (`net11.0`) instead of .NET 10, and is compiled with runtime async:** the runtime, instead of state machines the compiler generates, suspends and resumes its async methods, so live stack traces show the real call chain. An application that uses this version must target .NET 11.
- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.4.0-alpha (was 0.3.0-alpha), Compze.DependencyInjection 0.9.0-alpha (was 0.8.0-alpha), Compze.Tessaging 0.9.0-alpha (was 0.5.0-alpha), Compze.Teventive 0.6.0-alpha (was 0.5.0-alpha), Compze.Teventive.TeventStore 0.6.0-alpha (was 0.5.0-alpha), Compze.Teventive.TeventStore.Abstractions 0.6.0-alpha (was 0.5.0-alpha), Compze.TypeIdentifiers.DependencyInjection 0.2.0-alpha (was 0.1.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.4.0-alpha

- **`RegisterTeventStore()` extends `ExactlyOnceEndpointBuilder`**, not the deleted `IEndpointBuilder`: a tevent store belongs to an endpoint whose delivery is exactly-once, and the compiler says so now.
- `RegisterHandlersForTaggregate<TTaggregate, TTevent>` takes the plain `TypermediaHandlerRegistrar`. The store declares through the typermedia surface alone — every store tessage is navigated — and the dependency-injection-supporting registrar wrapper it used to take is gone.
- The visibility sweep reaches this package: non-public machinery moves below `_internal`/`_private` namespace sections — the markers that replaced the old `Internal`/`Private` spelling — and types and members are narrowed to the least visibility that compiles.

## 0.3.0-alpha

- The namespaces caught up with the package rename: `Compze.Tessaging.Teventive.TeventStore.Typermedia` is now `Compze.Teventive.TeventStore.Typermedia` — the namespaces this package's name has promised all along.
- Released against Compze.Teventive 0.4.0-alpha and Compze.Teventive.TeventStore 0.4.0-alpha (the wrapped-tevent store currency).

## 0.2.1-alpha

- No changes. Released to stay compatible with Compze.Teventive 0.3.1-alpha and Compze.Teventive.TeventStore 0.3.1-alpha.

## 0.2.0-alpha

- Initial pre-release
