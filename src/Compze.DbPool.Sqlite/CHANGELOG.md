# Changelog

All notable changes to Compze.DbPool.Sqlite will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/).

## 0.7.1-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.DbPool 0.13.0-alpha (was 0.12.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.7.0-alpha

- **A reset that fails, and is redone by creating the database anew, is told of on standard error,** with the exception, in place of a warning in Compze's log.
- **`IDbPool.Sqlite()` and `IDbPool.SqliteMemory()` create a pool,** of databases in files that every pool on the machine shares, or of in-memory databases, each with an optional reservation length.
- **`SqliteTestDatabases()` and `SqliteMemoryTestDatabases()` moved to Compze.Sql.Sqlite.Testing,** and `SqliteDbPoolSqlLayer()` and `SqliteMemoryDbPoolSqlLayer()` are gone with the container registration. Compze.DbPool.Sqlite no longer depends on Compze.Sql.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.DbPool 0.12.0-alpha (was 0.11.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.6.7-alpha

- **Internal:** follows Compze.DbPool's declaration of schemas, which SQLite's pools never take: creating a SQLite table costs next to nothing.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.DbPool 0.11.0-alpha (was 0.10.0-alpha), Compze.Sql.Common 0.11.5-alpha (was 0.11.4-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.6.6-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.11.4-alpha (was 0.11.3-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.6.5-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.DbPool 0.10.0-alpha (was 0.9.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.6.4-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.11.3-alpha (was 0.11.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.6.3-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.DbPool 0.9.0-alpha (was 0.8.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.6.2-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.DbPool 0.8.0-alpha (was 0.6.0-alpha or newer), Compze.Sql.Common 0.11.2-alpha (was 0.11.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.6.1-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.11.1-alpha (was 0.11.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.6.0-alpha

- Database reservations observe cancellation during file deletion retries and while waiting to reset an in-memory database.
- `SqliteTestDatabases()` and `SqliteMemoryTestDatabases()` on the root registrar supply pooled databases to named domain database declarations. Pass a reservation length or use the pool's default. Clones reuse the root's reservations.
- **Requires newer minor versions of other Compze packages:** Compze.DbPool 0.6.0-alpha (was 0.5.0-alpha), Compze.Sql.Sqlite 0.11.0-alpha (was 0.9.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.11.0-alpha (not required directly before). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.5.0-alpha

- **Brings SQLitePCLRaw 2.1.13, which has no known vulnerabilities, instead of 2.1.10:** depends on Microsoft.Data.Sqlite 9.0.23 (was 9.0.1), which brings it. SQLitePCLRaw 2.1.10 has a high-severity vulnerability (GHSA-2m69-gcr7-jv3q).
- **Requires newer minor versions of other Compze packages:** Compze.DbPool 0.5.0-alpha (was 0.4.0-alpha), Compze.Sql.Sqlite 0.9.0-alpha (was 0.8.1-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.4.0-alpha

- **The in-memory layer, `SqliteMemoryDbPoolSqlLayer`, lets the pools on a machine create up to 1000 databases,** where every layer allowed 100: an in-memory database costs memory only while a pool holds it, and is private to that pool. Compze's own test suite held 152 at once on a machine with 32 logical processors, and with 100 its tests timed out waiting for a free database.
- **Requires newer minor versions of other Compze packages:** Compze.DbPool 0.4.0-alpha (was 0.3.0-alpha), Compze.Sql.Sqlite 0.8.1-alpha (was 0.5.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.3.0-alpha

- **Targets .NET 11 (`net11.0`) instead of .NET 10, and is compiled with runtime async:** the runtime, instead of state machines the compiler generates, suspends and resumes its async methods, so live stack traces show the real call chain. An application that uses this version must target .NET 11.
- **Requires newer minor versions of other Compze packages:** Compze.DbPool 0.3.0-alpha (was 0.2.2-alpha), Compze.Sql.Sqlite 0.5.0-alpha (was 0.4.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.2.2-alpha

- The package shows only its registrar: every plumbing type is internal, reachable by the Compze packages granted `InternalsVisibleTo` and by nothing else.
- The visibility sweep reaches this package: non-public machinery moves below `_internal`/`_private` namespace sections — the markers that replaced the old `Internal`/`Private` spelling — and types and members are narrowed to the least visibility that compiles.

## 0.2.1-alpha

- Refactoring.
- Version aligned with Compze.Internals.Sql.* 0.2.1-alpha.

## 0.1.0-alpha.1

### Changed

Extracted from monolithic package.
