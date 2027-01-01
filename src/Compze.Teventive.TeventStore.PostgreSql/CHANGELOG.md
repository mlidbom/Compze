# Changelog

All notable changes to Compze.Teventive.TeventStore.PostgreSql will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/).

## 0.128.0-alpha

- **Raise all of these that you use together.** A mix of old and new can throw a `TypeLoadException` at run time, and the
  restore may give no warning:
  - Compze's packages, all at this version
  - Compze.Internals.Sql.Common, Compze.Internals.Sql.PostgreSql and Compze.Internals.Sql.SerializedData 0.87.0-alpha (was
    0.86.1-alpha), which this package requires
  - Compze.Sql.PostgreSql, Compze.Sql.PostgreSql.Testing and Compze.Sql.Testing 0.87.0-alpha (was 0.86.1-alpha)
  - Compze.Internals.TypeIdentifiers.Interning.PostgreSql 0.75.0-alpha (was 0.74.0-alpha), which this package requires
  - Compze.Tessaging.PostgreSql 0.122.0-alpha (was 0.121.3-alpha). Raise all the other packages released with it at the same
    time, since each requires those of the others that it uses at exactly its own version.
- **The exception comes from a renamed class.** Compze.Internals.Sql.PostgreSql 0.87.0-alpha renamed
  `NpgsqlCommandParameterExtensions` to `NpgsqlCommandParameterBX`. A package that was built with the old one throws it when
  it runs a command with parameters, and the message names
  `Compze.Internals.Sql.PostgreSql.Commands.NpgsqlCommandParameterExtensions`. Nothing else changed in this package.
- **If your own code uses Compze.Internals.Sql.PostgreSql,** rebuild it. Its source needs a change only where it names the
  class. The
  [changelog](https://github.com/mlidbom/Compze.Infrastructure/blob/main/src/Compze.Internals.Sql.PostgreSql/CHANGELOG.md) of
  Compze.Internals.Sql.PostgreSql has the details.

## 0.127.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.126.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.125.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.124.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.123.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.122.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.121.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.120.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.119.0-alpha

- **Fixed: on Windows, opening a PostgreSQL connection over TLS could, rarely, fail with an `NpgsqlException` when you
  cancelled it,** instead of throwing an `OperationCanceledException`. The fix is in Compze.Internals.Sql.Common, whose
  [changelog](https://github.com/mlidbom/Compze.Infrastructure/blob/main/src/Compze.Internals.Sql.Common/CHANGELOG.md)
  has the details.
- **Requires 0.86.1-alpha (was 0.86.0-alpha) of Compze.Internals.Sql.Common, Compze.Internals.Sql.PostgreSql and
  Compze.Internals.Sql.SerializedData.** Raise at the same time, if you use them, Compze.Sql.PostgreSql and
  Compze.Sql.PostgreSql.Testing, which require exactly that version too. The second also brings in Compze.DbPool
  0.46.1-alpha (was 0.44.0-alpha).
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
  - Compze.Internals.TypeIdentifiers.Interning 0.76.0-alpha (was 0.75.0-alpha)
  - Compze.Internals.TypeIdentifiers.Interning.PostgreSql 0.74.0-alpha (was 0.73.1-alpha)
  - Compze.Internals.Sql.Common 0.86.0-alpha (was 0.85.0-alpha)
  - Compze.Internals.Sql.PostgreSql 0.86.0-alpha (was 0.85.0-alpha)
  - Compze.Internals.Sql.SerializedData 0.86.0-alpha (was 0.85.0-alpha)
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

- **A failed assertion throws an exception of another type, with the same .NET base type:** the `StateAssertionFailedException` or
  `ArgumentAssertionFailedException` of `Compze.Internals.Contracts.Exceptions`, where it threw the one of
  `Compze.Contracts.Exceptions`. A specification that names the first should name `InvalidOperationException`, and one that names
  the second `ArgumentException`, which works before and after the upgrade. Unchanged, it compiles while another package still
  brings in Compze.Contracts, and fails. A `catch` that names one of them catches nothing.
- **Requires Compze.Infrastructure's packages at the versions that are built on Compze.Internals.Contracts.** Raise those that
  you pin together with Compze's:
  - the Compze.Internals.Sql and Compze.Sql packages 0.85.0-alpha (was 0.84.0-alpha). If you use the Compze.Sql testing
    packages, such as Compze.Sql.PostgreSql.Testing, raise the Compze.DbPool packages that you pin to 0.44.0-alpha too (was
    0.42.0-alpha).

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

- **Fixed: a process killed while it stored the id of a type new to the database could leave the id without the type's
  spelling.** From then on, storing a tevent of that type failed with an exception saying that the type "is already
  recorded under interned id(s) …, but none of their stored spellings resolve in this deployment".
  The id and its spelling are now stored together or not at all. The fix is in
  Compze.Internals.TypeIdentifiers.Interning.PostgreSql 0.73.1-alpha, which this package now requires.
  - **Upgrading doesn't repair a database that already has such an id.** Two statements in the
    [interner backend's changelog](https://github.com/mlidbom/Compze.TypeIdentifiers/blob/Compze.Internals.TypeIdentifiers.Interning.PostgreSql/v0.73.1-alpha/src/Compze.Internals.TypeIdentifiers.Interning.PostgreSql/CHANGELOG.md#0731-alpha)
    delete it. Run them with every application that uses the database stopped.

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

- **Requires the type id interner at 0.74.0-alpha and its SQL backends at 0.73.0-alpha, breaking releases of theirs, on
  Compze.TypeIdentifiers 0.73.0-alpha.** Raise them together: an earlier backend fails at run time with the new
  interner, and NuGet doesn't warn of it.
  Code that calls the interner directly renames its calls: `ITypeIdInterner.GetInternedIds`,
  `ITypeIdInterner.GetLoadedInternedIds` and `IInternerWriteSession.FindCurrentName`. An assembly that declares its type
  mapper exhaustive writes `IsExhaustive = true` where it wrote `MapsEveryTypeThatCanBeAValue = true`. Stored ids and
  the interner's tables are unchanged.
  See the [interner's changelog](https://github.com/mlidbom/Compze.TypeIdentifiers/blob/Compze.Internals.TypeIdentifiers.Interning/v0.74.0-alpha/src/Compze.Internals.TypeIdentifiers.Interning/CHANGELOG.md#0740-alpha).

## 0.94.0-alpha

- **Requires the Compze.Internals.Sql packages at 0.81.0-alpha, a breaking release of theirs, and the type id interner's
  SQL backends at 0.72.0-alpha.** Raise both together: an earlier backend fails at run time with the new Sql packages,
  and NuGet doesn't warn of it.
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

- **A migration of the domain database's serialized data migrates the tevent store,** whose SQL layer a migration program's
  container declares, where it was refused before: it is refused when the type of a tevent the store reads isn't mapped, and it
  rewrites each such tevent, read at the versions the database is at, as the store writes it now. A tevent that a persisted
  tevent migration replaced or removed, which no read of the store returns, stays at the versions it was stored at, so that an
  application need not map the types it deleted after persisting its tevent migrations. The store has no lock of its own: the
  migration of the inboxes and outboxes takes the endpoints' process locks.
- **Depends on Compze.Teventive.TeventStore,** for its serializer.

## 0.84.0-alpha

- **A container that declares the tevent store's SQL layer checks the database's serialized data versions** as it first uses
  the database, and refuses a database that isn't at its build's versions, with a message that says what to do.
- **A migration of the domain database's serialized data is refused** by a migration program whose container declares the
  tevent store's SQL layer: the tevent store's serialized data can't be migrated yet.
- **Requires Compze.Internals.Sql 0.78.0-alpha (was 0.77.0-alpha), and Compze.Internals.Sql.SerializedData 0.78.0-alpha, a new dependency.**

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

- Requires Compze.Internals.Sql.Common and Compze.Internals.Sql.PostgreSql 0.76.0-alpha (previously 0.75.0-alpha).
- Compze.Internals.TypeIdentifiers.Interning and Compze.Internals.TypeIdentifiers.Interning.PostgreSql 0.71.0-alpha
  replace Compze.TypeIdentifiers.Interning and Compze.TypeIdentifiers.Interning.PostgreSql 0.70.1-alpha.
  Update any direct references and namespace imports. Applications still declare the PostgreSQL domain database
  before the SQL layer, which registers the interner on that database.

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

- **Requires newer patch versions of other Compze packages:** Compze.TypeIdentifiers.Interning 0.70.1-alpha (was 0.70.0-alpha), Compze.TypeIdentifiers.Interning.PostgreSql 0.70.1-alpha (was 0.70.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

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

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.22.1-alpha (was 0.22.0-alpha), Compze.Sql.PostgreSql 0.14.1-alpha (was 0.14.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.11.0-alpha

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
- **Requires newer minor versions of other Compze packages:** Compze.TypeIdentifiers.Interning.PostgreSql 0.7.0-alpha (was 0.6.19-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.22.0-alpha (was 0.21.0-alpha), Compze.Sql.PostgreSql 0.14.0-alpha (was 0.13.2-alpha), Compze.Teventive.TeventStore.Abstractions 0.16.0-alpha (was 0.15.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.10.2-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.21.0-alpha (was 0.20.1-alpha), Compze.Sql.PostgreSql 0.13.2-alpha (was 0.13.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.10.1-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.20.1-alpha (was 0.20.0-alpha), Compze.Sql.PostgreSql 0.13.1-alpha (was 0.13.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.10.0-alpha

- **An assertion that passes no longer builds anything of its failure message.** Those whose messages hold values built the
  message's closure on every call, also when the assertion passed; they now take Compze.Contracts 0.8.0's interpolated message,
  which is formatted only when the assertion fails. The exceptions and their messages are as before.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.20.0-alpha (was 0.19.1-alpha), Compze.Sql.PostgreSql 0.13.0-alpha (was 0.12.11-alpha), Compze.Teventive.TeventStore.Abstractions 0.15.0-alpha (was 0.14.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.9.4-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.19.1-alpha (was 0.19.0-alpha), Compze.Sql.PostgreSql 0.12.11-alpha (was 0.12.10-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.9.3-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.19.0-alpha (was 0.18.4-alpha), Compze.Sql.PostgreSql 0.12.10-alpha (was 0.12.9-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.9.2-alpha

- **Internal: its reads of the database run through Compze.Sql.Common's reading operation,** `UseReader` and `ReadRows`, rather than executing a reader inside `UseCommand`, so that a query that takes long until its result begins to arrive says so in the log. Nothing else a consumer of this package sees changed.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.18.4-alpha (was 0.18.3-alpha), Compze.Sql.PostgreSql 0.12.9-alpha (was 0.12.8-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.9.1-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.18.3-alpha (was 0.18.2-alpha), Compze.Sql.PostgreSql 0.12.8-alpha (was 0.12.7-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.9.0-alpha

- **Cancelling a get for update interrupts the wait for the taggregate's advisory lock,** for Compze.Teventive.TeventStore's get for update that takes a caller's token.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.18.2-alpha (was 0.18.1-alpha), Compze.Sql.PostgreSql 0.12.7-alpha (was 0.12.6-alpha), Compze.Teventive.TeventStore.Abstractions 0.14.1-alpha (was 0.14.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.30-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.TeventStore.Abstractions 0.14.0-alpha (was 0.13.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.29-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.18.1-alpha (was 0.18.0-alpha), Compze.Sql.PostgreSql 0.12.6-alpha (was 0.12.5-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.28-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.18.0-alpha (was 0.17.5-alpha), Compze.Sql.PostgreSql 0.12.5-alpha (was 0.12.4-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.27-alpha

- **Built against Compze.SystemCE 0.1.0-beta,** released from [mlidbom/Compze.Utilities](https://github.com/mlidbom/Compze.Utilities), where the conveniences of Compze.Internals.SystemCE that it uses moved. Nothing a consumer of this package sees changed.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.17.5-alpha (was 0.17.4-alpha), Compze.Sql.PostgreSql 0.12.4-alpha (was 0.12.3-alpha), Compze.Teventive.TeventStore.Abstractions 0.13.2-alpha (was 0.13.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.26-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.17.4-alpha (was 0.17.3-alpha), Compze.Sql.PostgreSql 0.12.3-alpha (was 0.12.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.25-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.17.3-alpha (was 0.17.2-alpha), Compze.Sql.PostgreSql 0.12.2-alpha (was 0.12.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.24-alpha

- Internal: the SQL that reads a tevent's neighbours is a constant. Nothing changes for consumers.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.17.2-alpha (was 0.17.1-alpha), Compze.Sql.PostgreSql 0.12.1-alpha (was 0.12.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.23-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.17.1-alpha (was 0.17.0-alpha), Compze.Sql.PostgreSql 0.12.0-alpha (was 0.11.5-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.22-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.17.0-alpha (was 0.16.4-alpha), Compze.Sql.PostgreSql 0.11.5-alpha (was 0.11.4-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.21-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.16.4-alpha (was 0.16.3-alpha), Compze.Sql.PostgreSql 0.11.4-alpha (was 0.11.3-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.20-alpha

- Internal: says whether a failure is a deadlock victim's, by PostgreSQL's SQLSTATE 40P01, for the tevent store's migrations. Nothing changes for consumers.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.16.3-alpha (was 0.16.2-alpha), Compze.Sql.PostgreSql 0.11.3-alpha (was 0.11.2-alpha), Compze.Teventive.TeventStore.Abstractions 0.13.1-alpha (was 0.13.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.19-alpha

- **Requires newer minor versions of other Compze packages:** Compze.TypeIdentifiers.Interning.PostgreSql 0.6.1-alpha (was 0.5.1-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.16.2-alpha (was 0.16.1-alpha), Compze.Sql.PostgreSql 0.11.2-alpha (was 0.11.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.18-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.16.1-alpha (was 0.16.0-alpha), Compze.Sql.PostgreSql 0.11.1-alpha (was 0.11.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.17-alpha

- **Requires newer minor versions of other Compze packages:** Compze.TypeIdentifiers.Interning.PostgreSql 0.5.0-alpha (was 0.4.20-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.16.0-alpha (was 0.15.0-alpha), Compze.Sql.PostgreSql 0.11.0-alpha (was 0.10.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.16-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.15.0-alpha (was 0.14.0-alpha), Compze.Sql.PostgreSql 0.10.0-alpha (was 0.9.13-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.15-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.14.0-alpha (was 0.13.0-alpha), Compze.Sql.PostgreSql 0.9.13-alpha (was 0.9.12-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.14-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.13.0-alpha (was 0.12.0-alpha), Compze.Sql.PostgreSql 0.9.12-alpha (was 0.9.11-alpha), Compze.Teventive.TeventStore.Abstractions 0.13.0-alpha (was 0.12.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.13-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.12.0-alpha (was 0.11.9-alpha), Compze.Sql.PostgreSql 0.9.11-alpha (was 0.9.10-alpha), Compze.Teventive.TeventStore.Abstractions 0.12.0-alpha (was 0.11.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.12-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.11.9-alpha (was 0.11.8-alpha), Compze.Sql.PostgreSql 0.9.10-alpha (was 0.9.9-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.11-alpha

- **Awaits through `caf()` from Compze.Threading,** where it moved from Compze.Internals.SystemCE. Code of yours that calls `caf()` needs `using Compze.Threading.Tasks;` once this upgrade brings the new Compze.Internals.SystemCE. Nothing else changed.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.11.8-alpha (was 0.11.7-alpha), Compze.Sql.PostgreSql 0.9.9-alpha (was 0.9.8-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.10-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.TeventStore.Abstractions 0.11.0-alpha (was 0.10.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.9-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.11.7-alpha (was 0.11.6-alpha), Compze.Sql.PostgreSql 0.9.8-alpha (was 0.9.7-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.8-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.11.6-alpha (was 0.11.5-alpha), Compze.Sql.PostgreSql 0.9.7-alpha (was 0.9.6-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.7-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.11.5-alpha (was 0.11.4-alpha), Compze.Sql.PostgreSql 0.9.6-alpha (was 0.9.5-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.6-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.11.4-alpha (was 0.11.3-alpha), Compze.Sql.PostgreSql 0.9.5-alpha (was 0.9.4-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.5-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.11.3-alpha (was 0.11.2-alpha), Compze.Sql.PostgreSql 0.9.4-alpha (was 0.9.3-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.4-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.PostgreSql 0.9.3-alpha (was 0.9.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.3-alpha

- **Requires newer minor versions of other Compze packages:** Compze.TypeIdentifiers.Interning 0.5.0-alpha (was 0.3.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.11.2-alpha (was 0.11.1-alpha), Compze.Sql.PostgreSql 0.9.2-alpha (was 0.9.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.2-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.11.1-alpha (was 0.11.0-alpha), Compze.Sql.PostgreSql 0.9.1-alpha (was 0.9.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.1-alpha

- **Requires newer minor versions of other Compze packages:** Compze.TypeIdentifiers.Interning 0.3.0-alpha (was 0.2.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.11.0-alpha (was 0.10.0-alpha), Compze.Sql.PostgreSql 0.9.0-alpha (was 0.8.4-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.0-alpha

- **Internal: built against Compze.Abstractions without `TentityId` and `TaggregateId`,** which this version requires: the previous version fails at runtime beside it, with a `TypeLoadException`. Nothing else changed.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.TeventStore.Abstractions 0.10.0-alpha (was 0.9.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.7.0-alpha

- **Internal: the SQL layer no longer deletes a taggregate's tevents,** which only the removed `ITeventStore.DeleteTaggregate` asked of it.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.10.0-alpha (was 0.9.3-alpha), Compze.Sql.PostgreSql 0.8.4-alpha (was 0.8.3-alpha), Compze.Teventive.TeventStore.Abstractions 0.9.0-alpha (was 0.8.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.6.3-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.9.3-alpha (was 0.9.2-alpha), Compze.Sql.PostgreSql 0.8.3-alpha (was 0.8.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.6.2-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.9.2-alpha (was 0.9.1-alpha), Compze.Sql.PostgreSql 0.8.2-alpha (was 0.8.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.6.1-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.9.1-alpha (not required directly before), Compze.Sql.PostgreSql 0.8.1-alpha (was 0.8.0-alpha or newer), Compze.Teventive.TeventStore.Abstractions 0.8.0-alpha (was 0.8.0-alpha or newer). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.6.0-alpha

- **Getting a taggregate for update no longer deadlocks the connection pool when more units of work wait for the taggregate than the pool has connections.** The store took the taggregate's lock on the transaction's connection, then read its history outside the transaction, on a second connection. With every connection of the pool held by units of work waiting for the lock, the one holding it got no connection for its read, and all of them waited until the pool's timeout, 15 s by default, failed them. The history is now read in the transaction, on its connection. Getting a taggregate for update now requires a transaction at `ReadCommitted`, the isolation level of a unit of work's transaction, and throws naming the transaction's level otherwise: at a higher level, the read would miss the tevents that units of work committed after the transaction's first statement.
- **Requires newer minor versions of other Compze packages:** Compze.Sql.PostgreSql 0.8.0-alpha (was 0.7.0-alpha), Compze.TypeIdentifiers.Interning.PostgreSql 0.4.0-alpha (was 0.3.1-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.5.0-alpha

- **Reads a taggregate's history for update asynchronously,** for Compze.Teventive.TeventStore's part of `ITaggregateStoreUpdater.GetForUpdateAsync`: `pg_advisory_xact_lock` waits for the taggregate's lock holding no thread. Requires the Compze.Teventive.TeventStore.Abstractions released with it.
- **Requires newer minor versions of other Compze packages:** Compze.Sql.PostgreSql 0.7.0-alpha (was 0.6.0-alpha), Compze.Teventive.TeventStore.Abstractions 0.8.0-alpha (was 0.7.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.4.1-alpha

- **Saving a taggregate's tevents no longer waits for a free thread-pool thread.** Each tevent was inserted by one synchronous command of two statements, an INSERT and an UPDATE, and Npgsql 9 sends the second and later statements of a synchronous command, and flushes the command, from the thread pool, while the calling thread waits for the answer. With every pool thread busy, as under many units of work at once, the database received nothing until the pool added a thread, and each save waited for it. Each statement is now a command of its own, and a tevent migration sets the tevents' effective versions in one statement, rather than one per tevent in one command.
- **Requires newer minor versions of other Compze packages:** Compze.Sql.PostgreSql 0.6.0-alpha (was 0.5.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.4.0-alpha

- **Internal support for Compze.Teventive.TeventStore's deleted taggregates; nothing public changes:** the store reads the type of each taggregate's last tevent, to tell the histories that end with an `ITaggregateDeletedTevent`. An application that upgrades Compze.Teventive.TeventStore to 0.7.0-alpha must upgrade this package too: the earlier version fails against it at runtime.
- **Requires newer minor versions of other Compze packages:** Compze.Teventive.TeventStore.Abstractions 0.7.0-alpha (was 0.6.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.3.0-alpha

- **Targets .NET 11 (`net11.0`) instead of .NET 10, and is compiled with runtime async:** the runtime, instead of state machines the compiler generates, suspends and resumes its async methods, so live stack traces show the real call chain. An application that uses this version must target .NET 11.
- **Requires newer minor versions of other Compze packages:** Compze.Sql.PostgreSql 0.5.0-alpha (was 0.4.0-alpha), Compze.Teventive.TeventStore.Abstractions 0.6.0-alpha (was 0.5.0-alpha), Compze.TypeIdentifiers.Interning 0.2.0-alpha (was 0.1.1-alpha), Compze.TypeIdentifiers.Interning.PostgreSql 0.3.0-alpha (was 0.2.1-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.2.1-alpha

- The package shows only its registrar: every plumbing type is internal, reachable by the Compze packages granted `InternalsVisibleTo` and by nothing else.
- The visibility sweep reaches this package: non-public machinery moves below `_internal`/`_private` namespace sections — the markers that replaced the old `Internal`/`Private` spelling — and types and members are narrowed to the least visibility that compiles.

## 0.2.0-alpha

- The namespaces caught up with the package rename: `Compze.Tessaging.Teventive.TeventStore.*` is now `Compze.Teventive.TeventStore.PostgreSql.*` — the namespaces this package's name has promised all along.
- `PgSqlTeventStoreSqlLayer()` contributes its schema-creation SQL through the engine's schema-contribution seam (`PgSqlSchemaContribution`) — schema wiring vanishes from composing layers, and the public `SchemaCreationSql` property is removed.
- `PgSqlTeventStoreSqlLayer()` demands the type-id interner itself (`PgSqlTypeIdInterner()`) — interner wiring vanishes from composing layers.

## 0.1.0-alpha

- Initial pre-release
