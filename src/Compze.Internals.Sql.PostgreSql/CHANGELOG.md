# Changelog

All notable changes to Compze.Internals.Sql.PostgreSql, named Compze.Sql.PostgreSql from 0.4.0-alpha to 0.72.0-alpha, will be
documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/).

## 0.75.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.74.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.73.0-alpha

- What Compze's SQL backends use is public, for implementing storage for Compze components: the connection pools and their
  connections, the command helpers, the schema contributions, the database process locks and their registrations. It moved out
  of the `_internal` namespaces, into `Connections`, `Commands`, `Schema`, `ProcessLocks`, `TestPools` and `Wiring`. The
  package grants its internals to no Compze backend any more.
- **Breaking: renamed back to Compze.Internals.Sql.PostgreSql, from Compze.Sql.PostgreSql.** Internals marks a package for building
  Compze components, as this one is for their storage. Its namespaces are `Compze.Internals.Sql.PostgreSql.*`. The domain
  database declarations, `PgSqlDomainDatabase(...)`, stayed in Compze.Sql.PostgreSql, which applications reference and which
  references this package.

## 0.72.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.71.0-alpha

- **Requires newer patch versions of other Compze packages:** Compze.TypeIdentifiers.Interning.PostgreSql 0.70.1-alpha (was 0.70.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.70.1-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.70.0-alpha

- The domain database serves the type-id interner as its `IPgSqlTypeIdInternerDatabase`, with the interner's tables in its schema,
  when a feature backend that stores type ids registers. The interner runs on copies of Compze.Sql of its own, which this package
  no longer grants its internals to.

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

## 0.14.1-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.22.1-alpha (was 0.22.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.14.0-alpha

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
- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.18.0-alpha (was 0.17.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.22.0-alpha (was 0.21.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.13.2-alpha

- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.17.0-alpha (was 0.16.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.21.0-alpha (was 0.20.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.13.1-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.20.1-alpha (was 0.20.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.13.0-alpha

- **An assertion that passes no longer builds anything of its failure message.** Those whose messages hold values built the
  message's closure on every call, also when the assertion passed; they now take Compze.Contracts 0.8.0's interpolated message,
  which is formatted only when the assertion fails. The exceptions and their messages are as before.
- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.16.0-alpha (was 0.15.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.20.0-alpha (was 0.19.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.12.11-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.19.1-alpha (was 0.19.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.12.10-alpha

- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.15.0-alpha (was 0.14.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.19.0-alpha (was 0.18.4-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.12.9-alpha

- **Internal: its connections carry their driver's reader type,** for Compze.Sql.Common's reading operation, and its wrappers of the readers executed on a command are gone. Nothing a consumer of this package sees changed.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.18.4-alpha (was 0.18.3-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.12.8-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.18.3-alpha (was 0.18.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.12.7-alpha

- **Internal: the asynchronous reader helpers take a cancellation token,** for Compze.Teventive.TeventStore's get for update. Nothing a consumer of this package sees changed.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.18.2-alpha (was 0.18.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.12.6-alpha

- **Database process locks read who holds or asks for a lock on a session of their own pool,** "Compze process locks", in Compze.Sql.Common, which this version requires, never on the database's pool, which units of work hold their transactions' connections from.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.18.1-alpha (was 0.18.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.12.5-alpha

- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.14.0-alpha (was 0.13.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.18.0-alpha (was 0.17.5-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.12.4-alpha

- **Built against Compze.SystemCE 0.1.0-beta,** released from [mlidbom/Compze.Utilities](https://github.com/mlidbom/Compze.Utilities), where the conveniences of Compze.Internals.SystemCE that it uses moved. Nothing a consumer of this package sees changed.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.17.5-alpha (was 0.17.4-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.12.3-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.17.4-alpha (was 0.17.3-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.12.2-alpha

- Internal: tests whether a database process lock is held, taking nothing, for Compze.Tessaging's endpoints that hand over between processes. Nothing changes for consumers.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.17.3-alpha (was 0.17.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.12.1-alpha

- Internal: compares through Compze.Internals.SystemCE's ordinal helpers. Nothing changes for consumers.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.17.2-alpha (was 0.17.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.12.0-alpha

- **New: `PgSqlDomainDatabase(databaseName, connectionString)` declares the domain database given its connection string,** for a program that knows it: no `IConfigurationParameterProvider` needs to hand the string over. The name stays required: in a root that selects test databases first, with `PgSqlTestDatabases()`, the declaration gets the test database reserved for that name, as a declaration by a connection string's name does, and the connection string is never used. Selecting test databases after such a declaration fails during registration, as after a declaration by a connection string's name. An empty connection string fails at the declaration.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.17.1-alpha (was 0.17.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.11.5-alpha

- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.13.0-alpha (was 0.12.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.17.0-alpha (was 0.16.4-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.11.4-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.16.4-alpha (was 0.16.3-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.11.3-alpha

- Internal: recognizes the failure of a transaction PostgreSQL rolled back as a deadlock's victim, SQLSTATE 40P01, also inside the failures that wrap it, for Compze's other PostgreSQL packages. Nothing changes for consumers.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.16.3-alpha (was 0.16.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.11.2-alpha

- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.12.0-alpha (was 0.11.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.16.2-alpha (was 0.16.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.11.1-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.16.1-alpha (was 0.16.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.11.0-alpha

- **Its process locks, the type-id interner's write lock and the schema-creation lock take their sessions from a driver pool of their own,** released with a command before a session goes back, and thrown away when it may still hold its lock: see Compze.Sql.Common's changelog. In Compze's suite, the PostgreSQL sessions a run starts fell from about 2,790 to 570, and the server's processor time by about 45%. The schema-creation lock's key no longer holds the database's name: PostgreSQL scopes an advisory lock to its database already.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.16.0-alpha (was 0.15.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.10.0-alpha

- **Internal: its connections, its pools of their own, and its session-scoped and process locks' sessions open through Compze.Sql.Common's source of connections,** not a connection string, as a test database pool from DbPool 0.22.0-alpha never tells one. Nothing a consumer of this package sees changed.
- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.11.0-alpha (was 0.10.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.15.0-alpha (was 0.14.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.9.13-alpha

- **Internal:** a connection pool tells whether its database is the application's own or a test database pool's, for a container's disposal to close this process's idle connections to the application's own alone.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.14.0-alpha (was 0.13.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.9.12-alpha

- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.10.0-alpha (was 0.9.1-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.13.0-alpha (was 0.12.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.9.11-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.12.0-alpha (was 0.11.9-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.9.10-alpha

- **Schema creation that fails reports its own failure.** It held the schema-creation lock, an advisory lock (`pg_advisory_lock`), on a connection from the database's pool and released it with a command on that connection after the batch. When the database server had ended the connection's session during the batch, the release failed as well, and its error replaced the batch's. Schema creation now holds the lock on a connection of its own, outside any pool, which the server shows as `Compze schema creation`'s, and closing that connection ends the session, which releases the lock however the batch went. The same lock, on a session of its own, now serves the Compze packages that use this package's internals, such as the type-id interner's write lock.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.11.9-alpha (was 0.11.8-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.9.9-alpha

- **Awaits through `caf()` from Compze.Threading,** where it moved from Compze.Internals.SystemCE. Code of yours that calls `caf()` needs `using Compze.Threading.Tasks;` once this upgrade brings the new Compze.Internals.SystemCE. Nothing else changed.
- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.9.1-alpha (was 0.8.1-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.11.8-alpha (was 0.11.7-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.9.8-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.11.7-alpha (was 0.11.6-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.9.7-alpha

- **Compze.Sql.PostgreSql.Testing uses its internals,** in place of Compze.DbPool.PostgreSql, for Compze's test-database registrations.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.11.6-alpha (was 0.11.5-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.9.6-alpha

- **Internal:** a schema manager whose domain database comes from a test database pool that sets the schemas up hands its statements to the pool as it is created, and has none left to run.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.11.5-alpha (was 0.11.4-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.9.5-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.11.4-alpha (was 0.11.3-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.9.4-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.11.3-alpha (was 0.11.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.9.3-alpha

- A synchronous command of more than one statement that Compze's own PostgreSQL code sends fails at once, naming the command. Npgsql sends a command's statements after the first from the thread pool, so such a command waited for a free pool thread, and stalled while the pool was busy, as the document db's writes did in Compze.DocumentDb.PostgreSql 0.4.9-alpha.

## 0.9.2-alpha

- The first asynchronous use of a domain database that a test database pool supplies, as `PgSqlDomainDatabase` declares one under a root that pools test databases, awaits the pool's reservation with `DbPool.ConnectionStringForAsync`, rather than reserving synchronously on the caller's thread.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.11.2-alpha (was 0.11.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.9.1-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.11.1-alpha (was 0.11.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.9.0-alpha

- When Npgsql interrupts a synchronous DbPool reset command, the cancellation exception carries the reservation caller's token.
- The connection pool honours cancellation during pool admission, connection open and transaction start.
- Disposing the container clears idle PostgreSQL connections for its domain database, including the type-id interner�s pool. Connections in use finish normally.
- Named domain database declarations use the root's pooled connection strings when its DbPool provider has been selected with `PgSqlTestDatabases()`.
- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.8.0-alpha (was 0.5.2-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.11.0-alpha (was 0.10.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.4-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.10.0-alpha (was 0.9.3-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.3-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.9.3-alpha (was 0.9.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.2-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.9.2-alpha (was 0.9.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.1-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.9.1-alpha (was 0.9.0-alpha or newer). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.0-alpha

- **For Compze's SQL packages: a pool of its own on a database, which the server shows under an application name of its own,** for operations that commit on their own and may run inside a unit of work, such as Compze.TypeIdentifiers.Interning.PostgreSql's. Nothing public changes.
- **Requires newer minor versions of other Compze packages:** Compze.Sql.Common 0.9.0-alpha (was 0.7.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.7.0-alpha

- **For Compze's SQL packages: a command's rows read asynchronously, prepared or not.**
- **Requires newer minor versions of other Compze packages:** Compze.Sql.Common 0.7.0-alpha (was 0.6.1-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.6.1-alpha

- **Documentation: on Linux, a synchronous call to the database waits for a free thread-pool thread to receive its answer,** since .NET completes a synchronous read of a socket that anything has used asynchronously on a pool thread. So a process whose pool threads block, such as on synchronous units of work waiting for one another's locks, can stall its own database calls for seconds, on Linux only. `PgSqlDomainDatabase`'s remarks now say so.
- **A domain database's process locks: what Compze takes where data in the database must be used by one process at a time,** such as an exactly-once endpoint's tables. Each is a session-scoped lock of the server's own on a connection of its own, released when its holder releases it, or the server ends its holder's session. Their holders record themselves in the domain database's new `DatabaseProcessLockHolder` table, created at the database's first use when a feature that takes such a lock is registered: what each holds its lock for, which process, on which machine, and since when, for the message that refuses another.
- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.5.0-alpha (was 0.4.1-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.6.0-alpha

- **Internal: what Compze.Teventive.MemoryImageStateStore.PostgreSql needs to keep a memory image state store in PostgreSQL tables.**
- **A transaction holding Compze's PostgreSQL connection commits the database as its decision, with any other participants:** the database commits once every other participant of the transaction has prepared, and before any is told the outcome. Before, Npgsql's own enlistment committed as the decision only while the transaction had no other participant that prepares last, as a consumer's own enlistment with no options does: with one, Npgsql prepared a two-phase commit, which a PostgreSQL server refuses by default (max_prepared_transactions is 0), so every such transaction rolled back. Compze's connection now begins the database transaction itself, at the ambient transaction's isolation level, with Npgsql's enlistment off (`Enlist=false`).
  - **What a consumer could notice:** the connection takes part as its transaction's durable participant, as SQL Server's, MySQL's and SQLite's do, so a transaction that also holds another durable resource, such as a second database's connection, becomes distributed, which .NET refuses unless distributed transactions are allowed; with them allowed, the connection refuses to prepare a two-phase commit, and the transaction rolls back. A volatile participant of the consumer's own keeps working, and is told the outcome once the database has committed.
- **A transaction that holds a durable resource already, such as another database's connection or a resource manager of your own, refuses Compze's PostgreSQL connection with a message that says so,** and names the connection, the rule and what to do: keep each database, and each other durable resource, in transactions of its own. Before, it was .NET's "Implicit distributed transactions have not been enabled", which names neither. When your resource takes part second instead, the refusal is .NET's own, from your call: the `PgSqlDomainDatabase` documentation now says so.
- **A synchronous open no longer waits in Npgsql's pool for a free thread-pool thread.** When as many connections as the pool holds (its Max Pool Size) were in use, a synchronous open waited for one to come back on an event that Npgsql sets from the thread pool: with every pool thread busy, as under many units of work at once, each waiting for a connection, the connections that came back lay unclaimed until the pool added a thread. A hundred and twenty-eight units of work through a pool of ten took 12 s, against under 1 s on SQL Server and MySQL. Compze's connections now take a place in the pool before they open, and wait for one, if they must, where a returning connection wakes them itself: 0.7 s. A wait longer than the connection string's Timeout throws a TimeoutException that names the pool's Max Pool Size and Timeout, where Npgsql threw an NpgsqlException saying the pool was exhausted.
- **Creating the schema at a database's first use no longer waits for a free thread-pool thread.** A synchronous SQL layer, such as the tevent store's, blocked its thread on the asynchronous creation, whose continuations each needed a free thread-pool thread, while many units of work at once could hold every one, each blocked waiting for the creation. The creation is now synchronous for every caller, the asynchronous SQL layers' too, which block their thread for it once, at the database's first use. Each statement of the schema runs as a command of its own, since Npgsql 9 sends the second and later statements of a synchronous command from the thread pool: so each commits by itself, and a creation that fails part way is completed by the next.
- **Requires newer minor versions of other Compze packages:** Compze.Sql.Common 0.6.0-alpha (was 0.4.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.5.0-alpha

- **Targets .NET 11 (`net11.0`) instead of .NET 10, and is compiled with runtime async:** the runtime, instead of state machines the compiler generates, suspends and resumes its async methods, so live stack traces show the real call chain. An application that uses this version must target .NET 11.
- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.4.0-alpha (was 0.3.0-alpha), Compze.Sql.Common 0.4.0-alpha (was 0.3.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.4.0-alpha

- **The package sheds the `Internals` label: `Compze.Internals.Sql.PostgreSql` is `Compze.Sql.PostgreSql`.** The label told consumers not to depend on the package, which was never true of something they compose with deliberately. Previously published as [Compze.Internals.Sql.PostgreSql](https://www.nuget.org/packages/Compze.Internals.Sql.PostgreSql/) 0.3.0-alpha.
- Schema creation serializes under the engine's advisory lock (`pg_advisory_lock`, acquired, run, and released on one connection — the lock is session-scoped): several endpoints joining one domain database create their schemas concurrently, from one process or many, and IF-NOT-EXISTS guards are not concurrency-safe DDL.
- `PgSqlDomainDatabase(connectionStringName)`: declares the domain database this endpoint joins — registers the connection pool every sql layer the endpoint registers stores its data through; the sql layers wire their shared infrastructure (the type-id interner) themselves.
- The endpoint process lock is held here: a session-scoped lock (`pg_try_advisory_lock`) held for as long as the process that claimed the endpoint lives. It replaces the heartbeat lease, which could never tell a paused-but-alive holder from a dead one.
- The package shows only its doors: the domain-database declaration and its registrar are the public face; every plumbing type is internal behind `InternalsVisibleTo`.
- The visibility sweep reaches this package: non-public machinery moves below `_internal`/`_private` namespace sections — the markers that replaced the old `Internal`/`Private` spelling — and types and members are narrowed to the least visibility that compiles.

## 0.3.0-alpha

- `PgSqlEndpointDatabase`: the declaration that an endpoint's database is PostgreSQL, carried by `EndpointFoundation<PgSqlEndpointDatabase>` so the features added on the foundation bind their PostgreSQL sql layers through the compiler. The declaration itself lives here too — `PgSqlEndpointDatabase(connectionStringName)` and its `ComposeEndpoint` composition form register the endpoint's connection pool; the sql-layer features wire their shared infrastructure (the type-id interner) themselves.

## 0.2.1-alpha

- README update.

## 0.2.0-alpha.1

Refactoring.

## 0.1.0-alpha.3

- Initial pre-release
