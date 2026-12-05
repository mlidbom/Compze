# Changelog

All notable changes to Compze.Sql.Sqlite will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/).

## 0.11.12-alpha

- **Discontinued: this is the last version of Compze.Sql.Sqlite.** Compze no longer supports SQLite: it runs one writer at a time, so it could never be a fully supported persistence layer. Use Compze.Sql.MicrosoftSql for SQL Server, Compze.Sql.PostgreSql for PostgreSQL or Compze.Sql.MySql for MySQL.
- **Requires newer minor versions of other Compze packages:** Compze.Threading.Interprocess 0.18.0-alpha (was 0.17.1-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.11.11-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.11.9-alpha (was 0.11.8-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.11.10-alpha

- **Awaits through `caf()` from Compze.Threading,** where it moved from Compze.Internals.SystemCE. Code of yours that calls `caf()` needs `using Compze.Threading.Tasks;` once this upgrade brings the new Compze.Internals.SystemCE. Nothing else changed.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.11.8-alpha (was 0.11.7-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.11.9-alpha

- **A domain database's process locks are opened over their files,** as Compze.Threading.Interprocess now opens one. Each lock file is where it was, `CompzeDatabaseProcessLock_<hash>.lock`, so processes of this version and earlier ones still exclude each other. A holder records itself in `<lock file>.holder` beside it, where it was `CompzeDatabaseProcessLock_<hash>.holder`.
- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.9.0-alpha (was 0.8.1-alpha), Compze.Threading.Interprocess 0.17.0-alpha (was 0.16.4-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.11.8-alpha

- **Fixed:** on Windows, opening a file database in WAL mode failed with SQLite's `disk I/O error` while a process that had just exited still mapped its shared-memory file, `{database}-shm`, as Windows lets a killed process's mapping outlive it for a moment. An endpoint's replacement, starting right after its previous process was killed, could fail to start. The open now waits that mapping out, for up to 30 seconds.
- **Fixed:** a failure to set `journal_mode=WAL` or `synchronous=NORMAL` as a connection to a file database opened went unseen. It now fails the open.

## 0.11.7-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.11.7-alpha (was 0.11.6-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.11.6-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.11.6-alpha (was 0.11.5-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.11.5-alpha

- **Internal:** declares a named domain database to a test pool under its name, as the server packages do.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.11.5-alpha (was 0.11.4-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.11.4-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.11.4-alpha (was 0.11.3-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.11.3-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.11.3-alpha (was 0.11.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.11.2-alpha

- **Requires newer minor versions of other Compze packages:** Compze.Threading.Interprocess 0.16.0-alpha (was 0.13.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.11.2-alpha (was 0.11.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.11.1-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.11.1-alpha (was 0.11.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.11.0-alpha

- Cancellable reads check their token between native lock waits, within the original timeout.
- The connection pool honours cancellation during connection open, write-gate acquisition and autocommit lock retries.
- Named domain database declarations use the root's pooled connection strings when its DbPool provider has been selected with `SqliteTestDatabases()` or `SqliteMemoryTestDatabases()`.
- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.8.0-alpha (was 0.6.0-alpha), Compze.Threading.Interprocess 0.13.0-alpha (was 0.12.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.11.0-alpha (was 0.10.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.10.0-alpha

- **`SqliteMemoryDomainDatabase(databaseName)` is gone,** with its class `SqliteMemoryDomainDatabaseRegistrar`: in a testing container it declared exactly what `SqliteDomainDatabase(connectionStringName)` declares, a database of the test database pool, which the pool keeps in memory or in a file as the test's combination of pluggable components says, and outside one it threw.
- **The public class `SqliteDomainDatabase` is gone:** no public member takes it any more. Each SQLite component finds the domain database the container declares, with `SqliteDomainDatabase(connectionStringName)` or `SqliteDomainDatabase(databaseFile)`, and asks it where its own database is.
- **A domain database declared by its file keeps its auxiliary databases beside it,** the type-id interner's and the peer registry's, named with the auxiliary database's name before the extension: `Accounts.TypeIdInterner.sqlite` and `Accounts.PeerRegistry.sqlite` beside `Accounts.sqlite`. They were reached through connection string names that configuration had to give. They belong to the database: back them up, move them and delete them together with its file.
- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.6.0-alpha (was 0.5.2-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.9.0-alpha

- **Brings SQLitePCLRaw 2.1.13, which has no known vulnerabilities, instead of 2.1.10:** depends on Microsoft.Data.Sqlite 9.0.23 (was 9.0.1), which brings it. SQLitePCLRaw 2.1.10 has a high-severity vulnerability (GHSA-2m69-gcr7-jv3q).
- **Requires newer minor versions of other Compze packages:** Compze.Threading.Interprocess 0.12.0-alpha (was 0.11.3-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.10.0-alpha (was 0.9.3-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.3-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.9.3-alpha (was 0.9.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.2-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.9.2-alpha (was 0.9.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.1-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.9.1-alpha (was 0.7.0-alpha or newer). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.0-alpha

- **A transaction whose first command is created asynchronously waits for the database's write gate holding no thread,** where it held its thread until the transaction before it completed.
- **A component used after its container has been disposed throws an `ObjectDisposedException` where it would use the SQLite database,** as disposing the container disposes Compze's connection pool for it. The pool went on serving, and Microsoft.Data.Sqlite kept each connection it opened then in a pool of its own, which held the database's file for the rest of the process.
- **Requires newer minor versions of other Compze packages:** Compze.Sql.Common 0.7.0-alpha (was 0.6.1-alpha), Compze.Threading.Interprocess 0.11.0-alpha (was 0.10.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.7.1-alpha

- **A domain database's process locks: what Compze takes where data in the database must be used by one process at a time,** such as an exactly-once endpoint's tables. SQLite has no sessions to scope a lock to, so each is Compze.Threading.Interprocess's `IProcessLock`, a file beside the database file named `CompzeDatabaseProcessLock_<hash>.lock`, which the operating system releases when its holder's process dies; an in-memory database's, and a `file:` URI data source's, are in `Compze/DatabaseProcessLocks` in the temp directory. Each holder records itself in its lock's file, as every `IProcessLock` does: what it holds the lock for, which process, on which machine, and since when, for the message that refuses another.
- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.5.0-alpha (was 0.4.1-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.7.0-alpha

- **`SqliteDomainDatabase(databaseFile)` declares the domain database by its file,** a `FileInfo`, with no configuration to give a connection string's name its connection string: SQLite's usual case, an application whose database is in a file it knows. SQLite creates the file at the database's first use, in a folder that must exist. In a testing container the file is used as it is, rather than a database of the test database pool.
- **Disposing a container no longer leaves its SQLite database file open.** Microsoft.Data.Sqlite keeps the connections Compze closes open in a pool of its own, which held the file until the process ended, so on Windows the file couldn't be deleted or replaced. Disposing Compze's connection pool, as disposing the container does, now clears Microsoft.Data.Sqlite's pool for the database.

## 0.6.0-alpha

- **Internal: what Compze.Teventive.MemoryImageStateStore.Sqlite needs to keep a memory image state store in SQLite tables.**
- **A transaction that holds a durable resource already, such as another database's connection or a resource manager of your own, refuses Compze's SQLite connection with a message that says so,** and names the connection, the rule and what to do: keep each database, and each other durable resource, in transactions of its own. Before, it was .NET's "Implicit distributed transactions have not been enabled", which names neither. When your resource takes part second instead, the refusal is .NET's own, from your call: the `SqliteDomainDatabase` and `SqliteMemoryDomainDatabase` documentation now says so.
- **Creating the schema at a database's first use no longer waits for a free thread-pool thread.** A synchronous SQL layer, such as the tevent store's, blocked its thread on the asynchronous creation, whose continuations each needed a free thread-pool thread, while many units of work at once could hold every one, each blocked waiting for the creation. The creation is now synchronous for every caller, the asynchronous SQL layers' too, which block their thread for it once, at the database's first use.
- **A transaction holding Compze's SQLite connection commits the database as its decision:** the database commits once every other participant of the transaction has prepared, and before any is told the outcome. Before, the connection committed only when told the outcome, after participants told before it, such as Compze's units of work, which then acted on a commit that hadn't happened. And a commit that failed, as on a full disk, threw out of the transaction's notifications: the participants after it were never told, the transaction never completed, and the connection the transaction held, and the units of work's locks, were never released. Now a commit that fails aborts the transaction, and every participant is told so.
  - **What a consumer could notice:** the connection takes part as its transaction's durable participant, as SQL Server's does, so a transaction that also holds another durable resource, such as a second database's connection, becomes distributed, which .NET refuses unless distributed transactions are allowed; with them allowed, the connection refuses to prepare a two-phase commit, and the transaction rolls back. Before, such a transaction committed the two one after the other. A volatile participant of the consumer's own keeps working, and is told the outcome once the database has committed.
- **Requires newer minor versions of other Compze packages:** Compze.Sql.Common 0.6.0-alpha (was 0.4.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.5.0-alpha

- **Targets .NET 11 (`net11.0`) instead of .NET 10, and is compiled with runtime async:** the runtime, instead of state machines the compiler generates, suspends and resumes its async methods, so live stack traces show the real call chain. An application that uses this version must target .NET 11.
- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.4.0-alpha (was 0.3.0-alpha), Compze.Sql.Common 0.4.0-alpha (was 0.3.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.4.0-alpha

- **The package sheds the `Internals` label: `Compze.Internals.Sql.Sqlite` is `Compze.Sql.Sqlite`.** The label told consumers not to depend on the package, which was never true of something they compose with deliberately. Previously published as [Compze.Internals.Sql.Sqlite](https://www.nuget.org/packages/Compze.Internals.Sql.Sqlite/) 0.3.0-alpha.
- `SqliteDomainDatabase`: the declaration that the domain database an endpoint joins is sqlite. `SqliteDomainDatabase(connectionStringName)` registers the connection pool, and the declaration type carries the connection-string name the sqlite pairings derive their wiring from — e.g. the type-id interner's own database name, which on sqlite lives in a separate database file.
- `SqliteMemoryDomainDatabase(databaseName)`: the public door to an in-memory sqlite domain database — the composition tests and samples reach for it directly instead of through test-only wiring.
- Auxiliary sqlite database pools: a consumer that needs a database of its own beside the domain database — its own file, and so its own per-database write gate — declares a pool type of its own and registers it through the auxiliary-database registrar, which mirrors the domain pool's configuration-vs-test-pool split. First consumer: the Tessaging peer registry on sqlite. The type-id interner's bespoke wiring predates the mechanism and remains.
- The endpoint process lock is held here: a session-scoped lock (an OS-level machine-wide mutex, sqlite having no server sessions) held for as long as the process that claimed the endpoint lives. It replaces the heartbeat lease, which could never tell a paused-but-alive holder from a dead one.
- The package shows only its doors: the domain-database declaration and its registrar are the public face; every plumbing type is internal behind `InternalsVisibleTo`.
- The visibility sweep reaches this package: non-public machinery moves below `_internal`/`_private` namespace sections — the markers that replaced the old `Internal`/`Private` spelling — and types and members are narrowed to the least visibility that compiles.

## 0.3.0-alpha

- `SqliteEndpointDatabase`: the declaration that an endpoint's database is sqlite, carried by `EndpointFoundation<SqliteEndpointDatabase>` so the features added on the foundation bind their sqlite sql layers through the compiler. The declaration itself lives here too — `SqliteEndpointDatabase(connectionStringName)` and its `ComposeEndpoint` composition form register the endpoint's connection pool; the sql-layer features wire their shared infrastructure (the type-id interner) themselves.

## 0.2.1-alpha

- README update.

## 0.2.0-alpha.1

Refactoring.

## 0.1.0-alpha.3

- Initial pre-release
