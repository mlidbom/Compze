# Changelog

All notable changes to Compze.TypeIdentifiers.Interning.Sqlite will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/).

## 0.4.3-alpha

- **`SqliteTypeIdInterner()` takes no arguments, and replaces `SqliteTypeIdInterner(SqliteDomainDatabase)` and `SqliteTypeIdInterner(string)`:** the interner's database is an auxiliary database of the SQLite domain database the container declares, beside its file or reached through the connection string name derived from its own, such as `Accounts.TypeIdInterner`. So it can no longer be pointed at a database other than the one belonging to the domain database whose rows store its ids. Each SQLite SQL layer that stores type ids registers it: a composition doesn't need to.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.9.3-alpha (was 0.9.2-alpha), Compze.Sql.Sqlite 0.8.3-alpha (was 0.8.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.4.2-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.9.2-alpha (was 0.9.1-alpha), Compze.Sql.Sqlite 0.8.2-alpha (was 0.8.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.4.1-alpha

- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.5.0-alpha (was 0.4.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.9.1-alpha (not required directly before), Compze.Sql.Sqlite 0.8.1-alpha (was 0.5.0-alpha or newer). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.4.0-alpha

- **Targets .NET 11 (`net11.0`) instead of .NET 10, and is compiled with runtime async:** the runtime, instead of state machines the compiler generates, suspends and resumes its async methods, so live stack traces show the real call chain. An application that uses this version must target .NET 11.
- **Requires newer minor versions of other Compze packages:** Compze.Abstractions 0.4.0-alpha (was 0.3.0-alpha), Compze.Sql.Sqlite 0.5.0-alpha (was 0.4.0-alpha), Compze.TypeIdentifiers.Interning 0.2.0-alpha (was 0.1.1-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.3.0-alpha

- `SqliteEndpointPersistence` is gone. The domain-database declaration (`SqliteDomainDatabase`) lives in `Compze.Sql.Sqlite`, and this package is purely the interner again. New: `SqliteTypeIdInterner(SqliteDomainDatabase)` derives the interner's own database name ("«domain-database-name».TypeIdInterner") from the declaration — the one home of that naming convention; the sqlite feature pairings call it with the foundation's declaration.
- The package shows only its registrar: every plumbing type is internal, reachable by the Compze packages granted `InternalsVisibleTo` and by nothing else.
- The visibility sweep reaches this package: non-public machinery moves below `_internal`/`_private` namespace sections — the markers that replaced the old `Internal`/`Private` spelling — and types and members are narrowed to the least visibility that compiles.

## 0.2.0-alpha

- `SqliteEndpointPersistence` is gone. The endpoint-database declaration (`SqliteEndpointDatabase`) lives in `Compze.Internals.Sql.Sqlite`, and this package is purely the interner again. New: `SqliteTypeIdInterner(SqliteEndpointDatabase)` derives the interner's own database name ("«endpoint-database-name».TypeIdInterner") from the endpoint's declaration — the one home of that naming convention; the sqlite feature pairings call it with the foundation's declaration.

## 0.1.0-alpha

- Initial pre-release
