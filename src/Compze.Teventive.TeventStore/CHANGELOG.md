# Changelog

All notable changes to Compze.Teventive.TeventStore will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/).

## 0.128.0-alpha

- **Requires newer versions of the packages that Compze's other repositories release.** Nothing else changed in this package.
  Raise those that you reference yourself together with Compze's:
  - Compze.Internals.Logging 0.79.0-alpha (was 0.78.0-alpha)
  - Compze.Internals.TransactionsBX 0.83.0-alpha (was 0.82.0-alpha)
  - Compze.Tessaging.Abstractions 0.122.0-alpha (was 0.121.3-alpha)
- **If your own code uses Compze.Internals.Logging or Compze.Internals.TransactionsBX,** rebuild it. Some of their extension
  classes have new names, so an assembly that was built with an earlier version can throw a `TypeLoadException` at run time.
  Its source needs a change only where it names one of them. The changelogs of
  [Compze.Internals.Logging](https://github.com/mlidbom/Compze.Infrastructure/blob/main/src/Compze.Internals.Logging/CHANGELOG.md)
  and
  [Compze.Internals.TransactionsBX](https://github.com/mlidbom/Compze.Infrastructure/blob/main/src/Compze.Internals.TransactionsBX/CHANGELOG.md)
  list them.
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

- **A `SelfGeneratingQueryModel` and its entities are compared by type and id, no longer by reference:** by `Equals`, `==`,
  sets, dictionaries and `Contains`. If your code relies on two instances being different, use `ReferenceEquals`. An instance
  that has not yet applied its created tevent has no id, and equals only itself: comparing it with another instance of its
  type, or getting its hash code, throws.
- **Fixed: a unit of work didn't say why it rolled back when the first publish on a new taggregate had failed,** and the code
  had caught the exception. The message was only `_id._assert().NotNull()`. Now it says that a publish failed, and on which
  class.
- **Requires Compze.Tessaging.Abstractions 0.121.3-alpha (was 0.121.0-alpha).** Compze.Tessaging's
  [changelog](https://github.com/mlidbom/Compze.Tessaging/blob/main/src/Compze.Tessaging/CHANGELOG.md) describes the bugs it
  fixes, in connecting endpoints and in publishing tevents to other endpoints. Two changes may need something from you:
  - **The texts of its exceptions and log messages are reworded.** If your code, your tests or a log monitor look for one,
    check it.
  - **Publishing a tevent to other endpoints can require a type mapping that it didn't require before.** The exception names
    the type to map.
- **Raise all the packages released with Compze.Tessaging at once,** since each requires those of the others that it uses at
  exactly its own version.

## 0.124.0-alpha

- **A taggregate class can take services of the container in its constructor,** as many as it needs, as in the memory image
  state store. Declare it with a registration: `store.Taggregate(TrackedTransient.For<Invoice>().CreatedBy((TaggregateDependencies
  dependencies, TaxRates taxRates) => new Invoice(dependencies, taxRates)))`. The services must be singletons, the
  registration a `TrackedTransient`, and the class not `IDisposable` or `IAsyncDisposable`. A class declared with a factory
  works as before, and what is stored is unchanged.
- **A taggregate can thereby read other taggregates,** by taking the `ITaggregateStoreReader` and holding an
  `ITaggregateReference`. [A taggregate that reads another](https://compze.net/Compze/Teventive/Taggregates/_docs/the-tevent-store.html#a-taggregate-that-reads-another)
  says what that means in the tevent store, which builds a taggregate from its history each time it is read.

## 0.123.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.122.0-alpha

- **Requires Compze.Tessaging.Abstractions 0.121.0-alpha (was 0.120.0-alpha).** Nothing else changed in this package.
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
  - Compze.Internals.TransactionsBX 0.82.0-alpha (was 0.81.0-alpha)
  - Compze.Tessaging.Abstractions 0.120.0-alpha (was 0.119.0-alpha)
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

- **Requires Compze.Tessaging.Abstractions 0.119.0-alpha (was 0.118.0-alpha).** Nothing else changed in this package.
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

- **Requires Compze.Tessaging.Abstractions 0.118.0-alpha (was 0.117.0-alpha).** Nothing else changed in this package.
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
  - Compze.Threading 0.33.0 (was 0.32.1)
  - Compze.DependencyInjection 0.75.0-alpha (was 0.74.0-alpha)
  - Compze.TypeIdentifiers.DependencyInjection 0.71.0-alpha (was 0.70.1-alpha)
  - Compze.Internals.TypeIdentifiers.Interning 0.76.0-alpha (was 0.75.0-alpha)
  - Compze.Tessaging.Abstractions 0.117.0-alpha (was 0.116.0-alpha)
  - Compze.Internals.Logging 0.78.0-alpha (was 0.77.0-alpha)
  - Compze.Internals.Serialization 0.117.0-alpha (was 0.116.0-alpha)
  - Compze.Internals.SystemBX 0.112.0-alpha (was 0.111.0-alpha)
  - Compze.Internals.TransactionsBX 0.81.0-alpha (was 0.80.0-alpha)
- **Raise these at the same time if you use them.** Most require one exact version of another package, so a mix of old and new gives
  the warning NU1608, that a package version is outside of what another package accepts:
  - Compze.Threading.Interprocess 0.34.0-alpha, which requires exactly Compze.Threading 0.33.0
  - Compze.Tessaging and the packages released with it, all at 0.117.0-alpha: Compze.Tessaging.MicrosoftSql,
    Compze.Tessaging.MySql, Compze.Tessaging.PostgreSql, Compze.Tessaging.Hosting.Testing, Compze.Hosting and
    Compze.Hosting.Testing
  - Compze.DependencyInjection.Autofac or Compze.DependencyInjection.Microsoft 0.75.0-alpha, which require exactly
    Compze.DependencyInjection 0.75.0-alpha

## 0.117.0-alpha

- **Compze.Tessaging.Abstractions has versions of its own now.** It is released from [Compze.Tessaging](https://github.com/mlidbom/Compze.Tessaging), with the other
  Compze.Tessaging.* packages, Compze.Hosting and Compze.Hosting.Testing, and no longer with Compze. This package requires it at 0.116.0-alpha or
  later, where it required exactly its own version. Nothing changes in your code: the package ids and namespaces stay. If one version in
  your build sets all of Compze's packages, give those packages a version of their own.

## 0.116.0-alpha

- **The package Compze.Teventive.TeventStore.Testing is gone:** Compze.Serialization.Testing replaces it. It lists a tevent with `Sample(tevent)`. Its last release is 0.115.0-alpha. The
  [changelog of Compze.Serialization.Testing](https://github.com/mlidbom/Compze.Infrastructure/blob/main/src/Compze.Serialization.Testing/CHANGELOG.md)
  says how to upgrade. The samples you have stored still read back.
- **Requires Compze.Internals.Serialization 0.116.0-alpha (was 0.81.0-alpha).** Raise the two together where you pin both: a mix fails.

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
  - Compze.Internals.Logging 0.77.0-alpha (was 0.76.0-alpha)
  - Compze.Internals.Serialization 0.81.0-alpha (was 0.80.0-alpha)
  - Compze.Internals.SystemBX 0.111.0-alpha (was 0.110.0-alpha)
  - Compze.Internals.TransactionsBX 0.80.0-alpha (was 0.79.0-alpha)

## 0.113.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.112.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.111.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.110.0-alpha

- Requires Compze.Internals.SystemBX 0.110.0-alpha, which Compze.Infrastructure releases from now on, with
  its code unchanged. Compze.Teventive's changelog says how to raise it.

## 0.109.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.108.0-alpha

- **No longer depends on Compze.DocumentDb,** of which it used one small cache. An application that uses the document db, and got its
  package only through this one, must reference Compze.DocumentDb itself.
- **Fixed: `QueryModelGeneratingQueryModelReader` threw when a query model was requested a second time as a base class of its class.**
  It now returns the model it generated the first time, as it does for a model requested as its own class.
- **Depends on Compze.Tessaging.Abstractions instead of Compze.Tessaging,** which it used nothing of. The store still publishes its
  taggregates' tevents through Tessaging, which the application composes. An application that got the Compze.Tessaging package only
  through this one must reference it itself.

## 0.107.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.106.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.105.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.104.0-alpha

- Requires Compze.SerializedData 0.4.0-alpha (was 0.3.0-alpha), whose `ISerializedDataMigrator` fails when the database records the
  version of an assembly that the migration's container doesn't map.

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

- **Requires Compze.Internals.Serialization at 0.80.0-alpha and Compze.SerializedData at 0.2.0-alpha, breaking releases
  of theirs.** Raise them together with Compze and the Compze.Internals.Sql packages at 0.82.0-alpha.
  Code that reads stored JSON directly renames its calls: `IStoredJson.DescribeLosses`, `IStoredJson.GetStoredMembers` and
  `IStoredJson.For`, the named argument `isNoneType`, `StoredMember.HasValue` and `StoredMember.FullName`,
  `SerializedDataVersions.GetVersion`, and `SourceVersions` and `TargetVersions` on `SerializedDataMigrationResult`.
  The stored JSON's format is unchanged.
  See the [Compze.Internals.Serialization changelog](https://github.com/mlidbom/Compze.Infrastructure/blob/Compze.Internals.Serialization/v0.80.0-alpha/src/Compze.Internals.Serialization/CHANGELOG.md#0800-alpha).

## 0.95.0-alpha

- **Requires the type id interner at 0.74.0-alpha, a breaking release of its, on Compze.TypeIdentifiers 0.73.0-alpha.**
  Raise its SQL backends to 0.73.0-alpha with it: an earlier backend fails at run time with the new interner.
  Code that calls the interner directly renames its calls: `ITypeIdInterner.GetInternedIds`,
  `ITypeIdInterner.GetLoadedInternedIds` and `IInternerWriteSession.FindCurrentName`. An assembly that declares its type
  mapper exhaustive writes `IsExhaustive = true` where it wrote `MapsEveryTypeThatCanBeAValue = true`. Stored ids and
  the interner's tables are unchanged.
  See the [interner's changelog](https://github.com/mlidbom/Compze.TypeIdentifiers/blob/Compze.Internals.TypeIdentifiers.Interning/v0.74.0-alpha/src/Compze.Internals.TypeIdentifiers.Interning/CHANGELOG.md#0740-alpha).

## 0.94.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.93.0-alpha

- **Renamed for standard terms, with no change in behavior.** Replace each sname on the left with the one on the right:
  - `TeventStoreRegistrar.TeventStoreForFlexibleTesting(migrations, declare)` →
    `TeventStoreWithMigrations(getMigrations, declare)`. It is the registration for a tevent store with tevent
    migrations, in an application as in a specification.
  - `SelfGeneratingQueryModel.HandlesTevent(tevent)` → `CanApplyTevent(tevent)`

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

- **Exception, log and diagnostic messages say the standard terms,** as the documentation now does: "stores" and
  "persists" for "keeps", "handling attempt" for "try", "rejects" for "refuses", "requests" for "asks", "responds" for
  "answers", "timeout" for "patience", "handover" for "hand-over". A specification that asserts on a message's text
  needs the new words. No behavior changed.

## 0.87.1-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.87.0-alpha

- **Upgrade pinned dependencies with Compze.** Earlier Compze builds can fail at run time with the
  new packages because four members of `TypeIdentifiers.ITypeMap` were renamed and `ITypeMapCE.AssembliesOfItsTypes()`
  was removed. Recompile with Compze.TypeIdentifiers 0.72.0-alpha, Compze.Internals.TypeIdentifiers.Interning 0.73.0-alpha,
  Compze.Internals.Serialization 0.79.0-alpha and the Compze.Internals.Sql and Compze.Sql packages at 0.80.0-alpha.
- **The serializer now honours renames and removals in an assembly in the type map even when its mapper maps
  no types.** It previously rejected those declarations.
- **Check stored data before migrating.** If the database has no recorded version for such an assembly, migration
  reads its data as version 0. Reading newer data as version 0 can silently change values. Verify the source
  version and, if it is newer, record it in the database before migrating.

## 0.86.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.85.0-alpha

- **Depends on Compze.Internals.TypeIdentifiers.Interning directly,** which it had through Compze.DocumentDb: the migration of its
  stored tevents resolves their interned types.

## 0.84.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.83.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.82.0-alpha

- **Requires Compze.Internals.Serialization 0.78.0-alpha (was 0.77.0-alpha), and Compze.SerializedData 0.1.0-alpha, a new
  dependency:** what an application declares about its serialized data. The store's serializer refuses an invalid
  declaration, made with Compze.SerializedData's attributes, as it first serializes the type, with a message that says
  what to correct, and otherwise serializes as before: the declarations take effect only in a migration, which a later
  release brings.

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

- **Breaking: the store serializes its tevents with nothing declared.** Delete `SystemTextJsonTeventStoreSerializer()` from
  your container's composition: it is gone.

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

## 0.24.2-alpha

- Uses Compze.Threading 0.30.0, which supports choosing a clock for condition waits.
- **Requires newer minor versions of other Compze packages:** Compze.Tessaging 0.61.0-alpha (was 0.57.2-alpha), Compze.Threading 0.30.0 (was 0.29.0). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive 0.32.2-alpha (was 0.32.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.24.1-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive 0.32.1-alpha (was 0.32.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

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
- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.25.0-alpha (was 0.24.0-alpha), Compze.DocumentDb 0.15.0-alpha (was 0.14.0-alpha), Compze.Internals.Logging 0.14.0-alpha (was 0.13.0-alpha), Compze.Tessaging 0.57.0-alpha (was 0.55.1-alpha), Compze.Threading 0.29.0 (was 0.28.0), Compze.Underscore 0.8.0 (was 0.7.0). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive 0.32.0-alpha (was 0.31.2-alpha), Compze.Teventive.TeventStore.Abstractions 0.16.0-alpha (was 0.15.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.23.4-alpha

- **Requires newer minor versions of other Compze packages:** Compze.Tessaging 0.55.1-alpha (was 0.53.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive 0.31.2-alpha (was 0.31.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.23.3-alpha

- **Requires newer minor versions of other Compze packages:** Compze.Tessaging 0.53.0-alpha (was 0.52.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive 0.31.1-alpha (was 0.31.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.23.2-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive 0.31.0-alpha (was 0.30.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.23.1-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive 0.30.1-alpha (was 0.30.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.23.0-alpha

- Compze.Threading now releases independently of Compze.Threading.Interprocess. If you also use Interprocess, pair its 0.28.0-alpha release with Threading 0.28.0.
- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.24.0-alpha (was 0.23.0-alpha), Compze.DocumentDb 0.14.0-alpha (was 0.13.0-alpha), Compze.Internals.Logging 0.13.0-alpha (was 0.12.0-alpha), Compze.Internals.SystemCE 0.36.0-internal (was 0.35.0-internal), Compze.Tessaging 0.52.0-alpha (was 0.51.0-alpha), Compze.Threading 0.28.0 (was 0.27.0-alpha), Compze.Underscore 0.7.0 (was 0.6.1-beta). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive 0.30.0-alpha (was 0.29.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.22.0-alpha

- **An assertion that passes no longer builds anything of its failure message.** Those whose messages hold values built the
  message's closure on every call, also when the assertion passed; they now take Compze.Contracts 0.8.0's interpolated message,
  which is formatted only when the assertion fails. The exceptions and their messages are as before.
- **Requires newer minor versions of other Compze packages:** Compze.Contracts 0.8.0 (was 0.7.3), Compze.DependencyInjection 0.23.0-alpha (was 0.22.0-alpha), Compze.DocumentDb 0.13.0-alpha (was 0.12.0-alpha), Compze.Internals.Logging 0.12.0-alpha (was 0.11.2-alpha), Compze.Internals.SystemCE 0.35.0-internal (was 0.34.0-internal), Compze.Tessaging 0.51.0-alpha (was 0.50.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive 0.29.0-alpha (was 0.28.1-alpha), Compze.Teventive.TeventStore.Abstractions 0.15.0-alpha (was 0.14.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.21.1-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive 0.28.1-alpha (was 0.28.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.21.0-alpha

- **Built against the Threading family 0.27.0-alpha,** released from [mlidbom/Compze.Utilities](https://github.com/mlidbom/Compze.Utilities). Nothing a consumer of this package sees changed.
- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.22.0-alpha (was 0.21.0-alpha), Compze.DocumentDb 0.12.0-alpha (was 0.11.1-alpha), Compze.Internals.SystemCE 0.34.0-internal (was 0.33.0-internal), Compze.Tessaging 0.50.0-alpha (was 0.49.0-alpha), Compze.Threading 0.27.0-alpha (was 0.26.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive 0.28.0-alpha (was 0.27.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.20.4-alpha

- **Requires newer minor versions of other Compze packages:** Compze.Tessaging 0.49.0-alpha (was 0.48.5-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive 0.27.1-alpha (was 0.27.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.20.3-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive 0.27.0-alpha (was 0.26.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.20.2-alpha

- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.33.0-internal (was 0.32.0-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive 0.26.2-alpha (was 0.26.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.20.1-alpha

- **Requires newer minor versions of other Compze packages:** Compze.Tessaging 0.48.0-alpha (was 0.47.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive 0.26.1-alpha (was 0.26.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.20.0-alpha

- **A get for update stops waiting for the taggregate's lock in the database when the caller's token is cancelled,** as Compze.Teventive's taggregate stores now promise, with an `OperationCanceledException` that carries the token, on SQL Server, PostgreSQL and MySQL.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive 0.26.0-alpha (was 0.25.0-alpha), Compze.Teventive.TeventStore.Abstractions 0.14.1-alpha (was 0.14.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.19.0-alpha

- **Breaking: a typed lookup of an id whose history is another class's finds nothing, where it threw,** as Compze.Teventive's taggregate stores now promise: `Get`, `TryGet`, `GetForUpdate`, `TryGetForUpdate` and their async forms, a reference's `Current`, and `ITeventStoreReader.GetReadonlyCopyOfVersion`, which throws the `ArgumentOutOfRangeException` of an absent taggregate.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.32.0-internal (was 0.30.0-internal), Compze.Tessaging 0.47.0-alpha (was 0.46.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive 0.25.0-alpha (was 0.24.0-alpha), Compze.Teventive.TeventStore.Abstractions 0.14.0-alpha (was 0.13.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.18.0-alpha

- **Built against the Threading family 0.26.0-alpha,** released from [mlidbom/Compze.Utilities](https://github.com/mlidbom/Compze.Utilities). Nothing a consumer of this package sees changed.
- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.21.0-alpha (was 0.20.1-alpha), Compze.DocumentDb 0.11.0-alpha (was 0.10.2-alpha), Compze.Internals.SystemCE 0.30.0-internal (was 0.29.0-internal), Compze.Tessaging 0.46.0-alpha (was 0.44.1-alpha), Compze.Threading 0.26.0-alpha (was 0.24.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive 0.24.0-alpha (was 0.23.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.17.8-alpha

- **Built against Compze.SystemCE 0.1.0-beta,** released from [mlidbom/Compze.Utilities](https://github.com/mlidbom/Compze.Utilities), where the conveniences of Compze.Internals.SystemCE that it uses moved. Nothing a consumer of this package sees changed.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.29.0-internal (was 0.28.0-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive 0.23.2-alpha (was 0.23.1-alpha), Compze.Teventive.TeventStore.Abstractions 0.13.2-alpha (was 0.13.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.17.7-alpha

- **Requires newer minor versions of other Compze packages:** Compze.Tessaging 0.44.0-alpha (was 0.43.1-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive 0.23.1-alpha (was 0.23.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.17.6-alpha

- **Requires newer minor versions of other Compze packages:** Compze.Tessaging 0.43.1-alpha (was 0.41.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive 0.23.0-alpha (was 0.22.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.17.5-alpha

- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.20.0-alpha (was 0.19.1-alpha), Compze.Internals.SystemCE 0.28.0-internal (was 0.26.0-internal), Compze.Tessaging 0.41.0-alpha (was 0.40.3-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive 0.22.2-alpha (was 0.22.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.17.4-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive 0.22.1-alpha (was 0.22.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.17.3-alpha

- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.26.0-internal (was 0.25.0-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive 0.22.0-alpha (was 0.21.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.17.2-alpha

- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.25.0-internal (was 0.24.0-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive 0.21.0-alpha (was 0.20.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.17.1-alpha

- Internal: a migration with a refactoring type it doesn't know fails with an exception that names the type. Nothing changes for consumers.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.24.0-internal (was 0.22.0-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive 0.20.1-alpha (was 0.20.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.17.0-alpha

- **Built against the Threading family 0.24.0-alpha,** released from [mlidbom/Compze.Utilities](https://github.com/mlidbom/Compze.Utilities). Nothing a consumer of this package sees changed.
- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.19.0-alpha (was 0.18.0-alpha), Compze.DocumentDb 0.10.0-alpha (was 0.9.0-alpha), Compze.Internals.SystemCE 0.22.0-internal (was 0.21.1-internal), Compze.Tessaging 0.40.0-alpha (was 0.38.0-alpha), Compze.Threading 0.24.0-alpha (was 0.20.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive 0.20.0-alpha (was 0.19.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.16.1-alpha

- **Requires newer minor versions of other Compze packages:** Compze.Tessaging 0.38.0-alpha (was 0.37.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive 0.19.0-alpha (was 0.18.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.16.0-alpha

- **`ITeventStore.PersistMigrations` runs a taggregate's migrations again only when the database chose their transaction as a deadlock's victim, which it tells by the database's own error code,** up to five times. Before, it ran them again after any failure whose message contained "timeout" or "deadlock", such as a migration's own exception or a timeout of Compze's, and missed a deadlock a server reported in another language.
- **Requires newer minor versions of other Compze packages:** Compze.Tessaging 0.37.0-alpha (was 0.36.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.TeventStore.Abstractions 0.13.1-alpha (was 0.13.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.15.2-alpha

- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.18.0-alpha (was 0.17.1-alpha), Compze.Tessaging 0.36.0-alpha (was 0.34.1-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive 0.18.1-alpha (was 0.18.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.15.1-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive 0.18.0-alpha (was 0.17.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.15.0-alpha

- **Breaking: a class the store keeps is declared with a factory of empty instances, handed the container's `TaggregateDependencies`:** `store.Taggregate(dependencies => new User(dependencies))`, not `store.Taggregate<User>()`. The store builds every instance through it, those it applies a history to and those a unit of work creates, and no longer calls a parameterless constructor by reflection.
- **A unit of work creates a taggregate with `ITaggregateStoreUpdater.Create<TTaggregate>()`,** which replaces `Add`: see Compze.Teventive's changelog.
- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.17.0-alpha (was 0.16.0-alpha), Compze.DocumentDb 0.9.0-alpha (was 0.8.1-alpha), Compze.Internals.SystemCE 0.21.0-internal (was 0.20.1-internal), Compze.Tessaging 0.34.0-alpha (was 0.33.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive 0.17.0-alpha (was 0.16.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.14.2-alpha

- **Requires newer minor versions of other Compze packages:** Compze.Internals.Logging 0.11.0-alpha (was 0.10.0-alpha), Compze.Tessaging 0.33.0-alpha (was 0.32.1-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive 0.16.2-alpha (was 0.16.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.14.1-alpha

- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.16.0-alpha (was 0.15.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive 0.16.1-alpha (was 0.16.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.14.0-alpha

- **Built against the Threading family 0.20.0-alpha,** now released from [mlidbom/Compze.Utilities](https://github.com/mlidbom/Compze.Utilities), and with it Compze.Contracts 0.7.3, Compze.Unit 0.6.1-beta and Compze.Underscore 0.6.1-beta. Nothing a consumer of this package sees changed.
- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.15.0-alpha (was 0.14.1-alpha), Compze.DocumentDb 0.8.0-alpha (was 0.7.0-alpha), Compze.Internals.Logging 0.10.0-alpha (was 0.9.1-alpha), Compze.Internals.SystemCE 0.20.0-internal (was 0.19.0-internal), Compze.Tessaging 0.32.0-alpha (was 0.28.0-alpha), Compze.Threading 0.20.0-alpha (was 0.17.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive 0.16.0-alpha (was 0.15.1-alpha), Compze.Teventive.TeventStore.Abstractions 0.13.0-alpha (was 0.12.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.13.4-alpha

- **Requires newer minor versions of other Compze packages:** Compze.DocumentDb 0.7.0-alpha (was 0.6.3-alpha), Compze.Tessaging 0.28.0-alpha (was 0.27.3-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.TeventStore.Abstractions 0.12.0-alpha (was 0.11.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.13.3-alpha

- **Awaits through `caf()` from Compze.Threading,** where it moved from Compze.Internals.SystemCE. Code of yours that calls `caf()` needs `using Compze.Threading.Tasks;` once this upgrade brings the new Compze.Internals.SystemCE. Nothing else changed.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.19.0-internal (was 0.18.3-internal), Compze.Threading 0.17.0-alpha (was 0.16.3-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive 0.15.1-alpha (was 0.15.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.13.2-alpha

- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.14.0-alpha (was 0.13.0-alpha), Compze.Tessaging 0.27.0-alpha (was 0.26.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive 0.15.0-alpha (was 0.14.1-alpha), Compze.Teventive.TeventStore.Abstractions 0.11.0-alpha (was 0.10.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.13.1-alpha

- **Requires newer minor versions of other Compze packages:** Compze.Tessaging 0.26.0-alpha (was 0.23.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive 0.14.1-alpha (was 0.14.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.13.0-alpha

- **Breaking change.** A unit of work now refuses overlapping taggregate store calls before they can change a held taggregate or write its tevents. Await each call before starting another. Use `GetForUpdate` or `TryGetForUpdate` inside synchronous callbacks, including participation handlers.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive 0.14.0-alpha (was 0.13.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.12.1-alpha

- **Requires newer minor versions of other Compze packages:** Compze.DocumentDb 0.6.0-alpha (was 0.5.0-alpha), Compze.Tessaging 0.23.0-alpha (was 0.21.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive 0.13.0-alpha (was 0.12.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.12.0-alpha

- **Breaking: the classes `TeventStore` and `TeventCache` are internal.** Use the interfaces the container resolves them as, `ITeventStore` and `ITeventCache`.
- **Fixed: a unit of work that got a taggregate for update could fail with `InvalidHistoryException` when it changed it,** on every database. Another unit of work's commit, completing late, put the taggregate's older history back in the tevent cache between the read and the change, and the change was appended to that history. What a transaction saves now follows the history it read, whatever the cache gets meanwhile, `ITeventCache.Clear` included. Reads were never affected: each reads from the database the tevents stored after the history the cache holds.
- **Fixed: `ITeventStore.SaveSingleTaggregateTevents` could fail with `InvalidHistoryException` on tevents that continued a taggregate's history, in a transaction that hadn't read the taggregate,** when the tevent cache held none of its history, or an older one, though the tevents were right. Such a save now reads the taggregate's history for update first.
- **Requires newer minor versions of other Compze packages:** Compze.Tessaging 0.21.0-alpha (was 0.19.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.11.1-alpha

- **Requires newer minor versions of other Compze packages:** Compze.DocumentDb 0.5.0-alpha (was 0.4.0-alpha), Compze.Internals.SystemCE 0.18.0-internal (was 0.17.0-internal), Compze.Tessaging 0.19.0-alpha (was 0.17.0-alpha), Compze.Threading 0.16.0-alpha (was 0.15.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive 0.12.0-alpha (was 0.11.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.11.0-alpha

- **`SelfGeneratingQueryModel<…>.Entity<…>` and its removable form lose their id type parameter: a query model's entity is identified by an `EntityId`,** as the taggregate's entity it mirrors is.
- **The ids it takes and returns are `EntityId`s,** as `TaggregateId` is gone from Compze.Abstractions.
- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.13.0-alpha (was 0.12.0-alpha), Compze.DocumentDb 0.4.0-alpha (was 0.3.2-alpha), Compze.Tessaging 0.17.0-alpha (was 0.16.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive 0.11.0-alpha (was 0.10.0-alpha), Compze.Teventive.TeventStore.Abstractions 0.10.0-alpha (was 0.9.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.10.0-alpha

- **Breaking: `TeventStore` and `TeventStoreForFlexibleTesting` no longer take a `connectionName`.** It was only checked for being non-empty: the tevent store keeps its tevents in the domain database, through the unit of work's connection, whatever was passed. Drop the argument: `registrar.TeventStore(store => store.Taggregate<User>())`.
- **Breaking: `TeventStore.DeleteTaggregate` is gone,** with `ITeventStore.DeleteTaggregate`: see Compze.Teventive.TeventStore.Abstractions' changelog. To delete a taggregate, have it publish an `ITaggregateDeletedTevent`.
- **Adding a taggregate the tevent store can't add says why, in the taggregate stores' words:** a taggregate whose tevents an earlier add took, or that was got from a store, throws an `InvalidOperationException` saying so, where it said to "load it from a session". One that has published no tevent, or that the unit of work holds already, throws an `InvalidOperationException` too, as in the memory image state store, where the first threw an `Exception` and the second a dictionary's `ArgumentException`.
- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.12.0-alpha (was 0.11.1-alpha), Compze.Internals.Logging 0.9.0-alpha (was 0.8.1-alpha), Compze.Internals.SystemCE 0.17.0-internal (was 0.16.0-internal), Compze.Tessaging 0.16.0-alpha (was 0.15.2-alpha), Compze.Threading 0.15.0-alpha (was 0.14.1-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive 0.10.0-alpha (was 0.9.2-alpha), Compze.Teventive.TeventStore.Abstractions 0.9.0-alpha (was 0.8.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.9.2-alpha

- **Internal: built against Compze.Internals.SystemCE 0.16.0-internal, whose `caf()` resumes on the thread pool,** which this version requires. The version before fails at runtime against that SystemCE, whose `caf()` returns an awaitable of Compze's own.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.Logging 0.8.1-alpha (was 0.7.0-alpha), Compze.Internals.SystemCE 0.16.0-internal (was 0.14.0-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive 0.9.2-alpha (was 0.9.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.9.1-alpha

- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.11.0-alpha (was 0.10.0-alpha), Compze.Internals.SystemCE 0.14.0-internal (was 0.13.0-internal), Compze.Tessaging 0.15.0-alpha (was 0.14.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive 0.9.1-alpha (was 0.9.0-alpha or newer), Compze.Teventive.TeventStore.Abstractions 0.8.0-alpha (was 0.8.0-alpha or newer). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.9.0-alpha

- **`TeventStore.PersistMigrations` persists each taggregate's migrations in a transaction at `ReadCommitted`, as a unit of work runs,** rather than at `TransactionScope`'s default, `Serializable`, which it had used by omission since units of work moved to `ReadCommitted`. Compze.Teventive.TeventStore.PostgreSql now reads a taggregate's history for update in the transaction, and refuses a higher isolation level, at which the read would miss tevents committed while it waited for the taggregate's lock.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.13.0-internal (was 0.12.1-internal), Compze.Tessaging 0.14.0-alpha (was 0.13.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.8.0-alpha

- **Its part of `ITaggregateStoreUpdater.GetForUpdateAsync` and `TryGetForUpdateAsync`, of Compze.Teventive: it waits for the taggregate's lock in its database, and reads the taggregate's history, holding no thread.** With SQLite, the lock is the database's write gate, which a transaction now takes asynchronously as its first command is created asynchronously.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.12.1-internal (was 0.9.0-internal), Compze.Tessaging 0.13.0-alpha (was 0.10.0-alpha), Compze.Teventive 0.9.0-alpha (was 0.7.0-alpha), Compze.Teventive.TeventStore.Abstractions 0.8.0-alpha (was 0.7.0-alpha), Compze.Threading 0.14.0-alpha (was 0.12.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.7.0-alpha

- **Changed without a signature changing, so no compiler error points at it:**
  - **It keeps only the taggregate classes declared for it,** where it's composed: `TeventStore(connectionName)` compiles as before, and a taggregate of a class not declared, as with `store => store.Taggregate<User>()`, fails at its first use, naming the stores and the classes they keep.
  - **Its taggregates are changed only in a unit of work that `ExecuteUnitOfWork` began:** getting one for update, or adding one, in a transaction that a `TransactionScope` of the caller's own began throws, an `ExecuteUnitOfWork` inside such a transaction included. A unit of work's taggregates are held for the whole transaction, not for one scope: two scopes in one transaction get the same instance of a taggregate.
  - **A publish that fails rolls the unit of work back,** even if the code that published caught the exception: an applier, a participation handler or an invariant of the taggregate that threw leaves its state untrustworthy.
  - **Its taggregates' tevents are no longer delivered to other processes unless their hierarchy says so,** such as with `IExactlyOnceTevent`. Before, every taggregate tevent was an `IExactlyOnceTevent`, so in an exactly-once endpoint it reached the other endpoints that subscribed to it. See Compze.Teventive's changelog.
  - `GetReadonlyCopyOfVersion` throws when asked for a version past the taggregate's latest. Before, a version one past the latest returned the latest.
  - **A taggregate asked for as another class the store keeps throws an `InvalidOperationException` that names its id, the class asked for and the class it is,** as the memory image state store's does: `Get`, `TryGet`, `GetForUpdate`, `TryGetForUpdate` and `GetReadonlyCopyOfVersion` alike. Before, the replay of its history threw an `InvalidCastException`, which named neither the taggregate nor either class.
- **A self-generating query model routes its tevents as a taggregate does:** its class, and each of its components' and entities' classes, declares its routing once with `DeclareAppliers` and returns it from its override of `TeventAppliers`. A component's constructor, and `CreateSelfManagingCollection`, take their parent as `SelfGeneratingQueryModel<TQueryModel, TTaggregateTevent>.IParent`, which the query model and its parts are: they're passed `this`.
- Keeps only taggregates whose tevents implement `ITaggregateTeventWithIdentity`, as `Compze.Teventive.TeventStore.Abstractions` now requires.
- **Declares the taggregate classes it keeps,** where it's composed, as above: `TeventStore(connectionName, store => store.Taggregate<User>())`. The container's `ITaggregateStoreUpdater`, `ITaggregateStoreReader` and `ITaggregateStoreBulkReader` route each declared class to it. `ITaggregateStoreBulkReader.ReferencesToAll<TTaggregate>()` gives the histories whose creation tevent is a tevent of the class, and throws when another declared class's tevents are such tevents too, since a history doesn't say which class it is the history of.
- **A deleted taggregate's history is kept:** a taggregate that publishes an `ITaggregateDeletedTevent` has that tevent appended to its history, like any other, and a history that ends with one is no taggregate: `Get`, `TryGet`, `GetForUpdate` and `ITaggregateStoreBulkReader.ReferencesToAll` treat it as absent, while `GetHistory` and `GetReadonlyCopyOfVersion` still read the whole history. Before, such a taggregate went on being served, and the updater's delete erased the history. `ITeventStore.DeleteTaggregate` still erases a history, for data that must not be kept. Its id stays used: a new taggregate added with it fails.
- **`ITeventStore` is a singleton:** it keeps no state of its own. `TeventStoreForFlexibleTesting` calls its migrations function at each use, so the migrations may change while the container lives.
- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.10.0-alpha (was 0.9.0-alpha), Compze.Internals.SystemCE 0.9.0-internal (was 0.8.0-internal), Compze.Tessaging 0.10.0-alpha (was 0.9.0-alpha), Compze.Teventive 0.7.0-alpha (was 0.6.0-alpha), Compze.Teventive.TeventStore.Abstractions 0.7.0-alpha (was 0.6.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.6.0-alpha

- **Targets .NET 11 (`net11.0`) instead of .NET 10, and is compiled with runtime async:** the runtime, instead of state machines the compiler generates, suspends and resumes its async methods, so live stack traces show the real call chain. An application that uses this version must target .NET 11.
- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.9.0-alpha (was 0.8.0-alpha), Compze.DocumentDb 0.3.0-alpha (was 0.2.0-alpha), Compze.Internals.Logging 0.7.0-alpha (was 0.4.1-alpha), Compze.Internals.SystemCE 0.8.0-internal (was 0.4.0-internal), Compze.Tessaging 0.9.0-alpha (was 0.5.0-alpha), Compze.Teventive 0.6.0-alpha (was 0.5.0-alpha), Compze.Teventive.TeventStore.Abstractions 0.6.0-alpha (was 0.5.0-alpha), Compze.Threading 0.12.0-alpha (was 0.9.0-alpha), Compze.TypeIdentifiers.DependencyInjection 0.2.0-alpha (was 0.1.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.5.0-alpha

- The tevent store forwards taggregate tevents through the exactly-once publisher's `PublishAsync`, bridging in one deliberate place: the Teventive taggregate model raises tevents synchronously — from constructors and domain methods — and the store forwards them where they are raised, inside the caller's unit of work. The alternative, an async taggregate domain model, would be a redesign of Teventive itself, not a call-site choice.
- Session affinity is transactional, never thread-bound: `TeventStoreUpdater` keeps its `SingleTransactionUsageGuard` and sheds the thread-affinity half (an async unit of work legitimately migrates across threads), while `TeventStore` and the query-model generating reader — which only ever had thread affinity, and are legitimately used by several sequential transactions in one scope — lose their guard rather than gain a constraint they never had.
- `TeventStoreUpdater` publishes the wrapped tevent through `IUnitOfWorkTeventPublisher` (Compze.Abstractions), the one way to publish: publisher identity survives from `Publish` in the taggregate through storage and onward publication, and the tevent's own type decides how far it travels.
- The tevent-refactoring machinery goes internal: `TeventModifier` with its `RefactoredTevent` and `TaggregateTeventWithRefactoringInformation` pair. The migration author's surface is `ITeventModifier`; the class behind it is machinery.
- `TryGet` and `TryGetVersion` on the query-model reader are public, and `TryGetVersion` takes its version before the out parameter — the argument order every other Try-pattern member in the framework uses.
- The visibility sweep reaches this package: non-public machinery moves below `_internal`/`_private` namespace sections — the markers that replaced the old `Internal`/`Private` spelling — and types and members are narrowed to the least visibility that compiles.

## 0.4.0-alpha

- The namespaces caught up with the package rename: `Compze.Tessaging.Teventive.TeventStore.*` is now `Compze.Teventive.TeventStore.*` — the namespaces this package's name has promised all along.
- The store's currency is now the wrapped tevent: every tevent is persisted exactly as its taggregate published it, inside its publisher's `ITaggregateIdentifyingTevent<TTeventInterface>` wrapper. A row stores the closed wrapper type's `TypeId` and the serialized wrapper object graph, so publisher identity survives storage with zero information loss; hydration deserializes the wrapper and stamps the inner tevent's column-backed properties as before.
- The migration pipeline speaks wrapped tevents end to end: `SingleTaggregateInstanceTeventStreamMutator`, `TeventModifier` (`RefactoredTevent.NewTevent` -> `NewWrappedTevent`, internal stream `Tevents` -> `WrappedTevents`), and `CompleteTeventStoreStreamMutator` all carry `ITaggregateIdentifyingTevent<ITaggregateTevent>`; the `EndOfTaggregateHistoryTeventPlaceHolder` is wrapped like every other tevent in the stream. Migration matching still inspects the inner creation tevent.
- `SelfGeneratingQueryModel` mirrors `ITeventDispatcher`'s two dispatch forms: `ApplyTevent(TTaggregateTevent)` auto-wraps a tevent arriving without a wrapper (such as one delivered to an inner-typed bus subscription), and `ApplyTevent(IPublisherIdentifyingTevent<TTaggregateTevent>)` applies an already-wrapped tevent; `LoadFromHistory` takes the persisted wrapped tevents.
- `SingleTaggregateQueryModelGenerator` feeds its dispatcher the wrapped history; `TeventStoreApi.Tueries.GetHistory<TTevent>` returns `IEnumerable<ITaggregateIdentifyingTevent<TTevent>>`.
- `ITeventStore.StreamTaggregateIdsInCreationOrder`'s tevent-type filter is translated by the routing model's one translation rule: an inner tevent type matches every wrapping of it; a wrapper type matches as it stands.
- `TeventStoreUpdater` publishes the wrapped tevent through `ITeventPublisher` (Compze.Abstractions), the one way to publish: publisher identity survives from `Publish` in the taggregate through storage and onward publication, and the tevent's own type decides how far it travels.

## 0.3.1-alpha

- Updated to stay compatible with Compze.Teventive 0.3.1-alpha: registration goes through `ITeventSubscriber`, and the query model base classes accept an optional `TeventDispatcherConfig`.

## 0.3.0-alpha

- Internal refactoring; updated for the restructured Compze package layout.

## 0.2.0-alpha.1

Refactoring.

## 0.1.0-alpha.3

- Initial pre-release
