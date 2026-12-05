# Changelog

All notable changes to Compze.Tessaging.Sqlite will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/).

## 0.10.29-alpha

- **Discontinued: this is the last version of Compze.Tessaging.Sqlite.** Compze no longer supports SQLite: it runs one writer at a time, so it could never be a fully supported persistence layer. Use Compze.Tessaging.MicrosoftSql for SQL Server, Compze.Tessaging.PostgreSql for PostgreSQL or Compze.Tessaging.MySql for MySQL.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Sqlite 0.11.12-alpha (was 0.11.11-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.10.28-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.27.5-alpha (was 0.27.4-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.10.27-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.11.9-alpha (was 0.11.8-alpha), Compze.Sql.Sqlite 0.11.11-alpha (was 0.11.10-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.10.26-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.27.4-alpha (was 0.27.3-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.10.25-alpha

- **Awaits through `caf()` from Compze.Threading,** where it moved from Compze.Internals.SystemCE. Code of yours that calls `caf()` needs `using Compze.Threading.Tasks;` once this upgrade brings the new Compze.Internals.SystemCE. Nothing else changed.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.11.8-alpha (was 0.11.7-alpha), Compze.Sql.Sqlite 0.11.10-alpha (was 0.11.9-alpha), Compze.Tessaging 0.27.3-alpha (was 0.27.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.10.24-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.27.2-alpha (was 0.27.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.10.23-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Sqlite 0.11.9-alpha (was 0.11.8-alpha), Compze.Tessaging 0.27.1-alpha (was 0.27.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.10.22-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.27.0-alpha (was 0.26.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.10.21-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Sqlite 0.11.8-alpha (was 0.11.7-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.10.20-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.11.7-alpha (was 0.11.6-alpha), Compze.Sql.Sqlite 0.11.7-alpha (was 0.11.6-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.10.19-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.11.6-alpha (was 0.11.5-alpha), Compze.Sql.Sqlite 0.11.6-alpha (was 0.11.5-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.10.18-alpha

- **Internal:** has an exactly-once endpoint create its schema manager as it is built.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.11.5-alpha (was 0.11.4-alpha), Compze.Sql.Sqlite 0.11.5-alpha (was 0.11.4-alpha), Compze.Tessaging 0.26.2-alpha (was 0.26.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.10.17-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.26.1-alpha (was 0.26.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.10.16-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.11.4-alpha (was 0.11.3-alpha), Compze.Sql.Sqlite 0.11.4-alpha (was 0.11.3-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.10.15-alpha

- Persists nontransactional tommand runner ownership, attempts and retry decisions in the domain database.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.26.0-alpha (was 0.25.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.10.14-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.11.3-alpha (was 0.11.2-alpha), Compze.Sql.Sqlite 0.11.3-alpha (was 0.11.2-alpha), Compze.Tessaging 0.25.2-alpha (was 0.25.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.10.13-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.25.1-alpha (was 0.25.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.10.12-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.25.0-alpha (was 0.24.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.10.11-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.24.0-alpha (was 0.23.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.10.10-alpha

- The synchronous `Publish` and `Send` of Compze.Tessaging write an exactly-once tevent's or tommand's outbox rows, and a tommand's admission to the endpoint's own inbox, with synchronous commands in the caller's transaction: the same rows, in the same order, as `PublishAsync` and `SendAsync`.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.23.0-alpha (was 0.22.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.10.9-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.11.2-alpha (was 0.11.1-alpha), Compze.Sql.Sqlite 0.11.2-alpha (was 0.11.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.10.8-alpha

- The cancellation token of an endpoint's start reaches the commands that scan the inbox for the tessages it has not finished handling and that load the peers the endpoint remembers.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.22.0-alpha (was 0.21.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.10.7-alpha

- **Requires newer minor versions of other Compze packages:** Compze.TypeIdentifiers.Interning 0.5.0-alpha (was 0.4.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.21.2-alpha (was 0.21.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.10.6-alpha

- **Requires newer minor versions of other Compze packages:** Compze.TypeIdentifiers.Interning 0.4.0-alpha (was 0.3.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.21.1-alpha (was 0.21.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.10.5-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.21.0-alpha (was 0.20.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.10.4-alpha

- **Fixed:** the inbox recovery scan waits for outstanding writes to settle before selecting unhandled tessages and reading their failed-try history. A lost acknowledgement during the preceding endpoint process can no longer make recovery skip a locked tessage or read an obsolete retry count.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.20.2-alpha (was 0.20.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.10.3-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.20.1-alpha (was 0.20.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.10.2-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.20.0-alpha (was 0.19.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.10.1-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.11.1-alpha (was 0.11.0-alpha), Compze.Sql.Sqlite 0.11.1-alpha (was 0.11.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.10.0-alpha

- Peer recording and delivery-stream reads honour cancellation while their database operations are pending.
- Inbox claims, success and failure writes, failed-tessage paging and retries honour the receiver's stopping token.
- Exactly-once outbox writes and inbox admission of deferred tommands sent to the endpoint itself honour the sender's cancellation.
- **Breaking:** the inbox table gains the nullable integer column `FailedWrappedTeventTypeId`. Recreate existing inbox tables or add the column before running this version.
- Index the inbox's failed tessages by mark time and inbox row ID for ordered administration pages.
- The inbox can resolve an uncertain failed-try or terminal-mark write by reading that row after its writer's transaction ends.
- **Requires newer minor versions of other Compze packages:** Compze.TypeIdentifiers.Interning 0.3.0-alpha (was 0.2.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.11.0-alpha (was 0.10.0-alpha), Compze.Sql.Sqlite 0.11.0-alpha (was 0.10.0-alpha), Compze.Tessaging 0.19.0-alpha (was 0.18.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.9.1-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.18.0-alpha (was 0.17.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.9.0-alpha

- **`SqliteDomainDatabase(databaseFile)` on `ExactlyOnceEndpointBuilder` declares the domain database an endpoint joins by its file,** a `FileInfo`, with the peer registry's and the type-id interner's databases in files beside it, such as `Accounts.PeerRegistry.sqlite` and `Accounts.TypeIdInterner.sqlite` beside `Accounts.sqlite`: no configuration needs to give a connection string a name.
- **`SqliteTessagingSqlLayer()` takes no arguments, where it took a `SqliteDomainDatabase`:** the peer registry's database is an auxiliary database of the SQLite domain database the container declares, beside its file or reached through the connection string name derived from its own, such as `Accounts.PeerRegistry`. It registers the type-id interner the layers share too.
- **Requires newer minor versions of other Compze packages:** Compze.TypeIdentifiers.Interning.Sqlite 0.6.0-alpha (was 0.5.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Sqlite 0.10.0-alpha (was 0.9.0-alpha), Compze.Tessaging 0.17.0-alpha (was 0.16.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.0-alpha

- **Brings SQLitePCLRaw 2.1.13, which has no known vulnerabilities, instead of 2.1.10:** depends on Microsoft.Data.Sqlite 9.0.23 (was 9.0.1), which brings it. SQLitePCLRaw 2.1.10 has a high-severity vulnerability (GHSA-2m69-gcr7-jv3q).
- **The inbox table's `ExceptionTessage` column is named `ExceptionMessage`:** it holds the message of the exception the last failed try of a tessage's handling failed with. An existing database's inbox table, `<endpoint name>_InboxTessages`, has the column under its old name: rename it, or recreate the database.
- **The inbox table has a `MarkedFailedUtc` column:** when a tessage was marked failed, as its retry policy gave up on it, for the endpoint's administration to show. An existing database's inbox table, `<endpoint name>_InboxTessages`, lacks it: add it as `INTEGER NULL`, holding UTC ticks, or recreate the database.
- **Requires newer minor versions of other Compze packages:** Compze.TypeIdentifiers.Interning.Sqlite 0.5.0-alpha (was 0.4.3-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.10.0-alpha (was 0.9.3-alpha), Compze.Sql.Sqlite 0.9.0-alpha (was 0.8.3-alpha), Compze.Tessaging 0.16.0-alpha (was 0.15.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.7.2-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.9.3-alpha (was 0.9.2-alpha), Compze.Sql.Sqlite 0.8.3-alpha (was 0.8.2-alpha), Compze.Tessaging 0.15.2-alpha (was 0.15.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.7.1-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.9.2-alpha (was 0.9.1-alpha), Compze.Sql.Sqlite 0.8.2-alpha (was 0.8.1-alpha), Compze.Tessaging 0.15.1-alpha (was 0.15.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.7.0-alpha

- **The inbox admits a tommand an endpoint sends a deferred handler of its own (Compze.Tessaging 0.14.0-alpha), within the sender's transaction:** the inbox's admissions table, `<endpoint name>_InboxDeliveryStreamAdmissions`, gets a row whose sender is the endpoint itself, created when the endpoint starts, whose lock makes the sends to the endpoint itself commit one after another.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.9.1-alpha (not required directly before), Compze.Sql.Sqlite 0.8.1-alpha (was 0.8.0-alpha or newer), Compze.Tessaging 0.15.0-alpha (was 0.14.0-alpha or newer). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.6.0-alpha

- **The inbox table has a `FailingTimeMilliseconds` column:** how long a tessage's handling has been failing, recorded with each failed try, so that an exactly-once endpoint's retries carry across restarts. An existing database's inbox table, `<endpoint name>_InboxTessages`, lacks it: add it as `bigint NOT NULL DEFAULT 0` (`INTEGER` in SQLite), or recreate the database.
- **Requires newer minor versions of other Compze packages:** Compze.Sql.Sqlite 0.8.0-alpha (was 0.7.1-alpha), Compze.Tessaging 0.14.0-alpha (was 0.12.1-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.5.1-alpha

- **An endpoint's process lock is one of the domain database's process locks,** from Compze.Sql.Sqlite: a file beside the database file named `CompzeDatabaseProcessLock_<hash>.lock`, where it was `CompzeEndpointProcessLock_<hash>.lock`, and for an in-memory database or a `file:` URI data source in `Compze/DatabaseProcessLocks` in the temp directory, where it was `Compze/EndpointProcessLocks`. So a process of this version and one of an earlier version don't keep each other from running the same endpoint. Its holder records itself in the lock's file, and the endpoint catalog no longer has a `LockHolderDescription` column: an existing database keeps the column, which nothing writes any more.
- **No longer depends on Compze.Threading.Interprocess,** which Compze.Sql.Sqlite now does.
- **Requires newer minor versions of other Compze packages:** Compze.Sql.Sqlite 0.7.1-alpha (was 0.6.0-alpha), Compze.Tessaging 0.12.1-alpha (was 0.11.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.5.0-alpha

- **An endpoint's process lock is a file beside the database file, held open, instead of a system mutex,** Compze.Threading.Interprocess's `IProcessLock`. Every process that can open the database reaches it, whichever user it runs as, where the mutex was per machine; the operating system still releases it when its process dies. An in-memory database's lock is in `Compze/EndpointProcessLocks` in the temp directory, as is a `file:` URI data source's. Holding it no longer parks a thread for each endpoint: only the thread that took a mutex could release it.
- **Requires newer minor versions of other Compze packages:** Compze.Threading.Interprocess 0.8.0-alpha (was 0.7.1-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.4.1-alpha

- **Starting an endpoint creates the database's tables synchronously, blocking the starting thread once, at the database's first use,** as Compze.Sql.Sqlite's schema creation is now synchronous for every caller: see its changelog for why. Nothing public changes.
- **Requires newer minor versions of other Compze packages:** Compze.Sql.Sqlite 0.6.0-alpha (was 0.5.0-alpha), Compze.Tessaging 0.11.0-alpha (was 0.9.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.4.0-alpha

- **Targets .NET 11 (`net11.0`) instead of .NET 10, and is compiled with runtime async:** the runtime, instead of state machines the compiler generates, suspends and resumes its async methods, so live stack traces show the real call chain. An application that uses this version must target .NET 11.
- **Requires newer minor versions of other Compze packages:** Compze.Sql.Sqlite 0.5.0-alpha (was 0.4.0-alpha), Compze.Tessaging 0.9.0-alpha (was 0.5.0-alpha), Compze.Threading.Interprocess 0.7.0-alpha (was 0.5.1-alpha), Compze.TypeIdentifiers.Interning 0.2.0-alpha (was 0.1.1-alpha), Compze.TypeIdentifiers.Interning.Sqlite 0.4.0-alpha (was 0.3.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.3.0-alpha

- **The peer registry stores in an auxiliary database of its own: `«domain-database-name».PeerRegistry`.** An advertisement recording must commit while a domain transaction is open — a handler's send can be waiting, inside its open transaction, for exactly the peer knowledge the recording provides — and sqlite's per-database write gate would queue a domain-database commit behind that very transaction for the sender's whole handler-availability patience. In its own database the recording commits behind its own write gate (`ISqlitePeerRegistryConnectionPool`). A production composition configures the connection string under the derived name, exactly as with the type-id interner's `«domain-database-name».TypeIdInterner`; the testing hosts draw it from the test database pool.
- The tessaging sql layers store in the endpoint's prefixed table-set (`EndpointTableSet`, resolved from the container): the inbox, outbox, outbox-dispatching, and peer-memory tables are per-endpoint prefixed (`«EndpointName»_InboxTessages`), so any number of endpoints store side by side in one domain database, and `SchemaCreationSql` became a function of the table-set. New: `SqliteEndpointCatalogSqlLayer` — the domain database's one shared, deliberately unprefixed `EndpointCatalog` table recording each endpoint and the process holding its lock (the insert-if-absent is race-safe as written: sqlite serializes writers).
- The tessaging SQL layer implementations are async end to end (`SaveTessageAsync`, `MarkAsReceivedAsync`, `GetUndeliveredTessagesForEndpointAsync`, the inbox marks, the peer-registry members — matching the now-async `ITessagingSqlLayer`): exactly-once tessaging is database I/O, and synchrony-follows-the-type reaches the storage first. Same SQL, async command and reader plumbing.
- Adding exactly-once Tessaging on a sqlite foundation also wires the type-id interner, derived from the foundation's declaration (`SqliteTypeIdInterner(SqliteDomainDatabase)`) — on sqlite the interner has its own database, so the registrar-level `SqliteTessagingSqlLayer()` cannot demand it namelessly; registrar-level compositions register it explicitly.
- `SqliteDomainDatabase(connectionStringName)` on `ExactlyOnceEndpointBuilder`: declares that the domain database this endpoint joins is sqlite, filling the exactly-once endpoint's one domain-database parameter with the whole engine pairing — the connection pool, the sqlite type-id interner Tessaging's sql layers share (derived from the declaration), and Tessaging's sqlite inbox/outbox sql layers.
- **The storage follows the reliability work.** The endpoint catalog's sql layer carries a process **lock** rather than a lease — the heartbeat claim/renew/release statements are gone, replaced by a session-scoped lock held for the holder's lifetime. Two new per-endpoint tables serve exactly-once in-order delivery: the outbox's per-receiver delivery-stream counters and the inbox's delivery-stream admissions. The handling execution takes a row-level claim on its inbox row inside the handling transaction, and the inbox recovery scan re-enqueues admitted-but-unhandled tessages at start.
- The package shows only its registrar: every plumbing type is internal, reachable by the Compze packages granted `InternalsVisibleTo` and by nothing else.
- The visibility sweep reaches this package: non-public machinery moves below `_internal`/`_private` namespace sections — the markers that replaced the old `Internal`/`Private` spelling — and types and members are narrowed to the least visibility that compiles.

## 0.2.0-alpha

- Adding exactly-once Tessaging on a sqlite foundation also wires the type-id interner, derived from the foundation's declaration (`SqliteTypeIdInterner(SqliteEndpointDatabase)`) — on sqlite the interner has its own database, so the registrar-level `SqliteTessagingSqlLayer()` cannot demand it namelessly; registrar-level compositions register it explicitly.
- `AddExactlyOnceTessaging(compose)` on `EndpointFoundation<SqliteEndpointDatabase>`: adds exactly-once Tessaging to an endpoint whose database is sqlite, registering Tessaging's sqlite inbox/outbox sql layers — the engine pairing is routed by the compiler through the foundation's type.

## 0.1.0-alpha

- Initial pre-release
