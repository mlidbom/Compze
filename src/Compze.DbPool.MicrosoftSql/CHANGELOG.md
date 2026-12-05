# Changelog

All notable changes to Compze.DbPool.MicrosoftSql will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/).

## 0.8.2-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.DbPool 0.13.0-alpha (was 0.12.0-alpha), Compze.DbPool.ServiceClient 0.7.2-alpha (was 0.7.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.1-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.DbPool.ServiceClient 0.7.1-alpha (was 0.7.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.0-alpha

- **`IDbPool.MsSql()` creates a pool** of databases from the DbPool service, with an optional reservation length, and an optional callback that runs with each database's connection string before the pool gives it back: for a process that connects through connection strings of its own, derived from that one, to close their idle connections, as the pool does in the driver's pool for the connection string itself.
- **`MsSqlTestDatabases()` moved to Compze.Sql.MicrosoftSql.Testing,** and `MsSqlDbPoolSqlLayer()` is gone with the container registration. Compze.DbPool.MicrosoftSql depends on DbPool, its service client and Microsoft.Data.SqlClient alone, no longer on Compze.Sql.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.DbPool 0.12.0-alpha (was 0.11.0-alpha), Compze.DbPool.ServiceClient 0.7.0-alpha (was 0.6.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.7.0-alpha

- **`MsSqlTestDatabases` takes a `TestDatabaseSchemas`,** in each of its overloads: by default `SetUpByThePool`, with which the pool sets up the schemas of the databases it reserves, and an exactly-once endpoint's tables are named by its number in its database, such as `E1_InboxTessages`, rather than by its name. `CreatedByTheirUsers` leaves both as production has them, for the specifications of what production does.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.DbPool 0.11.0-alpha (was 0.10.0-alpha or newer), Compze.DbPool.ServiceClient 0.6.0-alpha (was 0.5.1-alpha), Compze.Sql.Common 0.11.5-alpha (was 0.11.4-alpha), Compze.Sql.MicrosoftSql 0.10.5-alpha (was 0.10.4-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.6.11-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.DbPool.ServiceClient 0.5.1-alpha (was 0.5.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.6.10-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.11.4-alpha (was 0.11.3-alpha), Compze.Sql.MicrosoftSql 0.10.4-alpha (was 0.10.3-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.6.9-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.DbPool.ServiceClient 0.5.0-alpha (was 0.4.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.6.8-alpha

- **Requires newer minor versions of other Compze packages:** Compze.DbPool 0.10.0-alpha (was 0.9.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.DbPool.ServiceClient 0.4.0-alpha (was 0.3.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.6.7-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.DbPool.ServiceClient 0.3.2-alpha (was 0.3.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.6.6-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.DbPool.ServiceClient 0.3.1-alpha (was 0.3.0-alpha), Compze.Sql.Common 0.11.3-alpha (was 0.11.2-alpha), Compze.Sql.MicrosoftSql 0.10.3-alpha (was 0.10.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.6.5-alpha

- **Requires newer minor versions of other Compze packages:** Compze.DbPool 0.9.0-alpha (was 0.8.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.DbPool.ServiceClient 0.3.0-alpha (was 0.2.3-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.6.4-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.DbPool.ServiceClient 0.2.3-alpha (was 0.2.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.6.3-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.DbPool.ServiceClient 0.2.2-alpha (was 0.2.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.6.2-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.DbPool.ServiceClient 0.2.1-alpha (was 0.2.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.6.1-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.DbPool.ServiceClient 0.2.0-alpha (was 0.1.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.6.0-alpha

- **Breaking: the pools reserve their SQL Server databases from a DbPool service,** Compze.DbPool.Service, which owns the SQL Server instance and lends its databases to the pools of every machine that reaches it. A process finds the service at the machine and port in the environment variable `COMPOSABLE_DBPOOL_SERVICE`, such as `threadripper:7531`, or on its own machine at port 7531 when the variable isn't set. `COMPOSABLE_MSSQL_DATABASE_POOL_MASTER_CONNECTIONSTRING` is no longer read: the service's configuration file holds the connection string.
  - Nothing starts a service: start one as you start the SQL Server server, as the service's README says, by hand, as a Windows service, or as a child process of your own. Without a service, each reservation waits 30 seconds for one, then fails saying how to start one.
  - The service names its databases with its pool name and an id, such as `compze_dbpool_000001`. The databases the pools made before, named `Compze_DbPool_v4` and earlier, are no longer used, and may be dropped once no older version uses them.
  - `MsSqlDbPoolSqlLayer()` keeps its meaning: it has the container's pools reserve their SQL Server databases, now from the service.
- **Requires newer minor versions of other Compze packages:** Compze.DbPool 0.8.0-alpha (was 0.6.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.DbPool.ServiceClient 0.1.0-alpha (not required directly before), Compze.Sql.Common 0.11.2-alpha (was 0.11.1-alpha), Compze.Sql.MicrosoftSql 0.10.2-alpha (was 0.10.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.5.2-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.11.1-alpha (was 0.11.0-alpha), Compze.Sql.MicrosoftSql 0.10.1-alpha (was 0.10.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.5.1-alpha

- Returning a database closes this process's idle connections opened with its DbPool connection string or by Compze. A connection still in use closes when its borrower returns it.

## 0.5.0-alpha

- A test can cancel a database reservation while the SQL command that resets or creates its database is running. A synchronous connection open is bounded by the driver's connect timeout.
- Database resets use the same SQL Server connection-pool clearing as domain database disposal.
- `MsSqlTestDatabases()` on the root registrar supplies pooled databases to named domain database declarations. Pass a reservation length or use the pool's default. Clones reuse the root's reservations.
- **Requires newer minor versions of other Compze packages:** Compze.DbPool 0.6.0-alpha (was 0.5.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.11.0-alpha (was 0.10.0-alpha), Compze.Sql.MicrosoftSql 0.10.0-alpha (was 0.9.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.4.4-alpha

- **Requires newer minor versions of other Compze packages:** Compze.DbPool 0.5.0-alpha (was 0.4.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.10.0-alpha (was 0.9.3-alpha), Compze.Sql.MicrosoftSql 0.9.0-alpha (was 0.8.3-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.4.3-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.9.3-alpha (was 0.9.2-alpha), Compze.Sql.MicrosoftSql 0.8.3-alpha (was 0.8.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.4.2-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.9.2-alpha (was 0.9.1-alpha), Compze.Sql.MicrosoftSql 0.8.2-alpha (was 0.8.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.4.1-alpha

- **Requires newer minor versions of other Compze packages:** Compze.DbPool 0.4.0-alpha (was 0.3.1-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.9.1-alpha (not required directly before), Compze.Sql.MicrosoftSql 0.8.1-alpha (was 0.8.0-alpha or newer). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.4.0-alpha

- **Resetting a test database clears the pools of their own that Compze keeps on it, such as the type-id interner's, with the pool of the database's connection string; nothing public changes.**
- **A test database's connection string limits its pool to ten connections, as the test databases of PostgreSQL and MySQL do,** rather than SqlClient's default of a hundred. A test that uses more connections at once waits for one, as it does on the other two, so a test that exhausts the pool, or deadlocks it, does so on SQL Server too.
- **Requires newer minor versions of other Compze packages:** Compze.Sql.MicrosoftSql 0.8.0-alpha (was 0.5.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.3.0-alpha

- **Targets .NET 11 (`net11.0`) instead of .NET 10, and is compiled with runtime async:** the runtime, instead of state machines the compiler generates, suspends and resumes its async methods, so live stack traces show the real call chain. An application that uses this version must target .NET 11.
- **Requires newer minor versions of other Compze packages:** Compze.DbPool 0.3.0-alpha (was 0.2.2-alpha), Compze.Sql.MicrosoftSql 0.5.0-alpha (was 0.4.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.2.2-alpha

- The package shows only its registrar: every plumbing type is internal, reachable by the Compze packages granted `InternalsVisibleTo` and by nothing else.
- The visibility sweep reaches this package: non-public machinery moves below `_internal`/`_private` namespace sections — the markers that replaced the old `Internal`/`Private` spelling — and types and members are narrowed to the least visibility that compiles.

## 0.2.1-alpha

- Refactoring.
- Version aligned with Compze.Internals.Sql.* 0.2.1-alpha.

## 0.1.0-alpha.1

### Changed

Extracted from monolithic package.
