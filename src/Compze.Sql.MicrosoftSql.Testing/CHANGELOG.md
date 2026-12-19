# Changelog

All notable changes to Compze.Sql.MicrosoftSql.Testing will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/).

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

- No changes of its own: every release publishes all of Compze's packages.

## 0.64.0-alpha

- **Every Compze package now releases at one version, and requires the Compze packages it depends on at exactly that
  version:** each release publishes all of them. Upgrade them together, all to one version: NuGet refuses a mix of
  versions.

## 0.19.1-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.MicrosoftSql 0.14.1-alpha (was 0.14.0-alpha), Compze.Sql.Testing 0.18.1-alpha (was 0.18.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.19.0-alpha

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
- **Requires newer minor versions of other Compze packages:** Compze.DbPool 0.37.0-alpha (was 0.36.0-alpha), Compze.DbPool.MicrosoftSql 0.37.0-alpha (was 0.36.0-alpha), Compze.DependencyInjection 0.25.0-alpha (was 0.24.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.MicrosoftSql 0.14.0-alpha (was 0.13.14-alpha), Compze.Sql.Testing 0.18.0-alpha (was 0.17.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.18.0-alpha

- **`MsSqlTestDatabases` and `MsSqlTestDatabaseSharedByAnotherProcess` default to `CommitDurability.Fastest`,** Compze.DbPool 0.36.0-alpha's new default, which replaces `AsTheServerIs`: the test databases commit `Delayed` on SQL Server and PostgreSQL however the server is set up, and on MySQL from a MySQL server of the DbPool service set up for speed, if it has one. A server may then keep the commit settings it is installed with, as production's. Code that passed `CommitDurability.AsTheServerIs` passes `Fastest`, or leaves the argument out.
- **Requires newer minor versions of other Compze packages:** Compze.DbPool 0.36.0-alpha (was 0.35.0-alpha), Compze.DbPool.MicrosoftSql 0.36.0-alpha (was 0.35.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Testing 0.17.0-alpha (was 0.16.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.17.0-alpha

- **`MsSqlTestDatabases` and `MsSqlTestDatabaseSharedByAnotherProcess` take a `durability`,** Compze.DbPool's new `CommitDurability`: whether a commit to the test databases returns before or after the server has it on disk, as the server is set up unless given. A performance test that measures what production would see asks for `Full`. A root that joins another process's shared reservation asks for the durability of the pool that shares it.
- The SQL testing packages now use Compze.DbPool 0.35.0-alpha, whose pools choose a commit durability, and whose service refuses a pool one it can't give.
- **Requires newer minor versions of other Compze packages:** Compze.DbPool 0.35.0-alpha (was 0.34.0-alpha), Compze.DbPool.MicrosoftSql 0.35.0-alpha (was 0.34.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Testing 0.16.0-alpha (was 0.15.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.16.0-alpha

- The SQL testing packages now use Compze.DbPool 0.34.0-alpha, which brings in Compze.Threading 0.28.0.
- **Requires newer minor versions of other Compze packages:** Compze.DbPool 0.34.0-alpha (was 0.33.0-alpha), Compze.DbPool.MicrosoftSql 0.34.0-alpha (was 0.33.0-alpha), Compze.DependencyInjection 0.24.0-alpha (was 0.23.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.MicrosoftSql 0.13.14-alpha (was 0.13.13-alpha), Compze.Sql.Testing 0.15.0-alpha (was 0.14.3-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.15.3-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.MicrosoftSql 0.13.13-alpha (was 0.13.12-alpha), Compze.Sql.Testing 0.14.3-alpha (was 0.14.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.15.2-alpha

- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.23.0-alpha (was 0.22.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.MicrosoftSql 0.13.12-alpha (was 0.13.11-alpha), Compze.Sql.Testing 0.14.2-alpha (was 0.14.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.15.1-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.MicrosoftSql 0.13.11-alpha (was 0.13.10-alpha), Compze.Sql.Testing 0.14.1-alpha (was 0.14.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.15.0-alpha

- **Uses DbPool 0.33.0-alpha,** whose client says what it saw when a request to the DbPool service got no answer: that it connected and sent the request, and that no answer came within 45 seconds. It no longer guesses that an older service or another program listens there. [DbPool 0.32.0-alpha release notes](https://github.com/mlidbom/Compze.DbPool/releases/tag/v0.32.0-alpha), [0.33.0-alpha](https://github.com/mlidbom/Compze.DbPool/releases/tag/v0.33.0-alpha).
- **Requires newer minor versions of other Compze packages:** Compze.DbPool 0.33.0-alpha (was 0.31.1-alpha), Compze.DbPool.MicrosoftSql 0.33.0-alpha (was 0.31.1-alpha), Compze.DependencyInjection 0.22.0-alpha (was 0.21.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.MicrosoftSql 0.13.10-alpha (was 0.13.9-alpha), Compze.Sql.Testing 0.14.0-alpha (was 0.13.4-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.14.4-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.MicrosoftSql 0.13.9-alpha (was 0.13.8-alpha), Compze.Sql.Testing 0.13.4-alpha (was 0.13.3-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.14.3-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.MicrosoftSql 0.13.8-alpha (was 0.13.7-alpha), Compze.Sql.Testing 0.13.3-alpha (was 0.13.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.14.2-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.MicrosoftSql 0.13.7-alpha (was 0.13.6-alpha), Compze.Sql.Testing 0.13.2-alpha (was 0.13.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.14.1-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.MicrosoftSql 0.13.6-alpha (was 0.13.5-alpha), Compze.Sql.Testing 0.13.1-alpha (was 0.13.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.14.0-alpha

- **Uses DbPool 0.31.0-alpha,** whose service creates its SQL Server databases one at a time, so that none fails on the model database's lock (error 1807), and whose connection opens that their cancellation token cancels always throw an `OperationCanceledException`. [DbPool release notes](https://github.com/mlidbom/Compze.DbPool/releases/tag/v0.31.0-alpha).
- **Requires newer minor versions of other Compze packages:** Compze.DbPool 0.31.0-alpha (was 0.30.0-alpha), Compze.DbPool.MicrosoftSql 0.31.0-alpha (was 0.30.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Testing 0.13.0-alpha (was 0.12.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.13.0-alpha

- **Uses DbPool 0.30.0-alpha,** whose service can create its SQL Server databases' files in a folder of your choosing, and creates them with AUTO_CLOSE off. [DbPool release notes](https://github.com/mlidbom/Compze.DbPool/releases/tag/v0.30.0-alpha).
- **Requires newer minor versions of other Compze packages:** Compze.DbPool 0.30.0-alpha (was 0.28.0-alpha), Compze.DbPool.MicrosoftSql 0.30.0-alpha (was 0.28.0-alpha), Compze.DependencyInjection 0.21.0-alpha (was 0.20.1-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.MicrosoftSql 0.13.5-alpha (was 0.13.4-alpha), Compze.Sql.Testing 0.12.0-alpha (was 0.11.9-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.12.9-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.MicrosoftSql 0.13.4-alpha (was 0.13.3-alpha), Compze.Sql.Testing 0.11.9-alpha (was 0.11.8-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.12.8-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.MicrosoftSql 0.13.3-alpha (was 0.13.2-alpha), Compze.Sql.Testing 0.11.8-alpha (was 0.11.7-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.12.7-alpha

- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.20.0-alpha (was 0.19.1-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.MicrosoftSql 0.13.2-alpha (was 0.13.1-alpha), Compze.Sql.Testing 0.11.7-alpha (was 0.11.6-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.12.6-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.MicrosoftSql 0.13.1-alpha (was 0.13.0-alpha), Compze.Sql.Testing 0.11.6-alpha (was 0.11.5-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.12.5-alpha

- The readme says that a domain database declared with its connection string, such as `MsSqlDomainDatabase("Hub", connectionString)`, gets the test database reserved for its name too, and never uses the string.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.MicrosoftSql 0.13.0-alpha (was 0.12.6-alpha), Compze.Sql.Testing 0.11.5-alpha (was 0.11.4-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.12.4-alpha

- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.19.0-alpha (was 0.18.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.MicrosoftSql 0.12.6-alpha (was 0.12.5-alpha), Compze.Sql.Testing 0.11.4-alpha (was 0.11.3-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.12.3-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.MicrosoftSql 0.12.5-alpha (was 0.12.4-alpha), Compze.Sql.Testing 0.11.3-alpha (was 0.11.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.12.2-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.MicrosoftSql 0.12.4-alpha (was 0.12.3-alpha), Compze.Sql.Testing 0.11.2-alpha (was 0.11.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.12.1-alpha

- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.18.0-alpha (was 0.17.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.MicrosoftSql 0.12.3-alpha (was 0.12.2-alpha), Compze.Sql.Testing 0.11.1-alpha (was 0.11.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.12.0-alpha

- **Uses DbPool 0.28.0-alpha.** A test on the DbPool service's own machine logs in to SQL Server as its Windows account, rather than with the password of the service's master login, when the service is of 0.28.0-alpha and its configuration turns on `MicrosoftSqlWindowsAuthenticationOnThisMachine`. SQL Server 2025 checks a password at about sixty times the cost of a Windows login: on one machine Compze's SQL Server suite cost the server 209 s of processor time instead of 558 s. The account needs a login with rights in the pool's databases, such as a sysadmin's: a login the server refuses fails the connection, naming the account, and never falls back to the password. Tests on other machines keep the password. [DbPool release notes](https://github.com/mlidbom/Compze.DbPool/releases/tag/v0.28.0-alpha).
- **Requires newer minor versions of other Compze packages:** Compze.DbPool 0.28.0-alpha (was 0.26.0-alpha), Compze.DbPool.MicrosoftSql 0.28.0-alpha (was 0.26.0-alpha), Compze.DependencyInjection 0.17.0-alpha (was 0.16.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Testing 0.11.0-alpha (was 0.10.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.11.1-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.MicrosoftSql 0.12.2-alpha (was 0.12.1-alpha), Compze.Sql.Testing 0.10.1-alpha (was 0.10.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.11.0-alpha

- **Uses DbPool 0.26.0-alpha.** The client identifies the process that opens each pool. With the 0.26.0-alpha service, a database reservation that times out names the three processes holding the most databases and shows how many each holds. [DbPool release notes](https://github.com/mlidbom/Compze.DbPool/releases/tag/v0.26.0-alpha).
- **Requires newer minor versions of other Compze packages:** Compze.DbPool 0.26.0-alpha (was 0.24.1-alpha), Compze.DbPool.MicrosoftSql 0.26.0-alpha (was 0.24.1-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Testing 0.10.0-alpha (was 0.9.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.10.1-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.MicrosoftSql 0.12.1-alpha (was 0.12.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.10.0-alpha

- **Internal: gives Compze.Sql.Testing the driver's clearing of a pool,** which Compze's session-held locks use to throw away a session that may still hold a lock. Nothing a consumer of this package sees changed.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.MicrosoftSql 0.12.0-alpha (was 0.11.0-alpha), Compze.Sql.Testing 0.9.0-alpha (was 0.8.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.9.0-alpha

- **Built against DbPool 0.24.1-alpha.** Disposing a pool no longer fails after the driver's timeout when a session of a driver pool limited by `Max Pool Size` was discarded, as one whose command was cancelled. Its reservations name the databases this process keeps connections to, which a DbPool service of 0.24.0-alpha or later lends first. [DbPool's changelog](https://github.com/mlidbom/Compze.DbPool/blob/main/CHANGELOG.md).
- **Requires newer minor versions of other Compze packages:** Compze.DbPool 0.24.1-alpha (was 0.23.0-alpha), Compze.DbPool.MicrosoftSql 0.24.1-alpha (was 0.23.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Testing 0.8.0-alpha (was 0.7.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.0-alpha

- **Built against DbPool 0.23.0-alpha.** On SQL Server, the reset before a pool returns a database now reaches every session the pool used, also when the server ended one of them while it sat idle in the driver's pool. [DbPool's changelog](https://github.com/mlidbom/Compze.DbPool/blob/main/CHANGELOG.md).
- **Requires newer minor versions of other Compze packages:** Compze.DbPool 0.23.0-alpha (was 0.22.1-alpha), Compze.DbPool.MicrosoftSql 0.23.0-alpha (was 0.22.1-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Testing 0.7.0-alpha (was 0.6.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.7.0-alpha

- **Built against DbPool 0.22.1-alpha, whose pool hands out connections and never a connection string,** and, before it returns a SQL Server database, has the server reset each session this process keeps of it. So the DbPool service no longer looks for sessions holding locks in the database: in a Compze SQL Server run, 70 s less of SQL Server's processor time, against the 82 s the looks cost. [DbPool's changelog](https://github.com/mlidbom/Compze.DbPool/blob/main/CHANGELOG.md).
- **`MsSqlTestDatabases` takes `connectionSettings`:** settings of the driver's for the connections to the test databases, such as a `Max Pool Size`, set on its empty `SqlConnectionStringBuilder`.
- **New: `MsSqlTestDatabaseSharedByAnotherProcess(databaseName, sharedReservation)`,** for a test that runs code in another process on its database: the root's named domain database `databaseName` uses the database another process's DbPool shares through `sharedReservation`, from its `IReservedDatabase.SharedWithAnotherProcess()`, and the root's own pool joins it.
- **Requires newer minor versions of other Compze packages:** Compze.DbPool 0.22.1-alpha (was 0.21.0-alpha), Compze.DbPool.MicrosoftSql 0.22.1-alpha (was 0.21.0-alpha), Compze.DependencyInjection 0.16.0-alpha (was 0.15.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.MicrosoftSql 0.11.0-alpha (was 0.10.12-alpha), Compze.Sql.Testing 0.6.0-alpha (was 0.5.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.6.0-alpha

- **Built against DbPool 0.21.0-alpha:** a process keeps its idle connections to the 16 SQL Server databases it returned last, for its next borrower of one to reuse, since a password login costs SQL Server 2025 about 200 ms of processor time. It closes the pools Compze keeps on such a database once it lets go of it. [DbPool's changelog](https://github.com/mlidbom/Compze.DbPool/blob/main/CHANGELOG.md).
- **Requires newer minor versions of other Compze packages:** Compze.DbPool 0.21.0-alpha (was 0.20.0-alpha), Compze.DbPool.MicrosoftSql 0.21.0-alpha (was 0.20.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.MicrosoftSql 0.10.12-alpha (was 0.10.11-alpha), Compze.Sql.Testing 0.5.0-alpha (was 0.4.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.5.0-alpha

- **Built against DbPool 0.20.0-alpha and the Threading family 0.20.0-alpha,** which DbPool is built on, now released from [mlidbom/Compze.Utilities](https://github.com/mlidbom/Compze.Utilities), and with it Compze.Contracts 0.7.3, Compze.Unit 0.6.1-beta and Compze.Underscore 0.6.1-beta. Nothing a consumer of this package sees changed. [DbPool's changelog](https://github.com/mlidbom/Compze.DbPool/blob/main/CHANGELOG.md).
- **Requires newer minor versions of other Compze packages:** Compze.DbPool 0.20.0-alpha (was 0.19.0-alpha), Compze.DbPool.MicrosoftSql 0.20.0-alpha (was 0.19.0-alpha), Compze.DependencyInjection 0.15.0-alpha (was 0.14.1-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.MicrosoftSql 0.10.11-alpha (was 0.10.10-alpha), Compze.Sql.Testing 0.4.0-alpha (was 0.3.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.4.0-alpha

- **Built against DbPool 0.19.0-alpha,** which drops Compze.DbPool.Sqlite and its machine-wide pools. Nothing a consumer of this package sees changed. [DbPool's changelog](https://github.com/mlidbom/Compze.DbPool/blob/main/CHANGELOG.md).
- **Requires newer minor versions of other Compze packages:** Compze.DbPool 0.19.0-alpha (was 0.18.0-alpha), Compze.DbPool.MicrosoftSql 0.19.0-alpha (was 0.18.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Testing 0.3.0-alpha (was 0.2.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.3.1-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.MicrosoftSql 0.10.10-alpha (was 0.10.9-alpha), Compze.Sql.Testing 0.2.1-alpha (was 0.2.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.3.0-alpha

- **Built against DbPool 0.18.0-alpha.** Nothing a consumer of this package sees changed. [DbPool's changelog](https://github.com/mlidbom/Compze.DbPool/blob/main/CHANGELOG.md).
- **Requires newer minor versions of other Compze packages:** Compze.DbPool 0.18.0-alpha (was 0.16.0-alpha), Compze.DbPool.MicrosoftSql 0.18.0-alpha (was 0.16.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Testing 0.2.0-alpha (was 0.1.5-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.2.0-alpha

- **Built against DbPool 0.16.0-alpha, whose service takes back a pool's databases as soon as the process holding the pool ends,** however it ends, rather than once their reservations lapse. Its client needs a DbPool service of 0.16.0-alpha or later: update the one your tests reserve their databases from (`compze-dbpool-service`) with this upgrade. [DbPool's changelog](https://github.com/mlidbom/Compze.DbPool/blob/main/CHANGELOG.md).
- **Requires newer minor versions of other Compze packages:** Compze.DbPool 0.16.0-alpha (was 0.14.0-alpha), Compze.DbPool.MicrosoftSql 0.16.0-alpha (was 0.14.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Testing 0.1.5-alpha (was 0.1.4-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.1.4-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.MicrosoftSql 0.10.9-alpha (was 0.10.8-alpha), Compze.Sql.Testing 0.1.4-alpha (was 0.1.3-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.1.3-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.MicrosoftSql 0.10.8-alpha (was 0.10.7-alpha), Compze.Sql.Testing 0.1.3-alpha (was 0.1.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.1.2-alpha

- **Built against DbPool 0.14.0-alpha, the first release from DbPool's own repository,** [mlidbom/Compze.DbPool](https://github.com/mlidbom/Compze.DbPool), where its packages are now released together at one version. Nothing else changed.
- **Requires newer minor versions of other Compze packages:** Compze.DbPool 0.14.0-alpha (was 0.12.0-alpha), Compze.DbPool.MicrosoftSql 0.14.0-alpha (was 0.8.0-alpha), Compze.DependencyInjection 0.14.0-alpha (was 0.13.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Testing 0.1.2-alpha (was 0.1.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.1.1-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.MicrosoftSql 0.10.7-alpha (was 0.10.6-alpha), Compze.Sql.Testing 0.1.1-alpha (was 0.1.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.1.0-alpha

- **`MsSqlTestDatabases()` moved here from Compze.DbPool.MicrosoftSql,** unchanged but for its namespace, now `Compze.Sql.MicrosoftSql.Testing`: a root container's named domain databases, and those of its clones, use test databases from a DbPool, by default with the schemas the containers that use them declare. Its pool closes the idle connections of the pools Compze keeps on each database before it gives the database back, as before.
