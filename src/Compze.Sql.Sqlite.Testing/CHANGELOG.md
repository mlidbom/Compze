# Changelog

All notable changes to Compze.Sql.Sqlite.Testing will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/).

## 0.2.1-alpha

- **Discontinued: this is the last version of Compze.Sql.Sqlite.Testing.** Compze no longer supports SQLite: it runs one writer at a time, so it could never be a fully supported persistence layer. Use Compze.Sql.MicrosoftSql.Testing for SQL Server, Compze.Sql.PostgreSql.Testing for PostgreSQL or Compze.Sql.MySql.Testing for MySQL.

## 0.2.0-alpha

- **Built against DbPool 0.18.0-alpha, whose SQLite pools name their machine-wide state file and their databases by the file format of Compze.Threading.Interprocess too,** so pools on versions of Compze.Threading.Interprocess with different file formats, as in two checkouts of different ages on one machine, share neither. [DbPool's changelog](https://github.com/mlidbom/Compze.DbPool/blob/main/CHANGELOG.md).
- **Requires newer minor versions of other Compze packages:** Compze.DbPool 0.18.0-alpha (was 0.16.0-alpha), Compze.DbPool.Sqlite 0.18.0-alpha (was 0.16.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Testing 0.2.0-alpha (was 0.1.5-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.1.5-alpha

- **Built against DbPool 0.16.0-alpha.** Nothing a consumer of this package sees changed. [DbPool's changelog](https://github.com/mlidbom/Compze.DbPool/blob/main/CHANGELOG.md).
- **Requires newer minor versions of other Compze packages:** Compze.DbPool 0.16.0-alpha (was 0.14.0-alpha), Compze.DbPool.Sqlite 0.16.0-alpha (was 0.14.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Testing 0.1.5-alpha (was 0.1.4-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.1.4-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Testing 0.1.4-alpha (was 0.1.3-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.1.3-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Testing 0.1.3-alpha (was 0.1.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.1.2-alpha

- **Built against DbPool 0.14.0-alpha, the first release from DbPool's own repository,** [mlidbom/Compze.DbPool](https://github.com/mlidbom/Compze.DbPool), where its packages are now released together at one version. Nothing else changed.
- **Requires newer minor versions of other Compze packages:** Compze.DbPool 0.14.0-alpha (was 0.12.0-alpha), Compze.DbPool.Sqlite 0.14.0-alpha (was 0.7.0-alpha), Compze.DependencyInjection 0.14.0-alpha (was 0.13.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Testing 0.1.2-alpha (was 0.1.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.1.1-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Testing 0.1.1-alpha (was 0.1.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.1.0-alpha

- **`SqliteTestDatabases()` and `SqliteMemoryTestDatabases()` moved here from Compze.DbPool.Sqlite,** unchanged but for their namespace, now `Compze.Sql.Sqlite.Testing`: a root container's named domain databases, and those of its clones, use SQLite test databases from a DbPool, in files or in memory.
