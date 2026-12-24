# Changelog

All notable changes to Compze.Tessaging.MicrosoftSql will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/).

## 0.116.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.115.0-alpha

- **Fixed: two endpoints could receive two of the same exactly-once tevents in opposite orders.** It took a unit of work that was rolled
  back and attempted again with the same tevents, and the outbox reading what waited to be sent in the instant between two
  of the rows that the second attempt wrote. Each endpoint still received every tevent once.
- **Two new tables for each exactly-once endpoint,** `«Name»_OutboxHeldTevents` and `«Name»_OutboxHeldTeventTypeClosures`, created as the
  endpoint starts, also in an existing database. The outbox stores in them which exactly-once tevents it holds for endpoints that
  are required and not discovered yet. Compze.Tessaging's changelog says more.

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
  - Compze.Internals.TransactionsBX 0.80.0-alpha (was 0.79.0-alpha)

## 0.113.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.112.0-alpha

- **Fixed: once an endpoint had stranded a tessage, its outbox stored everything it delivered to the same receiver
  afterwards, for good.** Compze.Tessaging's changelog says more.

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

- **An exactly-once endpoint doesn't start while it still has to send a tessage whose type is gone from its code, and one goes on
  sending when a tessage that its receiver already has is missing from its outbox.** Compze.Tessaging's changelog says what
  changes, and what to look for before you upgrade.

## 0.104.0-alpha

- **Fixed: a failed tessage whose type was gone from the code could stop its endpoint, or prevent its failed tessages from
  being listed.** Compze.Tessaging's changelog says what changes. This package now requires
  Compze.Internals.TypeIdentifiers.Interning 0.75.0-alpha, which finds the last known name of such a type.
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
  spelling.** An endpoint that received a tevent of that type then stopped, and stopped again after each start, with
  an exception saying that the type "is already recorded under interned id(s) …, but none of their stored spellings
  resolve in this deployment".
  The id and its spelling are now stored together or not at all. The fix is in
  Compze.Internals.TypeIdentifiers.Interning.MicrosoftSql 0.73.1-alpha, which this package now requires.
  - **Upgrading doesn't repair a database that already has such an id.** Two statements in the
    [interner backend's changelog](https://github.com/mlidbom/Compze.TypeIdentifiers/blob/Compze.Internals.TypeIdentifiers.Interning.MicrosoftSql/v0.73.1-alpha/src/Compze.Internals.TypeIdentifiers.Interning.MicrosoftSql/CHANGELOG.md#0731-alpha)
    delete it. Run them with every application that uses the database stopped.
- **An endpoint stores the tessage types a peer handles with one `INSERT`,** where each type had an `INSERT` and a
  parameter of its own. What is stored is the same.
  - **Connecting to a peer is faster.** SQL Server compiled the old statement anew, in each database, whenever the number
    of types changed. For 226 types, that first save took 174 to 192 ms, and takes 3 to 16 ms now. Later saves took 15 to
    20 ms, and take 7 to 8 ms.
  - **Fixed: an endpoint couldn't connect to a peer that handles more than about 2,100 types.** SQL Server allows a command
    no more than 2,100 parameters.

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

- **Breaking for stored data: what Tessaging stores of at-least-once tommands is in typed columns, no longer JSON.**
  Compze converts nothing. Only an endpoint with handlers for at-least-once tommands has rows to convert, and the
  following has to be done before this version runs it:
  - **The ownership of its tommand runner:** the table `«endpoint»_TommandRunner`, which stored it as JSON in one
    column, is replaced by `«endpoint»_TommandRunnerOwnership`, which this version creates. Stop the endpoint cleanly,
    then drop `«endpoint»_TommandRunner`. The new table gets a fresh row.
  - **Each tommand's current attempt:** the table `«endpoint»_TommandAttempts` is gone. The attempt is stored in six
    new nullable columns of `«endpoint»_InboxTessages`: `AttemptNumber`, `AttemptGeneration`, `AttemptPhase`,
    `RetryDueUtc`, `LastFailureUtc` and `LastFailureWasTimeout`, beside the inbox's own columns for the count of
    failures, the failing time and the last exception. Add the six columns to the existing inbox table as this
    version's schema declares them, copy the values of each row of `«endpoint»_TommandAttempts` into its tommand's
    inbox row, and drop `«endpoint»_TommandAttempts`.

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

- **A migration of the domain database's serialized data migrates the inboxes and outboxes** of every endpoint in the
  database's catalog, whose SQL layer a migration program's container declares: it takes each endpoint's process lock, and is
  refused while an endpoint runs; it is refused when a stored tessage's type isn't mapped, saying of a type whose tessages are
  all delivered that they may be deleted instead; and it rewrites each stored tessage, read at the versions the database is
  at as the endpoint reads it, as the endpoint writes it now. A tevent the endpoint scheduled to publish is rewritten too.
- **A container that declares the Tessaging SQL layer checks the database's serialized data versions** as it first uses the
  database, and refuses a database that isn't at its build's versions, with a message that says what to do.
- **The Tessaging SQL layer works in a container that hosts no endpoint,** such as a migration program's: such a container
  creates no endpoint tables, and uses those the endpoints created.
- **Requires Compze.Internals.Sql 0.78.0-alpha (was 0.77.0-alpha), and Compze.Internals.Sql.SerializedData 0.78.0-alpha, a new dependency:** what a store's migrator implements.

## 0.83.0-alpha

- Deletes what an exactly-once endpoint's inbox has handled and its outbox has delivered: see Compze.Tessaging's changelog.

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

- Requires Compze.Internals.Sql.Common and Compze.Internals.Sql.MicrosoftSql 0.76.0-alpha (previously 0.75.0-alpha).
- Compze.Internals.TypeIdentifiers.Interning and Compze.Internals.TypeIdentifiers.Interning.MicrosoftSql 0.71.0-alpha
  replace Compze.TypeIdentifiers.Interning and Compze.TypeIdentifiers.Interning.MicrosoftSql 0.70.1-alpha.
  Update any direct references and namespace imports. Applications still declare the SQL Server domain database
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

- **Requires newer patch versions of other Compze packages:** Compze.TypeIdentifiers.Interning 0.70.1-alpha (was 0.70.0-alpha), Compze.TypeIdentifiers.Interning.MicrosoftSql 0.70.1-alpha (was 0.70.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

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

## 0.11.8-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.63.2-alpha (was 0.63.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.11.7-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.63.1-alpha (was 0.63.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.11.6-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.63.0-alpha (was 0.62.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.11.5-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.62.0-alpha (was 0.61.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.11.4-alpha

- The outbox records the time of a failed delivery attempt on the sending endpoint's registered clock.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.22.1-alpha (was 0.22.0-alpha), Compze.Sql.MicrosoftSql 0.14.1-alpha (was 0.14.0-alpha), Compze.Tessaging 0.61.0-alpha (was 0.60.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.11.3-alpha

- **SQL Server journal steps share the tommand runner lock.** Independent tommands can record their
  results concurrently while a change of runner still waits for their transactions to finish.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.60.1-alpha (was 0.60.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.11.2-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.60.0-alpha (was 0.59.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.11.1-alpha

- **Exactly-once delivery in batches** uses one SQL Server command to admit the batch and one update
  to mark it received. The existing inbox and outbox tables need no changes.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.59.1-alpha (was 0.59.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.11.0-alpha

- **Breaking: the outbox's dispatching table changes,** for the sending endpoint to give committed tessages their places in
  their receivers' delivery streams (see Compze.Tessaging's changelog). Its `DeliveryStreamSequenceNumber` column allows
  null, which a row holds until it has its place, and a new index finds such rows. Recreate the outbox's tables, or alter
  them before running this version: drop the constraint `IX_«Prefix»_OutboxStreamPosition`, make the column
  `bigint NULL`, create `IX_«Prefix»_OutboxStreamPosition` again as a unique index on
  `(EndpointId, DeliveryStreamSequenceNumber) WHERE DeliveryStreamSequenceNumber IS NOT NULL`, and create
  `IX_«Prefix»_OutboxUnnumbered` on `(TessageId, EndpointId) INCLUDE (IsStranded, DeliveryStreamSequenceNumber) WHERE DeliveryStreamSequenceNumber IS NULL`.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.59.0-alpha (was 0.58.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.10.3-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.58.0-alpha (was 0.57.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.10.2-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.57.2-alpha (was 0.57.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.10.1-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.57.1-alpha (was 0.57.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.10.0-alpha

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
- **Requires newer minor versions of other Compze packages:** Compze.TypeIdentifiers.Interning.MicrosoftSql 0.7.0-alpha (was 0.6.19-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.22.0-alpha (was 0.21.0-alpha), Compze.Sql.MicrosoftSql 0.14.0-alpha (was 0.13.14-alpha), Compze.Tessaging 0.57.0-alpha (was 0.56.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.9.14-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.56.2-alpha (was 0.56.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.9.13-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.56.1-alpha (was 0.56.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.9.12-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.56.0-alpha (was 0.55.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.9.11-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.55.1-alpha (was 0.55.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.9.10-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.55.0-alpha (was 0.54.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.9.9-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.54.1-alpha (was 0.54.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.9.8-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.54.0-alpha (was 0.53.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.9.7-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.53.0-alpha (was 0.52.4-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.9.6-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.52.4-alpha (was 0.52.3-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.9.5-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.52.3-alpha (was 0.52.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.9.4-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.52.2-alpha (was 0.52.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.9.3-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.52.1-alpha (was 0.52.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.9.2-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.21.0-alpha (was 0.20.1-alpha), Compze.Sql.MicrosoftSql 0.13.14-alpha (was 0.13.13-alpha), Compze.Tessaging 0.52.0-alpha (was 0.51.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.9.1-alpha

- **Nothing a consumer of this package sees changed:** it names the domain database the endpoint's process lock is in, and its server, for Compze.Tessaging's refusals of an endpoint's claim.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.20.1-alpha (was 0.20.0-alpha), Compze.Sql.MicrosoftSql 0.13.13-alpha (was 0.13.12-alpha), Compze.Tessaging 0.51.1-alpha (was 0.51.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.9.0-alpha

- **An assertion that passes no longer builds anything of its failure message.** Those whose messages hold values built the
  message's closure on every call, also when the assertion passed; they now take Compze.Contracts 0.8.0's interpolated message,
  which is formatted only when the assertion fails. The exceptions and their messages are as before.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.20.0-alpha (was 0.19.1-alpha), Compze.Sql.MicrosoftSql 0.13.12-alpha (was 0.13.11-alpha), Compze.Tessaging 0.51.0-alpha (was 0.50.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.83-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.19.1-alpha (was 0.19.0-alpha), Compze.Sql.MicrosoftSql 0.13.11-alpha (was 0.13.10-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.82-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.19.0-alpha (was 0.18.4-alpha), Compze.Sql.MicrosoftSql 0.13.10-alpha (was 0.13.9-alpha), Compze.Tessaging 0.50.0-alpha (was 0.49.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.81-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.49.0-alpha (was 0.48.5-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.80-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.48.5-alpha (was 0.48.4-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.79-alpha

- **Internal: its reads of the database run through Compze.Sql.Common's reading operation,** `UseReader` and `ReadRows`, rather than executing a reader inside `UseCommand`, so that a query that takes long until its result begins to arrive says so in the log. Nothing else a consumer of this package sees changed.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.18.4-alpha (was 0.18.3-alpha), Compze.Sql.MicrosoftSql 0.13.9-alpha (was 0.13.8-alpha), Compze.Tessaging 0.48.4-alpha (was 0.48.3-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.78-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.48.3-alpha (was 0.48.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.77-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.48.2-alpha (was 0.48.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.76-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.18.3-alpha (was 0.18.2-alpha), Compze.Sql.MicrosoftSql 0.13.8-alpha (was 0.13.7-alpha), Compze.Tessaging 0.48.1-alpha (was 0.48.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.75-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.48.0-alpha (was 0.47.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.74-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.18.2-alpha (was 0.18.1-alpha), Compze.Sql.MicrosoftSql 0.13.7-alpha (was 0.13.6-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.73-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.18.1-alpha (was 0.18.0-alpha), Compze.Sql.MicrosoftSql 0.13.6-alpha (was 0.13.5-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.72-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.47.0-alpha (was 0.46.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.71-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.18.0-alpha (was 0.17.5-alpha), Compze.Sql.MicrosoftSql 0.13.5-alpha (was 0.13.4-alpha), Compze.Tessaging 0.46.0-alpha (was 0.45.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.70-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.45.0-alpha (was 0.44.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.69-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.17.5-alpha (was 0.17.4-alpha), Compze.Sql.MicrosoftSql 0.13.4-alpha (was 0.13.3-alpha), Compze.Tessaging 0.44.1-alpha (was 0.44.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.68-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.44.0-alpha (was 0.43.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.67-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.43.1-alpha (was 0.43.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.66-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.17.4-alpha (was 0.17.3-alpha), Compze.Sql.MicrosoftSql 0.13.3-alpha (was 0.13.2-alpha), Compze.Tessaging 0.43.0-alpha (was 0.42.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.65-alpha

- Internal: the endpoint catalog takes the endpoint's process lock asking its holder to hand it over, and tells who asks for it, for `ExactlyOnceEndpointBuilder.HandsOverBetweenProcesses`. Nothing changes for consumers.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.17.3-alpha (was 0.17.2-alpha), Compze.Sql.MicrosoftSql 0.13.2-alpha (was 0.13.1-alpha), Compze.Tessaging 0.42.0-alpha (was 0.41.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.64-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.41.0-alpha (was 0.40.3-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.63-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.40.3-alpha (was 0.40.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.62-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.40.2-alpha (was 0.40.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.61-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.17.2-alpha (was 0.17.1-alpha), Compze.Sql.MicrosoftSql 0.13.1-alpha (was 0.13.0-alpha), Compze.Tessaging 0.40.1-alpha (was 0.40.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.60-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.17.1-alpha (was 0.17.0-alpha), Compze.Sql.MicrosoftSql 0.13.0-alpha (was 0.12.6-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.59-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.17.0-alpha (was 0.16.4-alpha), Compze.Sql.MicrosoftSql 0.12.6-alpha (was 0.12.5-alpha), Compze.Tessaging 0.40.0-alpha (was 0.39.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.58-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.39.0-alpha (was 0.38.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.57-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.38.0-alpha (was 0.37.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.56-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.37.1-alpha (was 0.37.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.55-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.16.4-alpha (was 0.16.3-alpha), Compze.Sql.MicrosoftSql 0.12.5-alpha (was 0.12.4-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.54-alpha

- An endpoint on SQL Server tells Compze.Tessaging a typermedia tommand handler's deadlock by SQL Server's error 1205, so that the handler is run again after it, and after no other failure: see Compze.Tessaging's changelog.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.16.3-alpha (was 0.16.2-alpha), Compze.Sql.MicrosoftSql 0.12.4-alpha (was 0.12.3-alpha), Compze.Tessaging 0.37.0-alpha (was 0.36.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.53-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.16.2-alpha (was 0.16.1-alpha), Compze.Sql.MicrosoftSql 0.12.3-alpha (was 0.12.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.52-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.36.0-alpha (was 0.35.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.51-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.35.0-alpha (was 0.34.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.50-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.34.1-alpha (was 0.34.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.49-alpha

- **Requires newer minor versions of other Compze packages:** Compze.TypeIdentifiers.Interning.MicrosoftSql 0.6.0-alpha (was 0.5.2-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.34.0-alpha (was 0.33.5-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.48-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.33.5-alpha (was 0.33.4-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.47-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.33.4-alpha (was 0.33.3-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.46-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.33.3-alpha (was 0.33.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.45-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.33.2-alpha (was 0.33.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.44-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.33.1-alpha (was 0.33.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.43-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.16.1-alpha (was 0.16.0-alpha), Compze.Sql.MicrosoftSql 0.12.2-alpha (was 0.12.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.42-alpha

- Internal: the outbox delivery stream counter's cancellation workaround moved into Compze.Sql.MicrosoftSql. Behavior is unchanged.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.MicrosoftSql 0.12.1-alpha (was 0.12.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.41-alpha

- Cancelling an exactly-once outbox save interrupts its wait for an earlier transaction to release the receiver's delivery stream counter, even when cancellation arrives as SqlClient starts the command.

## 0.8.40-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.33.0-alpha (was 0.32.4-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.39-alpha

- **Requires newer minor versions of other Compze packages:** Compze.TypeIdentifiers.Interning.MicrosoftSql 0.5.0-alpha (was 0.4.19-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.16.0-alpha (was 0.15.0-alpha), Compze.Sql.MicrosoftSql 0.12.0-alpha (was 0.11.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.38-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.32.4-alpha (was 0.32.3-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.37-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.15.0-alpha (was 0.14.0-alpha), Compze.Sql.MicrosoftSql 0.11.0-alpha (was 0.10.12-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.36-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.32.3-alpha (was 0.32.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.35-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.32.2-alpha (was 0.32.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.34-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.32.1-alpha (was 0.32.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.33-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.14.0-alpha (was 0.13.0-alpha), Compze.Sql.MicrosoftSql 0.10.12-alpha (was 0.10.11-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.32-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.13.0-alpha (was 0.12.0-alpha), Compze.Sql.MicrosoftSql 0.10.11-alpha (was 0.10.10-alpha), Compze.Tessaging 0.32.0-alpha (was 0.31.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.31-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.31.0-alpha (was 0.30.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.30-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.30.0-alpha (was 0.29.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.29-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.29.0-alpha (was 0.28.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.28-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.12.0-alpha (was 0.11.9-alpha), Compze.Sql.MicrosoftSql 0.10.10-alpha (was 0.10.9-alpha), Compze.Tessaging 0.28.0-alpha (was 0.27.5-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.27-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.27.5-alpha (was 0.27.4-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.26-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.11.9-alpha (was 0.11.8-alpha), Compze.Sql.MicrosoftSql 0.10.9-alpha (was 0.10.8-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.25-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.27.4-alpha (was 0.27.3-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.24-alpha

- **Awaits through `caf()` from Compze.Threading,** where it moved from Compze.Internals.SystemCE. Code of yours that calls `caf()` needs `using Compze.Threading.Tasks;` once this upgrade brings the new Compze.Internals.SystemCE. Nothing else changed.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.11.8-alpha (was 0.11.7-alpha), Compze.Sql.MicrosoftSql 0.10.8-alpha (was 0.10.7-alpha), Compze.Tessaging 0.27.3-alpha (was 0.27.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.23-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.27.2-alpha (was 0.27.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.22-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.27.1-alpha (was 0.27.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.21-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.27.0-alpha (was 0.26.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.20-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.11.7-alpha (was 0.11.6-alpha), Compze.Sql.MicrosoftSql 0.10.7-alpha (was 0.10.6-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.19-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.11.6-alpha (was 0.11.5-alpha), Compze.Sql.MicrosoftSql 0.10.6-alpha (was 0.10.5-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.18-alpha

- **Internal:** numbers an exactly-once endpoint's tables when its domain database comes from a test database pool that sets the schemas up, and has the endpoint create its schema manager as it is built.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.11.5-alpha (was 0.11.4-alpha), Compze.Sql.MicrosoftSql 0.10.5-alpha (was 0.10.4-alpha), Compze.Tessaging 0.26.2-alpha (was 0.26.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.17-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.26.1-alpha (was 0.26.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.16-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.11.4-alpha (was 0.11.3-alpha), Compze.Sql.MicrosoftSql 0.10.4-alpha (was 0.10.3-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.15-alpha

- Persists nontransactional tommand runner ownership, attempts and retry decisions in the domain database.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.26.0-alpha (was 0.25.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.14-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.11.3-alpha (was 0.11.2-alpha), Compze.Sql.MicrosoftSql 0.10.3-alpha (was 0.10.2-alpha), Compze.Tessaging 0.25.2-alpha (was 0.25.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.13-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.25.1-alpha (was 0.25.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.12-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.25.0-alpha (was 0.24.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.11-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.24.0-alpha (was 0.23.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.10-alpha

- The synchronous `Publish` and `Send` of Compze.Tessaging write an exactly-once tevent's or tommand's outbox rows, and a tommand's admission to the endpoint's own inbox, with synchronous commands in the caller's transaction: the same rows, in the same order, as `PublishAsync` and `SendAsync`.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.23.0-alpha (was 0.22.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.9-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.11.2-alpha (was 0.11.1-alpha), Compze.Sql.MicrosoftSql 0.10.2-alpha (was 0.10.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.8-alpha

- The cancellation token of an endpoint's start reaches the commands that scan the inbox for the tessages it has not finished handling and that load the peers the endpoint remembers.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.22.0-alpha (was 0.21.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.7-alpha

- **Requires newer minor versions of other Compze packages:** Compze.TypeIdentifiers.Interning 0.5.0-alpha (was 0.4.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.21.2-alpha (was 0.21.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.6-alpha

- **Requires newer minor versions of other Compze packages:** Compze.TypeIdentifiers.Interning 0.4.0-alpha (was 0.3.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.21.1-alpha (was 0.21.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.5-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.21.0-alpha (was 0.20.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.4-alpha

- **Fixed:** the inbox recovery scan waits for outstanding writes to settle before selecting unhandled tessages and reading their failed-try history. A lost acknowledgement during the preceding endpoint process can no longer make recovery skip a locked tessage or read an obsolete retry count.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.20.2-alpha (was 0.20.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.3-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.20.1-alpha (was 0.20.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.2-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.20.0-alpha (was 0.19.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.1-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.11.1-alpha (was 0.11.0-alpha), Compze.Sql.MicrosoftSql 0.10.1-alpha (was 0.10.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.0-alpha

- Peer recording and delivery-stream reads honour cancellation while their database operations are pending.
- Inbox claims, success and failure writes, failed-tessage paging and retries honour the receiver's stopping token.
- Exactly-once outbox writes and inbox admission of deferred tommands sent to the endpoint itself honour the sender's cancellation.
- **Breaking:** the inbox table gains the nullable integer column `FailedWrappedTeventTypeId`. Recreate existing inbox tables or add the column before running this version.
- Index the inbox's failed tessages by mark time and inbox row ID for ordered administration pages.
- The inbox can resolve an uncertain failed-try or terminal-mark write by reading that row after its writer's transaction ends.
- **Requires newer minor versions of other Compze packages:** Compze.TypeIdentifiers.Interning 0.3.0-alpha (was 0.2.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.11.0-alpha (was 0.10.0-alpha), Compze.Sql.MicrosoftSql 0.10.0-alpha (was 0.9.0-alpha), Compze.Tessaging 0.19.0-alpha (was 0.18.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.7.2-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.18.0-alpha (was 0.17.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.7.1-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.17.0-alpha (was 0.16.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.7.0-alpha

- **The inbox table's `ExceptionTessage` column is named `ExceptionMessage`:** it holds the message of the exception the last failed try of a tessage's handling failed with. An existing database's inbox table, `<endpoint name>_InboxTessages`, has the column under its old name: rename it, or recreate the database.
- **The inbox table has a `MarkedFailedUtc` column:** when a tessage was marked failed, as its retry policy gave up on it, for the endpoint's administration to show. An existing database's inbox table, `<endpoint name>_InboxTessages`, lacks it: add it as `datetime2 NULL`, or recreate the database.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.10.0-alpha (was 0.9.3-alpha), Compze.Sql.MicrosoftSql 0.9.0-alpha (was 0.8.3-alpha), Compze.Tessaging 0.16.0-alpha (was 0.15.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.6.2-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.9.3-alpha (was 0.9.2-alpha), Compze.Sql.MicrosoftSql 0.8.3-alpha (was 0.8.2-alpha), Compze.Tessaging 0.15.2-alpha (was 0.15.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.6.1-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.9.2-alpha (was 0.9.1-alpha), Compze.Sql.MicrosoftSql 0.8.2-alpha (was 0.8.1-alpha), Compze.Tessaging 0.15.1-alpha (was 0.15.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.6.0-alpha

- **The inbox admits a tommand an endpoint sends a deferred handler of its own (Compze.Tessaging 0.14.0-alpha), within the sender's transaction:** the inbox's admissions table, `<endpoint name>_InboxDeliveryStreamAdmissions`, gets a row whose sender is the endpoint itself, created when the endpoint starts, whose lock makes the sends to the endpoint itself commit one after another.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.9.1-alpha (not required directly before), Compze.Sql.MicrosoftSql 0.8.1-alpha (was 0.8.0-alpha or newer), Compze.Tessaging 0.15.0-alpha (was 0.14.0-alpha or newer). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.5.0-alpha

- **The inbox table has a `FailingTimeMilliseconds` column:** how long a tessage's handling has been failing, recorded with each failed try, so that an exactly-once endpoint's retries carry across restarts. An existing database's inbox table, `<endpoint name>_InboxTessages`, lacks it: add it as `bigint NOT NULL DEFAULT 0`, or recreate the database.
- **Requires newer minor versions of other Compze packages:** Compze.Sql.MicrosoftSql 0.8.0-alpha (was 0.6.1-alpha), Compze.Tessaging 0.14.0-alpha (was 0.12.1-alpha), Compze.TypeIdentifiers.Interning.MicrosoftSql 0.4.0-alpha (was 0.3.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.4.2-alpha

- **The endpoint catalog no longer has a `LockHolderDescription` column:** the holder of an endpoint's process lock records itself in the domain database's `DatabaseProcessLockHolder` table, as every holder of the domain database's process locks does. An existing database keeps the column, which nothing writes any more.
- **Requires newer minor versions of other Compze packages:** Compze.Tessaging 0.12.1-alpha (was 0.11.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.4.1-alpha

- **Starting an endpoint creates the database's tables synchronously, blocking the starting thread once, at the database's first use,** as Compze.Sql.MicrosoftSql's schema creation is now synchronous for every caller: see its changelog for why. Nothing public changes.
- **Requires newer minor versions of other Compze packages:** Compze.Sql.MicrosoftSql 0.6.0-alpha (was 0.5.0-alpha), Compze.Tessaging 0.11.0-alpha (was 0.9.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.4.0-alpha

- **Targets .NET 11 (`net11.0`) instead of .NET 10, and is compiled with runtime async:** the runtime, instead of state machines the compiler generates, suspends and resumes its async methods, so live stack traces show the real call chain. An application that uses this version must target .NET 11.
- **Requires newer minor versions of other Compze packages:** Compze.Sql.MicrosoftSql 0.5.0-alpha (was 0.4.0-alpha), Compze.Tessaging 0.9.0-alpha (was 0.5.0-alpha), Compze.TypeIdentifiers.Interning 0.2.0-alpha (was 0.1.1-alpha), Compze.TypeIdentifiers.Interning.MicrosoftSql 0.3.0-alpha (was 0.2.1-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.3.0-alpha

- The tessaging sql layers store in the endpoint's prefixed table-set (`EndpointTableSet`, resolved from the container): the inbox, outbox, outbox-dispatching, and peer-memory tables are per-endpoint prefixed (`«EndpointName»_InboxTessages`), so any number of endpoints store side by side in one domain database, and `SchemaCreationSql` became a function of the table-set. New: `MsSqlEndpointCatalogSqlLayer` — the domain database's one shared, deliberately unprefixed `EndpointCatalog` table recording each endpoint and the process holding its lock (insert-if-absent race-safe via `UPDLOCK, HOLDLOCK`).
- The tessaging SQL layer implementations are async end to end (`SaveTessageAsync`, `MarkAsReceivedAsync`, `GetUndeliveredTessagesForEndpointAsync`, the inbox marks, the peer-registry members — matching the now-async `ITessagingSqlLayer`): exactly-once tessaging is database I/O, and synchrony-follows-the-type reaches the storage first. Same SQL, async command and reader plumbing.
- `MsSqlDomainDatabase(connectionStringName)` on `ExactlyOnceEndpointBuilder`: declares that the domain database this endpoint joins is SQL Server, filling the exactly-once endpoint's one domain-database parameter with the whole engine pairing — the connection pool, the type-id interner Tessaging's sql layers share, and Tessaging's SQL Server inbox/outbox sql layers.
- **The storage follows the reliability work.** The endpoint catalog's sql layer carries a process **lock** rather than a lease — the heartbeat claim/renew/release statements are gone, replaced by a session-scoped lock held for the holder's lifetime. Two new per-endpoint tables serve exactly-once in-order delivery: the outbox's per-receiver delivery-stream counters and the inbox's delivery-stream admissions. The handling execution takes a row-level claim on its inbox row inside the handling transaction, and the inbox recovery scan re-enqueues admitted-but-unhandled tessages at start.
- The package shows only its registrar: every plumbing type is internal, reachable by the Compze packages granted `InternalsVisibleTo` and by nothing else.
- The visibility sweep reaches this package: non-public machinery moves below `_internal`/`_private` namespace sections — the markers that replaced the old `Internal`/`Private` spelling — and types and members are narrowed to the least visibility that compiles.

## 0.2.0-alpha

- `MsSqlTessagingSqlLayer()` demands the SQL Server type-id interner itself (`MsSqlTypeIdInterner()`) — interner wiring vanishes from composing layers.
- `AddExactlyOnceTessaging(compose)` on `EndpointFoundation<MsSqlEndpointDatabase>`: adds exactly-once Tessaging to an endpoint whose database is SQL Server, registering Tessaging's SQL Server inbox/outbox sql layers — the engine pairing is routed by the compiler through the foundation's type.

## 0.1.0-alpha

- Initial pre-release
