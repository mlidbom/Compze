# Changelog

All notable changes to Compze.Internals.Sql.Common, named Compze.Sql.Common from 0.3.0-alpha to 0.72.0-alpha, will be
documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/).

## 0.75.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.74.0-alpha

- **Breaking: `SqlWarnings` is gone.** Compze.Internals.Sql writes its warnings through Compze.Internals.Logging's
  `CompzeLogger` again, as before 0.73.0-alpha, now that Logging moves with it into the fproj Compze.Internals: of a database
  call that took two seconds or more, and of a database process lock whose session ended before its hold released it.

## 0.73.0-alpha

- A database process lock's take measures its wait on the clock of the locks' container, the `TimeProvider` registered
  in it, rather than in real time, and still tries for the lock every 100 milliseconds in real time. A test whose
  container registers a `FakeTimeProvider` that it doesn't advance no longer times out waiting for a lock another
  process holds: its take waits until the lock is let go of, or the test advances the clock.
- What Compze's SQL backends use is public, for implementing storage for Compze components: the connection pools and their
  connections, the command helpers, the schema contributions, the database process locks and their registrations. It moved out
  of the `_internal` namespaces, into `Connections`, `Commands`, `Schema`, `ProcessLocks`, `TestPools` and `Wiring`. The
  package grants its internals to no Compze backend any more.
- **Breaking: renamed back to Compze.Internals.Sql.Common, from Compze.Sql.Common,** whose last release is 0.72.0-alpha.
  Internals marks a package for building Compze components, as this one is for their storage. Its namespaces are
  `Compze.Internals.Sql.Common.*`. Applications declare their domain database with Compze.Sql.MicrosoftSql, .MySql or
  .PostgreSql, which reference it.
- `SqlWarnings.WriteTo` says where Compze.Sql writes its warnings, for the whole process: of a database call that took two
  seconds or more, and of a database process lock whose session ended before its hold released it. Nowhere until something
  sets it: Compze's SQL backends point it at Compze's log as they register. The package no longer depends on
  Compze.Internals.Logging.
- No longer depends on Compze.Internals.SystemBX: it has its own copies of the helpers it used.

## 0.72.0-alpha

- Requires Compze.DependencyInjection 0.69.2-alpha, up from 0.69.1-alpha, so a synchronous scope can finish
  after its container closes.
- A database process lock's keepalive pings its session every 30 seconds on the clock of the locks' container, the
  `TimeProvider` registered in it, rather than in real time.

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

- Releasing a database process lock now always awaits the keepalive loop before releasing its database session.

## 0.64.0-alpha

- **Every Compze package now releases at one version, and requires the Compze packages it depends on at exactly that
  version:** each release publishes all of them. Upgrade them together, all to one version: NuGet refuses a mix of
  versions.

## 0.22.1-alpha

- Uses Compze.Threading 0.30.0, which supports choosing a clock for condition waits.
- **Requires newer minor versions of other Compze packages:** Compze.Threading 0.30.0 (was 0.29.0). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.22.0-alpha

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
- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.25.0-alpha (was 0.24.0-alpha), Compze.Internals.Logging 0.14.0-alpha (was 0.13.0-alpha), Compze.Threading 0.29.0 (was 0.28.0). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.21.0-alpha

- Compze.Threading now releases independently of Compze.Threading.Interprocess. If you also use Interprocess, pair its 0.28.0-alpha release with Threading 0.28.0.
- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.24.0-alpha (was 0.23.0-alpha), Compze.Internals.Logging 0.13.0-alpha (was 0.12.0-alpha), Compze.Internals.SystemCE 0.36.0-internal (was 0.35.0-internal), Compze.Threading 0.28.0 (was 0.27.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.20.1-alpha

- **A process that asks for a lock and has no record of itself as the asker is named with both causes,** as Compze.Tessaging's log names the asker when an exactly-once endpoint hands itself over: besides one that asked this instant, a record that is gone, as when the database was emptied while it asked, such as by a pool that emptied the database while a test still used it. It said only the first, which misled.

## 0.20.0-alpha

- **An assertion that passes no longer builds anything of its failure message.** Those whose messages hold values built the
  message's closure on every call, also when the assertion passed; they now take Compze.Contracts 0.8.0's interpolated message,
  which is formatted only when the assertion fails. The exceptions and their messages are as before.
- **Requires newer minor versions of other Compze packages:** Compze.Contracts 0.8.0 (was 0.7.3), Compze.DependencyInjection 0.23.0-alpha (was 0.22.0-alpha), Compze.Internals.Logging 0.12.0-alpha (was 0.11.2-alpha), Compze.Internals.SystemCE 0.35.0-internal (was 0.34.0-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.19.1-alpha

- **Nothing a consumer of this package sees changed:** a database's process locks name the database they are in, and its server, for Compze.Teventive.MemoryImageStateStore's refusals of its tables.

## 0.19.0-alpha

- **Built against the Threading family 0.27.0-alpha,** released from [mlidbom/Compze.Utilities](https://github.com/mlidbom/Compze.Utilities). Nothing a consumer of this package sees changed.
- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.22.0-alpha (was 0.21.0-alpha), Compze.Internals.SystemCE 0.34.0-internal (was 0.33.0-internal), Compze.Threading 0.27.0-alpha (was 0.26.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.18.4-alpha

- **A call to the database that took two seconds or more says so in the log, as a warning:** a connection's open, naming the server and the database; a statement, naming the server, the database and the statement, shortened to 300 characters on one line; and a query, timed until its result began to arrive, not through its caller's read of it, which may be long by design, such as a memory image reloading every row. Each says how long it took. A call takes milliseconds while its server is well; one that took seconds, such as on a server that stalled on its disk, ate much of the time of whatever waited for it, such as a test or a delivery, and nothing said so. A call that throws says nothing more: its exception tells. No parameter's value is logged. A test database pool's open includes reserving its database.
- **Internal: a query whose result Compze reads runs as an operation of its own, `UseReader` and `ReadRows`,** beside the statements `UseCommand` runs: the one place a reader executes, which a code policy holds Compze's libraries to. Nothing else a consumer of this package sees changed.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.33.0-internal (was 0.32.0-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.18.3-alpha

- **Disposing what holds a database process lock no longer throws when the database server had ended the lock's session,** as an administrator, or the server going down, does: the release failed with the driver's error, such as Npgsql's "Exception while writing to stream", piling a second failure onto the one the loss was reported with, such as an exactly-once endpoint's stop on the loss of its process lock. The lock ended with its session, so the hold throws the session away and logs a warning. A session that something else closed first, such as a test database pool, is still refused a release, loudly.

## 0.18.2-alpha

- **Internal: a synchronous command that a cancellation token interrupts,** for Compze.Teventive.TeventStore's get for update. Nothing a consumer of this package sees changed.

## 0.18.1-alpha

- **Reading who holds a database process lock, or asks for it, no longer waits for a connection only units of work can give back:** the read runs on a session of the locks' own pool, "Compze process locks". It ran on the database's pool, which units of work hold their transactions' connections from, so a take refused inside a unit of work, as a memory image state store's first load can be, waited for a second connection until the pool timed out, and failed with the driver's timeout instead of the refusal naming the holder.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.32.0-internal (was 0.30.0-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.18.0-alpha

- **Built against the Threading family 0.26.0-alpha,** released from [mlidbom/Compze.Utilities](https://github.com/mlidbom/Compze.Utilities). Nothing a consumer of this package sees changed.
- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.21.0-alpha (was 0.20.1-alpha), Compze.Internals.SystemCE 0.30.0-internal (was 0.29.0-internal), Compze.Threading 0.26.0-alpha (was 0.24.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.17.5-alpha

- **Built against Compze.SystemCE 0.1.0-beta,** released from [mlidbom/Compze.Utilities](https://github.com/mlidbom/Compze.Utilities), where the conveniences of Compze.Internals.SystemCE that it uses moved. Nothing a consumer of this package sees changed.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.29.0-internal (was 0.28.0-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.17.4-alpha

- Internal: releasing a database process lock whose session something else closed first, such as a test database pool disposed with the container of what holds the lock, throws, saying how to compose it instead, where it failed with the driver's "Connection must be Open". Nothing changes for consumers otherwise.

## 0.17.3-alpha

- Internal: a database process lock can be taken asking its holder to let go of it, and its holder can learn who asks, for Compze.Tessaging's endpoints that hand over between processes. Nothing changes for consumers.
- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.20.0-alpha (was 0.19.1-alpha), Compze.Internals.SystemCE 0.28.0-internal (was 0.24.0-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.17.2-alpha

- Internal: SQL that is constant is declared so, and comparisons go through Compze.Internals.SystemCE's ordinal helpers. Nothing changes for consumers.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.24.0-internal (was 0.22.0-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.17.1-alpha

- Internal: registers a named domain database from a connection string its declaration was given, as well as from application configuration, for Compze's other Sql packages. Nothing changes for consumers.

## 0.17.0-alpha

- **Built against the Threading family 0.24.0-alpha,** released from [mlidbom/Compze.Utilities](https://github.com/mlidbom/Compze.Utilities). Nothing a consumer of this package sees changed.
- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.19.0-alpha (was 0.18.0-alpha), Compze.Internals.SystemCE 0.22.0-internal (was 0.21.1-internal), Compze.Threading 0.24.0-alpha (was 0.20.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.16.4-alpha

- **A connection open that its cancellation token cancels just as the open looks up the database server's host name throws an `OperationCanceledException`,** as any cancelled open does, rather than the `SocketException` (WSA_E_CANCELLED, 10111) that .NET throws on Windows in that moment, and Npgsql passes on. Compze.Tessaging's endpoints took that exception for a fatal failure: an endpoint whose stop cancelled such an open stopped on a fatal failure instead.

## 0.16.3-alpha

- Internal: finds a database driver's own failures inside the failures that wrap them, for Compze's SQL packages. Nothing changes for consumers.

## 0.16.2-alpha

- **Internal, for Compze.Teventive.MemoryImageStateStore's SQL packages: a process lock can be held for a step that runs on the session that holds it, and released after it,** the session then ended rather than given back to its pool. Nothing a consumer of this package sees changed.
- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.18.0-alpha (was 0.16.0-alpha), Compze.Internals.SystemCE 0.21.1-internal (was 0.20.1-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.16.1-alpha

- **Internal, for Compze.Teventive.MemoryImageStateStore's SQL packages: taking a process lock can run a step on the session that holds it, before the hold is handed out.** Nothing a consumer of this package sees changed.

## 0.16.0-alpha

- **Compze's locks that a database session holds take their sessions from a driver pool of their own,** rather than opening a new session for each lock: the process locks, the type-id interner's write lock and the schema-creation lock. A lock is released with a command before its session goes back to the pool, and a session that may still hold it, as one whose release failed, is thrown away, which ends it: no lock is left held by a pooled session that another user of the pool then gets. A process that dies still releases its locks. Each pool's sessions name an application of their own, such as `Compze process locks`, keep no idle session for good, and number up to 100 at once, whatever the database's own connections are configured with. In Compze's suite, the sessions a run starts fell from about 2,790 to 570 on PostgreSQL, where each is a server process on Windows, and the logins from about 2,670 to 520 on SQL Server. Reading who holds a process lock uses the database's own pool.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.Logging 0.11.0-alpha (was 0.10.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.15.0-alpha

- **Internal: the SQL layers open their connections through a source of connections, not a connection string:** a connection string the application configured, or a database a test database pool lends, which from DbPool 0.22.0-alpha opens the connections to it and never tells its connection string. The pools of their own, the session-scoped locks' sessions and the process locks' sessions open through it, with the driver's settings they need. Nothing a consumer of this package sees changed.
- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.16.0-alpha (was 0.15.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.14.0-alpha

- **Disposing a container closes this process's idle connections to its server database only when the database is the application's own,** named in its configuration, so that the application can drop it. For a database a test database pool lent, such as a DbPool's, the pool decides: from DbPool 0.21.0-alpha a process keeps its idle connections to the 16 SQL Server databases it returned last, for its next borrower of one to reuse, since a password login costs SQL Server 2025 about 200 ms of processor time, and closes those to a PostgreSQL or MySQL database as the pool returns it.

## 0.13.0-alpha

- **Built against the Threading family 0.20.0-alpha,** now released from [mlidbom/Compze.Utilities](https://github.com/mlidbom/Compze.Utilities), and with it Compze.Contracts 0.7.3, Compze.Unit 0.6.1-beta and Compze.Underscore 0.6.1-beta. Nothing a consumer of this package sees changed.
- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.15.0-alpha (was 0.14.1-alpha), Compze.Internals.Logging 0.10.0-alpha (was 0.9.1-alpha), Compze.Internals.SystemCE 0.20.0-internal (was 0.19.0-internal), Compze.Threading 0.20.0-alpha (was 0.17.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.12.0-alpha

- **No longer serves SQLite.** Compze dropped SQLite: it runs one writer at a time, so it could never be a fully supported persistence layer. Compze.Sql.Sqlite is discontinued: its last version, 0.11.12-alpha, requires this package's 0.11.9-alpha exactly, so an application on SQLite stays there. Nothing changes on SQL Server, PostgreSQL or MySQL.

## 0.11.9-alpha

- **Holds a database server's session-scoped lock on a session of its own, for the Compze packages that use this package's internals,** such as the type-id interner's write lock. Nothing changes for your code.

## 0.11.8-alpha

- **Awaits through `caf()` from Compze.Threading,** where it moved from Compze.Internals.SystemCE. Code of yours that calls `caf()` needs `using Compze.Threading.Tasks;` once this upgrade brings the new Compze.Internals.SystemCE.
- **No longer requires Compze.Internals.SystemCE's exact version:** it uses only Compze.Internals.SystemCE's public API, so a minimum version of it is enough.
- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.14.1-alpha (was 0.13.0-alpha), Compze.Internals.SystemCE 0.19.0-internal (was 0.18.3-internal), Compze.Threading 0.17.0-alpha (was 0.16.3-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.11.7-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Internals.SystemCE 0.18.3-internal (was 0.18.2-internal). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.11.6-alpha

- **Compze.Sql.Testing uses its internals,** in place of the DbPool packages, for Compze's test-database registrations.

## 0.11.5-alpha

- **Internal:** the test pool of a root's named domain databases numbers the exactly-once endpoints of each database, and takes the tables of the containers that use a database, when it sets the schemas up.

## 0.11.4-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Internals.SystemCE 0.18.2-internal (was 0.18.1-internal). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.11.3-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Internals.SystemCE 0.18.1-internal (was 0.18.0-internal). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.11.2-alpha

- **Internal:** a connection pool's connection string comes from a source that an asynchronous open awaits, so that the SQL packages' first asynchronous use of a pooled test database awaits its reservation.

## 0.11.1-alpha

- Drivers can identify a synchronous command's InvalidOperationException as cancellation. When the caller's token is cancelled, the connection pool reports an OperationCanceledException carrying that token.

## 0.11.0-alpha

- Cancellable DbPool reservations can interrupt a synchronous server command and retain the caller's token in the cancellation exception.
- Releasing a server database process lock interrupts an outstanding keepalive before issuing the release command. Losing a connection while the lock is held still reports the loss.
- The internal asynchronous connection pool accepts cancellation while waiting for the transaction’s connection, opening it and creating commands.
- Shares connection-pool clearing between server database disposal and DbPool resets, including pools dedicated to the type-id interner.
- Shares the source of named database connection strings between a test root's selected pool and its SQL registrar.
- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.13.0-alpha (was 0.12.0-alpha), Compze.Threading 0.16.0-alpha (was 0.15.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Internals.SystemCE 0.18.0-internal (was 0.17.0-internal). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.10.0-alpha

- **Internal: a process lock's wait for its release, or for its keepalive interval, goes through `caf(ConfigureAwaitOptions.SuppressThrowing)`.** What it awaits completes on thread-pool threads already, so nothing behaves differently.
- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.12.0-alpha (was 0.11.1-alpha), Compze.Internals.Logging 0.9.0-alpha (was 0.8.1-alpha), Compze.Threading 0.15.0-alpha (was 0.14.1-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Internals.SystemCE 0.17.0-internal (was 0.16.0-internal). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.9.3-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Internals.SystemCE 0.16.0-internal (was 0.15.0-internal). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.9.2-alpha

- **Requires newer minor versions of other Compze packages:** Compze.Internals.Logging 0.8.0-alpha (was 0.7.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Internals.SystemCE 0.15.0-internal (was 0.14.0-internal). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.9.1-alpha

- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.11.0-alpha (was 0.10.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Internals.SystemCE 0.14.0-internal (was 0.13.0-internal or newer). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.9.0-alpha

- **For Compze's SQL packages: pools of their own on a database,** beside the pool its units of work hold their transactions' connections from, for operations that commit on their own and may run inside a unit of work, such as the type-id interner's. It records the connection string of each, for what clears a database's pools, such as the DbPool. Nothing public changes.

## 0.8.0-alpha

- **Internal: a use of a transaction's connection from inside another use of it fails at once, with an exception that says so,** where it ran on the connection together with the use it was inside, a collision no provider supports. No Compze code does it: a probe found none in the full suite on all five persistence layers. And a transaction that completes during a use of its connection, as one that holds a durable resource already does as it refuses Compze's SQLite connection, has the connection disposed as that use ends, not under it.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.13.0-internal (was 0.12.1-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.7.0-alpha

- **For Compze's SQL packages: commands created, executed and read asynchronously throughout,** where a command was created synchronously on the asynchronous path. A connection whose command creation waits, as SQLite's does for its write gate, waits holding no thread.
- **A transaction's connection goes back to the database provider's pool only once the provider is done with the completed transaction on it.** The pool disposed the connection in a completion handler it subscribed before the connection opened, so the handler ran before the provider's own, which the provider subscribes as the connection takes part in the transaction. The connection was back in the provider's pool while the provider still handled the completed transaction on it. The connection now subscribes its disposal once it has opened. See Compze.Sql.MicrosoftSql's changelog for what a consumer saw.

## 0.6.1-alpha

- **Internal: a database's process locks,** each held by one process at a time on whichever machine, which Compze.Tessaging's exactly-once endpoints and Compze.Teventive.MemoryImageStateStore's tables take: see Compze.Sql.MicrosoftSql and its siblings for what a consumer sees in the database.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.12.0-internal (was 0.10.0-internal), Compze.Threading 0.14.0-alpha (was 0.13.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.6.0-alpha

- **Internal: what the memory image state store kept in database tables needs from Compze's SQL layers,** for the packages Compze.Teventive.MemoryImageStateStore.Sqlite, .MicrosoftSql, .PostgreSql and .MySql.
- **A transaction that aborts while one of its operations uses its connection, as when the connection's own transaction can't take part in it, no longer hides why behind an `ObjectDisposedException`.** The transaction's completion disposed the connection's lock under the operation, which then failed releasing it, throwing that instead of what aborted the transaction.
- **Internal: what Compze's SQL layers need to say that a transaction holds a durable resource already,** with a message naming the connection and the rule. See their changelogs for what a consumer sees.
- **More units of work at once than the database provider's pool holds connections no longer stall every transaction on the database.** A transaction's connection opened, on its first use, under the lock on every transaction's connection, and opening waited for the provider's pool to hand one out, while the transactions holding them could give them back only through that same lock. Every transaction on the database waited, until the open timed out, or the lock after two minutes: on the SQL Server, PostgreSQL and MySQL layers, from more than a hundred units of work at once, with the providers' default pool sizes. A transaction's connection now opens outside that lock, and a connection that fails to open is no longer kept as the transaction's connection, failing each later use in the transaction, and its completion.
- **Internal: what Compze's SQLite and MySQL connections need to commit as their transaction's decision,** and a connection that fails to open in a transaction is disposed, not left open. See Compze.Sql.Sqlite's and Compze.Sql.MySql's changelogs for what a consumer sees.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.10.0-internal (was 0.9.0-internal), Compze.Threading 0.13.0-alpha (was 0.12.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.5.0-alpha

- **A database connection that Compze opens in a transaction takes part in it as a durable resource,** so a durable resource that can't share its transaction with one refuses it, with a message naming both: by default, a Compze.Teventive.MemoryImageStateStore kept in files, in a unit of work that writes its files, since a crash between their commits would lose one of them. Nothing public changes. With an earlier version, such a unit of work on PostgreSQL, MySQL or SQLite isn't refused: use this one with Compze.Teventive.MemoryImageStateStore.
- **Internal: its internals are visible to Compze.Sql.InternalSpecifications,** Compze's own white-box specifications of the SQL layers. Nothing public changes, and nothing a consumer sees.
- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.10.0-alpha (was 0.9.0-alpha), Compze.Internals.SystemCE 0.9.0-internal (was 0.8.0-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.4.0-alpha

- **Targets .NET 11 (`net11.0`) instead of .NET 10, and is compiled with runtime async:** the runtime, instead of state machines the compiler generates, suspends and resumes its async methods, so live stack traces show the real call chain. An application that uses this version must target .NET 11.
- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.9.0-alpha (was 0.8.0-alpha), Compze.Internals.Logging 0.7.0-alpha (was 0.5.0-alpha), Compze.Internals.SystemCE 0.8.0-internal (was 0.6.0-internal), Compze.Threading 0.12.0-alpha (was 0.10.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.3.1-alpha

- **Async sql layers prepare statements without blocking a thread.** `ExecutePreparedNonQueryAsync`, `ExecutePreparedScalarAsync` and `ExecutePreparedReaderAsync` prepare with `PrepareAsync` before executing, for the sql layers' async code, which called the synchronous `PrepareStatement`: a round trip to the server that held a thread-pool thread for its whole duration. `PrepareStatement` is for synchronous code only.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.Logging 0.5.0-alpha (was 0.4.1-alpha), Compze.Internals.SystemCE 0.6.0-internal (was 0.4.0-internal), Compze.Threading 0.10.0-alpha (was 0.9.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.3.0-alpha

- **The package sheds the `Internals` label: `Compze.Internals.Sql.Common` is `Compze.Sql.Common`.** The label told consumers not to depend on the package, which was never true of something they compose with deliberately. Previously published as [Compze.Internals.Sql.Common](https://www.nuget.org/packages/Compze.Internals.Sql.Common/) 0.2.1-alpha.
- `ICompzeDbConnection.ExecuteScalarAsync(commandText)` — the async twin of the existing `ExecuteScalar` convenience.
- Async command plumbing rounded out: `IDbConnectionPool.UseCommandAsync` (the convenience the sync side already had) and `ExecuteReaderAndSelectAsync` (the async reader-loop twin).
- **The package goes fully dark**: every type in it is internal, reachable only by the Compze packages granted `InternalsVisibleTo`. It ships because they depend on it, not because anything in it is meant to be used directly.
- The visibility sweep reaches this package: non-public machinery moves below `_internal`/`_private` namespace sections — the markers that replaced the old `Internal`/`Private` spelling — and types and members are narrowed to the least visibility that compiles.

## 0.2.1-alpha

- README update.

## 0.2.0-alpha.1

Refactoring.

## 0.1.0-alpha.3

- Initial pre-release
