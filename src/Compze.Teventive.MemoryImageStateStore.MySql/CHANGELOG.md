# Changelog

All notable changes to Compze.Teventive.MemoryImageStateStore.MySql will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/).

## 0.128.0-alpha

- **Raise all of these that you use together.** A mix of old and new can throw a `TypeLoadException` at run time, and the
  restore may give no warning:
  - Compze's packages, all at this version
  - Compze.Internals.Sql.Common, Compze.Internals.Sql.MySql and Compze.Internals.Sql.SerializedData 0.87.0-alpha (was
    0.86.1-alpha), which this package requires
  - Compze.Sql.MySql, Compze.Sql.MySql.Testing and Compze.Sql.Testing 0.87.0-alpha (was 0.86.1-alpha)
  - Compze.Internals.TypeIdentifiers.Interning.MySql 0.75.0-alpha (was 0.74.0-alpha), if you use it
  - Compze.Tessaging.MySql 0.122.0-alpha (was 0.121.3-alpha). Raise all the other packages released with it at the same time,
    since each requires those of the others that it uses at exactly its own version.
- **The exception comes from a renamed class.** Compze.Internals.Sql.MySql 0.87.0-alpha renamed
  `MySqlCommandParameterExtensions` to `MySqlCommandParameterBX`. A package that was built with the old one throws it when it
  runs a command with parameters, and the message names
  `Compze.Internals.Sql.MySql.Commands.MySqlCommandParameterExtensions`. Nothing else changed in this package.
- **If your own code uses Compze.Internals.Sql.MySql,** rebuild it. Its source needs a change only where it names the class.
  The [changelog](https://github.com/mlidbom/Compze.Infrastructure/blob/main/src/Compze.Internals.Sql.MySql/CHANGELOG.md) of
  Compze.Internals.Sql.MySql has the details.

## 0.127.0-alpha

- **Breaking: the store no longer adds the column `Version` to an existing table `MemoryImageStateStoreTaggregate`.** Only
  0.126.0-alpha does. A table created by an earlier version must therefore have been used by 0.126.0-alpha before this version
  uses it. The same applies to a database restored from a backup made before 0.126.0-alpha used it.
  - **Without the column,** the store's first use, and each later one, throws a `MySqlException`:
    `Unknown column 'Version' in 'field list'`.
  - **Instead of running 0.126.0-alpha,** you can add the column yourself, which gives every row the version 1:
    `ALTER TABLE MemoryImageStateStoreTaggregate ADD COLUMN Version INT NOT NULL DEFAULT 1`.
- The package no longer references Compze.Internals.TransactionsBX itself. Compze.Teventive.MemoryImageStateStore, which it
  requires, still brings that package, at the same version.

## 0.126.0-alpha

- **Each row holds its taggregate's version,** in the new column `Version` of the table `MemoryImageStateStoreTaggregate`. The store
  adds the column to an existing table when it first uses the database, with the version 1 in every row, so the database user
  needs the right to alter the table at that start. An earlier version of Compze can still use the table afterwards, but it
  doesn't raise the version of what it changes.

## 0.125.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.124.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.123.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.122.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.121.0-alpha

- **Requires Compze.Internals.TransactionsBX 0.82.0-alpha (was 0.81.0-alpha).** Nothing else changed in this package.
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

- **Requires 0.86.1-alpha (was 0.86.0-alpha) of Compze.Internals.Sql.Common, Compze.Internals.Sql.MySql and
  Compze.Internals.Sql.SerializedData.** Nothing else changed in this package. Raise at the same time, if you use them,
  Compze.Sql.MySql and Compze.Sql.MySql.Testing, which require exactly that version too. The second also brings in
  Compze.DbPool 0.46.1-alpha (was 0.44.0-alpha).
- **Raise the packages released with Compze.Tessaging to 0.118.0-alpha too, all at once,** since each requires those of
  the others that it uses at exactly its own version: Compze.Tessaging, Compze.Tessaging.Abstractions,
  Compze.Tessaging.MicrosoftSql, Compze.Tessaging.MySql, Compze.Tessaging.PostgreSql, Compze.Tessaging.Hosting.Testing,
  Compze.Hosting and Compze.Hosting.Testing. Compze.Tessaging's
  [changelog](https://github.com/mlidbom/Compze.Tessaging/blob/main/src/Compze.Tessaging/CHANGELOG.md) says what to
  change in your code.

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
  - Compze.Internals.Sql.Common 0.86.0-alpha (was 0.85.0-alpha)
  - Compze.Internals.Sql.MySql 0.86.0-alpha (was 0.85.0-alpha)
  - Compze.Internals.Sql.SerializedData 0.86.0-alpha (was 0.85.0-alpha)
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

- No changes of its own: every release publishes all of Compze's packages.

## 0.116.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.115.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.114.0-alpha

- **Requires Compze.Infrastructure's packages at the versions that are built on Compze.Internals.Contracts.** Raise those that
  you pin together with Compze's:
  - the Compze.Internals.Sql and Compze.Sql packages 0.85.0-alpha (was 0.84.0-alpha). If you use the Compze.Sql testing
    packages, such as Compze.Sql.PostgreSql.Testing, raise the Compze.DbPool packages that you pin to 0.44.0-alpha too (was
    0.42.0-alpha).
  - Compze.Internals.TransactionsBX 0.80.0-alpha (was 0.79.0-alpha)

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

- **A migration of a domain database's serialized data fails, changing nothing, when the database records the version of an
  assembly that the migration's container doesn't map.** The message names the assembly and says what to do. Before, the
  migration ignored it.
  - **When a build renames or removes an assembly, its deploy renames or removes the assembly's record:** see
    [When an assembly is renamed or removed](https://compze.net/docs/serialized-data/migrating-a-domain-database.html#when-an-assembly-is-renamed-or-removed).
  - An application's own containers use such a database as before.
- **Requires the Compze.Internals.Sql and Compze.Sql packages at 0.84.0-alpha, and Compze.SerializedData at 0.4.0-alpha.** Raise
  those that you pin together with Compze's.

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

- **Requires the Compze.Internals.Sql packages at 0.82.0-alpha, with Compze.Internals.Serialization 0.80.0-alpha and
  Compze.SerializedData 0.2.0-alpha, breaking releases of theirs.** Raise them together with Compze: an earlier build of
  one fails at run time against the others, in a migration, and NuGet doesn't warn of it.
  A serialized data migration's `From` and `To` are `SourceVersions` and `TargetVersions`, on `ISerializedDataMigration`
  and `SerializedDataMigrationResult`, and the parameter `keyOf` of `ISerializedDataMigration.RewriteInBatchesAsync` is
  `keySelector`. In a test's registration, `TestDatabaseSchemas.SetUpByThePool` and `CreatedByTheirUsers` are
  `CreatedByPool` and `CreatedByUsers`. The schema and what is stored are unchanged.
  See the [Compze.Internals.Sql.SerializedData changelog](https://github.com/mlidbom/Compze.Infrastructure/blob/Compze.Internals.Sql.SerializedData/v0.82.0-alpha/src/Compze.Internals.Sql.SerializedData/CHANGELOG.md#0820-alpha).

## 0.95.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.94.0-alpha

- **Requires the Compze.Internals.Sql packages at 0.81.0-alpha, a breaking release of theirs.**
  Code that calls the database process locks or the connection pools directly renames its calls:
  `IDatabaseProcessLocks.TryTakeWithHandoverAsync`, `FindHandoverRequesterAsync`, `FindRecordedHolder`,
  `GetDatabaseDescription` and `TryRunWithLockHeldAsync`, `ProcessLocks.HandoverTakeOutcome` with `RequestDuration`,
  `SessionScopedLock<TConnection>.RunWithLockHeld`, `IPoolableConnection.DiscardSession`, `CreateDedicatedPool` and
  `CreateSessionScopedLock` on the connection pools, and `PooledDomainDatabase.GetOrAssignEndpointNumber`. Nothing that
  is stored changes, and a process on the earlier version still sees this one's handover requests.
  See the [Compze.Internals.Sql.Common changelog](https://github.com/mlidbom/Compze.Infrastructure/blob/Compze.Internals.Sql.Common/v0.81.0-alpha/src/Compze.Internals.Sql.Common/CHANGELOG.md#0810-alpha).

## 0.93.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.92.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.91.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.90.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.89.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.88.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.87.1-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.87.0-alpha

- **A migration now rewrites a table in batches.** Each store uses the batch support introduced in
  Compze.Internals.Sql.SerializedData 0.79.0-alpha.
- **Upgrade pinned dependencies with Compze.** Earlier Compze builds can fail at run time with the
  new packages because four members of `TypeIdentifiers.ITypeMap` were renamed and `ITypeMapCE.AssembliesOfItsTypes()`
  was removed. Recompile with Compze.TypeIdentifiers 0.72.0-alpha, Compze.Internals.TypeIdentifiers.Interning 0.73.0-alpha,
  Compze.Internals.Serialization 0.79.0-alpha and the Compze.Internals.Sql and Compze.Sql packages at 0.80.0-alpha.
- **A domain database now checks and records the version of an assembly in the type map even when its mapper maps
  no types.** Include that assembly in the migration program's type map.
- **Check stored data before migrating.** If the database has no recorded version for such an assembly, migration
  reads its data as version 0. Reading newer data as version 0 can silently change values. Verify the source
  version and, if it is newer, record it in the database before migrating.

## 0.86.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.85.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.84.0-alpha

- **A migration of the domain database's serialized data migrates the memory image state store,** whose SQL layer a migration
  program's container declares: it takes the store's tables, as a memory image does, and is refused while a memory image or a
  batch holds them; it is refused when a row's taggregate class isn't mapped; and it rewrites each row's snapshot, read at the
  versions the database is at, as the store writes it now. A memory image's load cache then reads each rewritten row again.
- **A container that declares the store's SQL layer checks the database's serialized data versions** as it first uses the
  database, and refuses a database that isn't at its build's versions, with a message that says what to do.
- **Requires Compze.Internals.Sql 0.78.0-alpha (was 0.77.0-alpha), and Compze.Internals.Sql.SerializedData 0.78.0-alpha, a new dependency:** what a store's migrator implements.

## 0.83.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.82.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.81.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.80.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.79.0-alpha

- **Breaking: the column `ClassName` of `MemoryImageStateStoreTaggregate` is now `TypeId`,** and holds the `TypeId` of
  each row's class. Convert the tables an earlier version wrote before this version starts on them: see
  Compze.Teventive.MemoryImageStateStore's changelog.

## 0.78.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.77.0-alpha

- Requires Compze.Internals.Sql.Common and Compze.Internals.Sql.MySql 0.76.0-alpha (previously 0.75.0-alpha).

## 0.76.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.75.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.74.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.73.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.72.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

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

- Use `IAsyncDisposable.DisposeAsync` on the memory image state store's container. It awaits release of the tables'
  database process lock. Synchronous container disposal now throws before disposal.

## 0.64.0-alpha

- **Every Compze package now releases at one version, and requires the Compze packages it depends on at exactly that
  version:** each release publishes all of them. Upgrade them together, all to one version: NuGet refuses a mix of
  versions.

## 0.8.2-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.22.1-alpha (was 0.22.0-alpha), Compze.Sql.MySql 0.13.16-alpha (was 0.13.15-alpha), Compze.Teventive.MemoryImageStateStore 0.28.0-alpha (was 0.27.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.1-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.MemoryImageStateStore 0.27.1-alpha (was 0.27.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.0-alpha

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
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.22.0-alpha (was 0.21.0-alpha), Compze.Sql.MySql 0.13.15-alpha (was 0.13.14-alpha), Compze.Teventive.MemoryImageStateStore 0.27.0-alpha (was 0.26.4-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.7.36-alpha

- **Writes an asynchronous unit of work's rows with asynchronous commands:** see Compze.Teventive.MemoryImageStateStore's
  changelog.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.MemoryImageStateStore 0.26.4-alpha (was 0.26.3-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.7.35-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.MemoryImageStateStore 0.26.3-alpha (was 0.26.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.7.34-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.MemoryImageStateStore 0.26.2-alpha (was 0.26.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.7.33-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.MemoryImageStateStore 0.26.1-alpha (was 0.26.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.7.32-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.21.0-alpha (was 0.20.1-alpha), Compze.Sql.MySql 0.13.14-alpha (was 0.13.13-alpha), Compze.Teventive.MemoryImageStateStore 0.26.0-alpha (was 0.25.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.7.31-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.20.1-alpha (was 0.20.0-alpha), Compze.Sql.MySql 0.13.13-alpha (was 0.13.12-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.7.30-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.20.0-alpha (was 0.19.1-alpha), Compze.Sql.MySql 0.13.12-alpha (was 0.13.11-alpha), Compze.Teventive.MemoryImageStateStore 0.25.0-alpha (was 0.24.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.7.29-alpha

- **Nothing a consumer of this package sees changed:** it names the domain database the tables are in, and its server, for Compze.Teventive.MemoryImageStateStore's refusals of the tables.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.19.1-alpha (was 0.19.0-alpha), Compze.Sql.MySql 0.13.11-alpha (was 0.13.10-alpha), Compze.Teventive.MemoryImageStateStore 0.24.2-alpha (was 0.24.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.7.28-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.MemoryImageStateStore 0.24.1-alpha (was 0.24.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.7.27-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.19.0-alpha (was 0.18.4-alpha), Compze.Sql.MySql 0.13.10-alpha (was 0.13.9-alpha), Compze.Teventive.MemoryImageStateStore 0.24.0-alpha (was 0.23.4-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.7.26-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.MemoryImageStateStore 0.23.4-alpha (was 0.23.3-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.7.25-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.MemoryImageStateStore 0.23.3-alpha (was 0.23.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.7.24-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.MemoryImageStateStore 0.23.2-alpha (was 0.23.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.7.23-alpha

- **Internal: its reads of the database run through Compze.Sql.Common's reading operation,** `UseReader` and `ReadRows`, rather than executing a reader inside `UseCommand`, so that a query that takes long until its result begins to arrive says so in the log. Nothing else a consumer of this package sees changed.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.18.4-alpha (was 0.18.3-alpha), Compze.Sql.MySql 0.13.9-alpha (was 0.13.8-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.7.22-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.18.3-alpha (was 0.18.2-alpha), Compze.Sql.MySql 0.13.8-alpha (was 0.13.7-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.7.21-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.MemoryImageStateStore 0.23.1-alpha (was 0.23.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.7.20-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.18.2-alpha (was 0.18.1-alpha), Compze.Sql.MySql 0.13.7-alpha (was 0.13.6-alpha), Compze.Teventive.MemoryImageStateStore 0.23.0-alpha (was 0.22.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.7.19-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.MemoryImageStateStore 0.22.0-alpha (was 0.21.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.7.18-alpha

- **A first load inside a unit of work no longer waits for a connection only other units of work can give back:** a load reads on a connection pool of its own on the database, which the server shows as "Compze memory image loads": two connections, the load's transaction's and one for the check of the snapshot hash column outside it. It read on the pool units of work hold their transactions' connections from.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.18.1-alpha (was 0.18.0-alpha), Compze.Sql.MySql 0.13.6-alpha (was 0.13.5-alpha), Compze.Teventive.MemoryImageStateStore 0.21.1-alpha (was 0.21.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.7.17-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.18.0-alpha (was 0.17.5-alpha), Compze.Sql.MySql 0.13.5-alpha (was 0.13.4-alpha), Compze.Teventive.MemoryImageStateStore 0.21.0-alpha (was 0.20.8-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.7.16-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.17.5-alpha (was 0.17.4-alpha), Compze.Sql.MySql 0.13.4-alpha (was 0.13.3-alpha), Compze.Teventive.MemoryImageStateStore 0.20.8-alpha (was 0.20.7-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.7.15-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.MemoryImageStateStore 0.20.7-alpha (was 0.20.6-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.7.14-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.MemoryImageStateStore 0.20.6-alpha (was 0.20.5-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.7.13-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.17.4-alpha (was 0.17.3-alpha), Compze.Sql.MySql 0.13.3-alpha (was 0.13.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.7.12-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.17.3-alpha (was 0.17.2-alpha), Compze.Sql.MySql 0.13.2-alpha (was 0.13.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.7.11-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.MemoryImageStateStore 0.20.5-alpha (was 0.20.4-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.7.10-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.MemoryImageStateStore 0.20.4-alpha (was 0.20.3-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.7.9-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.MemoryImageStateStore 0.20.3-alpha (was 0.20.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.7.8-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.MemoryImageStateStore 0.20.2-alpha (was 0.20.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.7.7-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.17.2-alpha (was 0.17.1-alpha), Compze.Sql.MySql 0.13.1-alpha (was 0.13.0-alpha), Compze.Teventive.MemoryImageStateStore 0.20.1-alpha (was 0.20.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.7.6-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.17.1-alpha (was 0.17.0-alpha), Compze.Sql.MySql 0.13.0-alpha (was 0.12.5-alpha), Compze.Teventive.MemoryImageStateStore 0.20.0-alpha (was 0.19.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.7.5-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.17.0-alpha (was 0.16.4-alpha), Compze.Sql.MySql 0.12.5-alpha (was 0.12.4-alpha), Compze.Teventive.MemoryImageStateStore 0.19.0-alpha (was 0.18.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.7.4-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.MemoryImageStateStore 0.18.2-alpha (was 0.18.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.7.3-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.16.4-alpha (was 0.16.3-alpha), Compze.Sql.MySql 0.12.4-alpha (was 0.12.3-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.7.2-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.MemoryImageStateStore 0.18.1-alpha (was 0.18.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.7.1-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.16.3-alpha (was 0.16.2-alpha), Compze.Sql.MySql 0.12.3-alpha (was 0.12.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.7.0-alpha

- **Registers `ITaggregateTables` with the store's SQL layer,** which holds the store's tables in the MySQL domain database for a batch: see Compze.Teventive.MemoryImageStateStore's changelog. Holding them advances the tables' ownership generation on the session that holds their lock, as a memory image's first load does, then runs the batch on that session.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.16.2-alpha (was 0.16.1-alpha), Compze.Sql.MySql 0.12.2-alpha (was 0.12.1-alpha), Compze.Teventive.MemoryImageStateStore 0.18.0-alpha (was 0.17.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.6.4-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.MemoryImageStateStore 0.17.2-alpha (was 0.17.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.6.3-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.MemoryImageStateStore 0.17.1-alpha (was 0.17.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.6.2-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.MemoryImageStateStore 0.17.0-alpha (was 0.16.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.6.1-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.MemoryImageStateStore 0.16.0-alpha (was 0.15.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.6.0-alpha

- **Each row holds the hash of its snapshot,** `SnapshotHash`, SHA-256 of the snapshot's text, which the database computes as it writes the row, whatever writes it. A table created by an earlier version gets the column at the first start of this version, which computes the hash of every row it holds: a one-time rewrite of the table.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.MemoryImageStateStore 0.15.0-alpha (was 0.14.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.5.2-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.MemoryImageStateStore 0.14.0-alpha (was 0.13.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.5.1-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.MemoryImageStateStore 0.13.0-alpha (was 0.12.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.5.0-alpha

- **Writes are admitted only for the memory image that owns the tables:** creating the schema adds the InnoDB table `MemoryImageStateStoreOwnership`, holding the ownership generation. A memory image taking the tables advances the generation, whose exclusive row lock waits for the writes already admitted. Each writing transaction's first row write reads the generation's row with a locking read (`FOR SHARE`) in the same statement, and fails when the generation has moved on. Part of stopping a memory image that lost its lock on the tables from committing: see Compze.Teventive.MemoryImageStateStore's changelog.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.16.1-alpha (was 0.16.0-alpha), Compze.Sql.MySql 0.12.1-alpha (was 0.12.0-alpha), Compze.Teventive.MemoryImageStateStore 0.12.0-alpha (was 0.11.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.4.0-alpha

- **A load waits for writes the database is still committing:** it reads the taggregates' rows with a locking read (`FOR SHARE`), in the load's own read-committed transaction, so it can't miss a commit still completing on the server. Part of recovering from a commit whose outcome is in doubt: see Compze.Teventive.MemoryImageStateStore's changelog.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.MemoryImageStateStore 0.11.0-alpha (was 0.10.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.3.25-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.16.0-alpha (was 0.15.0-alpha), Compze.Sql.MySql 0.12.0-alpha (was 0.11.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.3.24-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.15.0-alpha (was 0.14.0-alpha), Compze.Sql.MySql 0.11.0-alpha (was 0.10.13-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.3.23-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.MemoryImageStateStore 0.10.1-alpha (was 0.10.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.3.22-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.14.0-alpha (was 0.13.0-alpha), Compze.Sql.MySql 0.10.13-alpha (was 0.10.12-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.3.21-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.13.0-alpha (was 0.12.0-alpha), Compze.Sql.MySql 0.10.12-alpha (was 0.10.11-alpha), Compze.Teventive.MemoryImageStateStore 0.10.0-alpha (was 0.9.9-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.3.20-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.12.0-alpha (was 0.11.9-alpha), Compze.Sql.MySql 0.10.11-alpha (was 0.10.10-alpha), Compze.Teventive.MemoryImageStateStore 0.9.9-alpha (was 0.9.8-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.3.19-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.11.9-alpha (was 0.11.8-alpha), Compze.Sql.MySql 0.10.10-alpha (was 0.10.9-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.3.18-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.11.8-alpha (was 0.11.7-alpha), Compze.Sql.MySql 0.10.9-alpha (was 0.10.8-alpha), Compze.Teventive.MemoryImageStateStore 0.9.8-alpha (was 0.9.7-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.3.17-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.MemoryImageStateStore 0.9.7-alpha (was 0.9.6-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.3.16-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.MemoryImageStateStore 0.9.6-alpha (was 0.9.5-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.3.15-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.MemoryImageStateStore 0.9.5-alpha (was 0.9.4-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.3.14-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.11.7-alpha (was 0.11.6-alpha), Compze.Sql.MySql 0.10.8-alpha (was 0.10.7-alpha), Compze.Teventive.MemoryImageStateStore 0.9.4-alpha (was 0.9.3-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.3.13-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.11.6-alpha (was 0.11.5-alpha), Compze.Sql.MySql 0.10.7-alpha (was 0.10.6-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.3.12-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.11.5-alpha (was 0.11.4-alpha), Compze.Sql.MySql 0.10.6-alpha (was 0.10.5-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.3.11-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.11.4-alpha (was 0.11.3-alpha), Compze.Sql.MySql 0.10.5-alpha (was 0.10.4-alpha), Compze.Teventive.MemoryImageStateStore 0.9.3-alpha (was 0.9.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.3.10-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.MemoryImageStateStore 0.9.2-alpha (was 0.9.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.3.9-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.11.3-alpha (was 0.11.2-alpha), Compze.Sql.MySql 0.10.4-alpha (was 0.10.3-alpha), Compze.Teventive.MemoryImageStateStore 0.9.1-alpha (was 0.9.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.3.8-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.MemoryImageStateStore 0.9.0-alpha (was 0.8.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.3.7-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.MemoryImageStateStore 0.8.0-alpha (was 0.7.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.3.6-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.MemoryImageStateStore 0.7.1-alpha (was 0.7.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.3.5-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.11.2-alpha (was 0.11.1-alpha), Compze.Sql.MySql 0.10.3-alpha (was 0.10.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.3.4-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.MySql 0.10.2-alpha (was 0.10.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.3.3-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.11.1-alpha (was 0.11.0-alpha), Compze.Sql.MySql 0.10.1-alpha (was 0.10.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.3.2-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.11.0-alpha (was 0.10.0-alpha), Compze.Sql.MySql 0.10.0-alpha (was 0.9.4-alpha), Compze.Teventive.MemoryImageStateStore 0.7.0-alpha (was 0.6.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.3.1-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.MemoryImageStateStore 0.6.0-alpha (was 0.5.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.3.0-alpha

- **Internal: built against Compze.Abstractions without `TentityId` and `TaggregateId`,** which this version requires: the previous version fails at runtime beside it, with a `TypeLoadException`. Nothing else changed.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.MemoryImageStateStore 0.5.0-alpha (was 0.4.5-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.2.4-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.10.0-alpha (was 0.9.3-alpha), Compze.Sql.MySql 0.9.4-alpha (was 0.9.3-alpha), Compze.Teventive.MemoryImageStateStore 0.4.5-alpha (was 0.4.4-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.2.3-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.9.3-alpha (was 0.9.2-alpha), Compze.Sql.MySql 0.9.3-alpha (was 0.9.2-alpha), Compze.Teventive.MemoryImageStateStore 0.4.4-alpha (was 0.4.3-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.2.2-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.9.2-alpha (was 0.9.1-alpha), Compze.Sql.MySql 0.9.2-alpha (was 0.9.1-alpha), Compze.Teventive.MemoryImageStateStore 0.4.3-alpha (was 0.4.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.2.1-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.9.1-alpha (not required directly before), Compze.Sql.MySql 0.9.1-alpha (was 0.7.1-alpha or newer), Compze.Teventive.MemoryImageStateStore 0.4.2-alpha (was 0.3.0-alpha or newer). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.2.0-alpha

- **Registers the domain database's process locks,** which the store takes for its tables, and contributes their `DatabaseProcessLockHolder` table to the database's schema: see Compze.Teventive.MemoryImageStateStore's changelog.
- **The tables of one memory image:** `MemoryImageStateStoreTaggregate` has no `CommitNumber` column and its `Snapshot` is never null, and `MemoryImageStateStoreCommitCounter` and `MemoryImageStateStoreTaggregateLock` are gone, now that one memory image at a time uses them: see Compze.Teventive.MemoryImageStateStore's changelog. A database whose tables an earlier version created needs them dropped before this version first uses it.
- **Requires newer minor versions of other Compze packages:** Compze.Teventive.MemoryImageStateStore 0.3.0-alpha (was 0.2.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.1.0-alpha

- **The MySQL tables of the memory image state store:** `MySqlMemoryImageStateStoreSqlLayer()`, declared beside the domain database, contributes the store's tables to its schema and registers their SQL, for a store composed with `StoredInTheDomainDatabase(...)`.
