# Changelog

All notable changes to Compze.DocumentDb will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/).

## 0.128.0-alpha

- **Requires newer versions of the packages that Compze's other repositories release.** Nothing else changed in this package.
  Raise those that you reference yourself together with Compze's:
  - Compze.Internals.TransactionsBX 0.83.0-alpha (was 0.82.0-alpha)
  - Compze.Tessaging 0.122.0-alpha (was 0.121.3-alpha)
- **If your own code uses Compze.Internals.TransactionsBX,** rebuild it. Some of its extension classes have new names, so an
  assembly that was built with an earlier version can throw a `TypeLoadException` at run time. Its source needs a change only
  where it names one of them. The changelog of
  [Compze.Internals.TransactionsBX](https://github.com/mlidbom/Compze.Infrastructure/blob/main/src/Compze.Internals.TransactionsBX/CHANGELOG.md)
  lists them.
- **Raise all the packages released with Compze.Tessaging at once,** since each requires those of the others that it uses at
  exactly its own version.
- **If you store data in SQL Server, MySQL or PostgreSQL, raise the SQL packages too, all together.** A mix of old and new
  can throw a `TypeLoadException` at run time, and the restore may give no warning. The changelog of the package for your
  database, such as Compze.DocumentDb.MySql, lists them.

## 0.127.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.126.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.125.0-alpha

- **Requires Compze.Abstractions 0.113.0-alpha (was 0.112.0-alpha), which changes how documents that derive from its
  `Entity<TEntity>` are compared:** by type and id, no longer by reference. Two instances of the same document, such as those
  that two sessions loaded, are now equal to `Equals`, `==`, sets, dictionaries and `Contains`, even when one has been changed
  since. If your code relies on them being different, use `ReferenceEquals`. What is stored is unchanged.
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

- No changes of its own: every release publishes all of Compze's packages.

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
  - Compze.Internals.TransactionsBX 0.82.0-alpha (was 0.81.0-alpha)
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
  - Compze.Threading 0.33.0 (was 0.32.1)
  - Compze.DependencyInjection 0.75.0-alpha (was 0.74.0-alpha)
  - Compze.Internals.TypeIdentifiers.Interning 0.76.0-alpha (was 0.75.0-alpha)
  - Compze.Tessaging 0.117.0-alpha (was 0.116.0-alpha)
  - Compze.Abstractions 0.112.0-alpha (was 0.111.0-alpha)
  - Compze.Internals.Serialization 0.117.0-alpha (was 0.116.0-alpha)
  - Compze.Internals.SystemBX 0.112.0-alpha (was 0.111.0-alpha)
  - Compze.Internals.TransactionsBX 0.81.0-alpha (was 0.80.0-alpha)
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

- **The package Compze.DocumentDb.Testing is gone:** Compze.Serialization.Testing replaces it. It lists a document with `Sample(document)`. Its last release is 0.115.0-alpha. The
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
  - Compze.Abstractions 0.111.0-alpha (was 0.110.0-alpha)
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

- Requires Compze.Abstractions and Compze.Internals.SystemBX 0.110.0-alpha, which Compze.Infrastructure releases from now on, with
  their code unchanged. Compze.Tessaging's changelog says how to raise them.

## 0.109.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.108.0-alpha

- **`Infrastructure.EntitiesByIdAndTypeCache` is no longer public:** it is the document db session's own cache of the documents it has
  read. It was public only for the tevent store, which no longer uses it. Code that uses it needs a dictionary of its own.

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

- **Breaking: `DocumentDbApi`'s tueries and tommands are named for their kind.** Code that names the types renames them.
  Code that only calls the methods that create them, such as `Tueries.GetForUpdate`, compiles unchanged.
  - `DocumentDbApi.TueryApi`: `GetDocumentForUpdateTuery`, `TryGetDocumentTuery` and `GetReadOnlyCopyOfDocumentTuery`, where
    each lacked `Tuery`.
  - `DocumentDbApi.Tommand`: `SaveDocumentTommand` and `DeleteDocumentTommand`, where each lacked `Tommand`.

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
  `DocumentDbApi.TueryApi.GetReadonlyCopyOfDocument<TDocument>` → `GetReadOnlyCopyOfDocument<TDocument>`. It is a
  strictly local tuery, never stored or sent.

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
- **The serializer now honours renames and removals in an assembly in the type map even when its mapper maps
  no types.** It previously rejected those declarations.
- **Check stored data before migrating.** If the database has no recorded version for such an assembly, migration
  reads its data as version 0. Reading newer data as version 0 can silently change values. Verify the source
  version and, if it is newer, record it in the database before migrating.

## 0.86.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.85.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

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
- Compze.Internals.TypeIdentifiers.Interning 0.71.0-alpha replaces Compze.TypeIdentifiers.Interning 0.70.1-alpha.
  Update any direct references and namespace imports. Stored type ids stay the same.

## 0.76.0-alpha

- **Breaking: the document db serializes its documents with nothing declared.** Delete `SystemTextJsonDocumentDbSerializer()`
  from your container's composition: it is gone.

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

- **Requires newer patch versions of other Compze packages:** Compze.TypeIdentifiers.Interning 0.70.1-alpha (was 0.70.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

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

## 0.15.1-alpha

- Uses Compze.Threading 0.30.0, which supports choosing a clock for condition waits.
- **Requires newer minor versions of other Compze packages:** Compze.Tessaging 0.61.0-alpha (was 0.57.0-alpha), Compze.Threading 0.30.0 (was 0.29.0). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Abstractions 0.18.1-alpha (was 0.18.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.15.0-alpha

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
- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.25.0-alpha (was 0.24.0-alpha), Compze.Tessaging 0.57.0-alpha (was 0.52.0-alpha), Compze.Threading 0.29.0 (was 0.28.0). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Abstractions 0.18.0-alpha (was 0.17.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.14.0-alpha

- Compze.Threading now releases independently of Compze.Threading.Interprocess. If you also use Interprocess, pair its 0.28.0-alpha release with Threading 0.28.0.
- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.24.0-alpha (was 0.23.0-alpha), Compze.Internals.SystemCE 0.36.0-internal (was 0.35.0-internal), Compze.Tessaging 0.52.0-alpha (was 0.51.0-alpha), Compze.Threading 0.28.0 (was 0.27.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Abstractions 0.17.0-alpha (was 0.16.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.13.0-alpha

- **Built against Compze.Contracts 0.8.0,** released from [mlidbom/Compze.Utilities](https://github.com/mlidbom/Compze.Utilities). Nothing a consumer of this package sees changed.
- **Requires newer minor versions of other Compze packages:** Compze.Contracts 0.8.0 (was 0.7.3), Compze.DependencyInjection 0.23.0-alpha (was 0.22.0-alpha), Compze.Internals.SystemCE 0.35.0-internal (was 0.34.0-internal), Compze.Tessaging 0.51.0-alpha (was 0.50.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Abstractions 0.16.0-alpha (was 0.15.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.12.0-alpha

- **Built against the Threading family 0.27.0-alpha,** released from [mlidbom/Compze.Utilities](https://github.com/mlidbom/Compze.Utilities). Nothing a consumer of this package sees changed.
- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.22.0-alpha (was 0.21.0-alpha), Compze.Internals.SystemCE 0.34.0-internal (was 0.33.0-internal), Compze.Tessaging 0.50.0-alpha (was 0.48.4-alpha), Compze.Threading 0.27.0-alpha (was 0.26.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Abstractions 0.15.0-alpha (was 0.14.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.11.1-alpha

- **Internal: a document's mutation sets up the queries of its result and reads them as two steps,** for the SQL layers' reading operation in Compze.Sql.Common. Nothing a consumer of this package sees changed.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.33.0-internal (was 0.30.0-internal), Compze.Tessaging 0.48.4-alpha (was 0.46.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.11.0-alpha

- **Built against the Threading family 0.26.0-alpha,** released from [mlidbom/Compze.Utilities](https://github.com/mlidbom/Compze.Utilities). Nothing a consumer of this package sees changed.
- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.21.0-alpha (was 0.20.1-alpha), Compze.Internals.SystemCE 0.30.0-internal (was 0.29.0-internal), Compze.Tessaging 0.46.0-alpha (was 0.44.1-alpha), Compze.Threading 0.26.0-alpha (was 0.24.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Abstractions 0.14.0-alpha (was 0.13.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.10.2-alpha

- **Built against Compze.SystemCE 0.1.0-beta,** released from [mlidbom/Compze.Utilities](https://github.com/mlidbom/Compze.Utilities), where the conveniences of Compze.Internals.SystemCE that it uses moved. Nothing a consumer of this package sees changed.
- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.20.1-alpha (was 0.19.1-alpha), Compze.Internals.SystemCE 0.29.0-internal (was 0.24.0-internal), Compze.Tessaging 0.44.1-alpha (was 0.40.1-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.10.1-alpha

- Internal: calls Compze.Internals.SystemCE's `GetHashCodeOrdinal`, its new name for `GetHashcodeOrdinal`, so an earlier version of this package can't run beside the SystemCE that has the new name. Nothing else changes for consumers.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.24.0-internal (was 0.22.0-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.10.0-alpha

- **Built against the Threading family 0.24.0-alpha,** released from [mlidbom/Compze.Utilities](https://github.com/mlidbom/Compze.Utilities). Nothing a consumer of this package sees changed.
- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.19.0-alpha (was 0.17.0-alpha), Compze.Internals.SystemCE 0.22.0-internal (was 0.21.0-internal), Compze.Tessaging 0.40.0-alpha (was 0.34.0-alpha), Compze.Threading 0.24.0-alpha (was 0.20.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Abstractions 0.13.0-alpha (was 0.12.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.9.0-alpha

- **The time a document is written at, which the database stores with it, is read from the container's clock,** the `TimeProvider` registered in it, `TimeProvider.System` unless you register one, in whole microseconds. It was the machine's time before, and no API reads it.
- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.17.0-alpha (was 0.16.0-alpha), Compze.Internals.SystemCE 0.21.0-internal (was 0.20.1-internal), Compze.Tessaging 0.34.0-alpha (was 0.32.2-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Abstractions 0.12.0-alpha (was 0.11.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.1-alpha

- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.16.0-alpha (was 0.15.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Abstractions 0.11.0-alpha (was 0.10.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.0-alpha

- **Built against the Threading family 0.20.0-alpha,** now released from [mlidbom/Compze.Utilities](https://github.com/mlidbom/Compze.Utilities), and with it Compze.Contracts 0.7.3, Compze.Unit 0.6.1-beta and Compze.Underscore 0.6.1-beta. Nothing a consumer of this package sees changed.
- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.15.0-alpha (was 0.14.1-alpha), Compze.Internals.SystemCE 0.20.0-internal (was 0.19.0-internal), Compze.Tessaging 0.32.0-alpha (was 0.28.0-alpha), Compze.Threading 0.20.0-alpha (was 0.17.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Abstractions 0.10.0-alpha (was 0.9.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.7.0-alpha

- **Stores documents in SQL Server, PostgreSQL or MySQL.** Compze dropped SQLite: it runs one writer at a time, so it could never be a fully supported persistence layer. Compze.DocumentDb.Sqlite is discontinued: its last version, 0.5.17-alpha, requires this package's 0.6.3-alpha exactly, so an application on SQLite stays there.
- **Requires newer minor versions of other Compze packages:** Compze.Tessaging 0.28.0-alpha (was 0.27.3-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.6.3-alpha

- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.19.0-internal (was 0.18.3-internal), Compze.Threading 0.17.0-alpha (was 0.16.3-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Abstractions 0.9.1-alpha (was 0.9.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.6.2-alpha

- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.14.0-alpha (was 0.13.0-alpha), Compze.Tessaging 0.27.0-alpha (was 0.26.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Abstractions 0.9.0-alpha (was 0.8.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.6.1-alpha

- **Requires newer minor versions of other Compze packages:** Compze.Tessaging 0.26.0-alpha (was 0.21.1-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Abstractions 0.8.1-alpha (was 0.8.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.6.0-alpha

- After `ReadRetiredTypeAs<T>`, new documents and changes to existing documents use `T`’s own id. Saving a new document rejects a key already in use under any matching id. Collisions preserve both rows, and bulk reads report every colliding key in the result.
- A keyed lookup reads all ids at the key and only the payloads of known matching types. If it discovers a match, it rereads the key for that payload. An empty key or a key with only known ids needs no interner query, even for a never-stored requested type. An unchanged update issues no SQL.
- Bulk reads match the known ids for the requested type. If an older deployment first stores a retired type under a new id, a cached bulk filter misses those rows until an unknown type or stored id triggers a reload, or the merging deployment restarts. `GetAll<T>` and `GetAllIds<T>` reload both interner tables on every call for a never-stored type.
- **Requires newer minor versions of other Compze packages:** Compze.Tessaging 0.21.1-alpha (was 0.19.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.5.0-alpha

- **Breaking:** `DocumentDbApi.HandleDocumentType` takes `ITypermediaHandlerRegistrar`. It can still be passed directly to `RegisterTypermediaHandlers`.
- **Breaking:** `TryGetDocument<TDocument>` now answers `Option<TDocument>`. Match `Some` to read its `Value`, or `None` when the key is absent. Both `DocumentDbApi.TueryApi.TryGet` overloads use this result.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.18.0-internal (was 0.17.0-internal), Compze.Tessaging 0.19.0-alpha (was 0.18.0-alpha), Compze.Threading 0.16.0-alpha (was 0.15.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Abstractions 0.8.0-alpha (was 0.7.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.4.1-alpha

- **Requires newer minor versions of other Compze packages:** Compze.Tessaging 0.18.0-alpha (was 0.17.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Abstractions 0.7.0-alpha (was 0.6.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.4.0-alpha

- **A document is an `IEntity`, where it was an `IEntity<Guid>`, and `IDocumentDbReader.GetAll` takes `EntityId`s, where it took `EntityId<Guid>`s:** both generic forms are gone from Compze.Abstractions.
- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.13.0-alpha (was 0.12.0-alpha), Compze.Tessaging 0.17.0-alpha (was 0.16.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Abstractions 0.6.0-alpha (was 0.5.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.3.2-alpha

- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.12.0-alpha (was 0.11.1-alpha), Compze.Internals.SystemCE 0.17.0-internal (was 0.16.0-internal), Compze.Tessaging 0.16.0-alpha (was 0.15.2-alpha), Compze.Threading 0.15.0-alpha (was 0.14.1-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Abstractions 0.5.2-alpha (was 0.5.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.3.1-alpha

- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.11.1-alpha (was 0.9.0-alpha), Compze.Internals.SystemCE 0.16.0-internal (was 0.8.0-internal), Compze.Tessaging 0.15.2-alpha (was 0.9.0-alpha), Compze.Threading 0.14.1-alpha (was 0.12.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Abstractions 0.5.1-alpha (was 0.4.0-alpha or newer). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.3.0-alpha

- **Targets .NET 11 (`net11.0`) instead of .NET 10, and is compiled with runtime async:** the runtime, instead of state machines the compiler generates, suspends and resumes its async methods, so live stack traces show the real call chain. An application that uses this version must target .NET 11.
- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.4.0-alpha (was 0.3.0-alpha), Compze.DependencyInjection 0.9.0-alpha (was 0.8.0-alpha), Compze.Internals.SystemCE 0.8.0-internal (was 0.4.0-internal), Compze.Tessaging 0.9.0-alpha (was 0.5.0-alpha), Compze.Threading 0.12.0-alpha (was 0.9.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.2.0-alpha

- Session affinity is transactional, never thread-bound: `DocumentDbSession` keeps its `SingleTransactionUsageGuard` (one session must never serve two transactions) and sheds the thread-affinity half of its guard combination — an async unit of work legitimately migrates across pool threads, and the session moves with its transaction, which flows across awaits.
- **`DocumentDbRegistrationBuilder` is `EndpointDocumentDbRegistrationBuilder`, and `HandleDocumentType<TDocument>()` takes no registrar.** The endpoint declares the document types it stores; the typermedia registrar it declares them into is the endpoint's own. The registrar-taking form remains for compositions that hold one, and takes the plain `TypermediaHandlerRegistrar`.
- **`NoSuchDocumentException` and `AttemptToSaveAlreadyPersistedValueException` live here now**, in `Compze.DocumentDb.Exceptions`. They fly raw out of `IDocumentDbSession.Get`/`Save`, which makes them this package's public API rather than the tevent store's.
- `DocumentDbSession`, `DocumentKey<TDocument>` and `IDocumentDbSqlLayer` go internal: a consumer talks to `IDocumentDbSession`, never to the session class, its keys, or a sql layer.
- The visibility sweep reaches this package: non-public machinery moves below `_internal`/`_private` namespace sections — the markers that replaced the old `Internal`/`Private` spelling — and types and members are narrowed to the least visibility that compiles.

## 0.1.0-alpha

- Initial pre-release
