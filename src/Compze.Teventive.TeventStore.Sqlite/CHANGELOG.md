# Changelog

All notable changes to Compze.Teventive.TeventStore.Sqlite will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/).

## 0.7.14-alpha

- **Discontinued: this is the last version of Compze.Teventive.TeventStore.Sqlite.** Compze no longer supports SQLite: it runs one writer at a time, so it could never be a fully supported persistence layer. Use Compze.Teventive.TeventStore.MicrosoftSql for SQL Server, Compze.Teventive.TeventStore.PostgreSql for PostgreSQL or Compze.Teventive.TeventStore.MySql for MySQL.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Sqlite 0.11.12-alpha (was 0.11.11-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.7.13-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.11.9-alpha (was 0.11.8-alpha), Compze.Sql.Sqlite 0.11.11-alpha (was 0.11.10-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.7.12-alpha

- **Awaits through `caf()` from Compze.Threading,** where it moved from Compze.Internals.SystemCE. Code of yours that calls `caf()` needs `using Compze.Threading.Tasks;` once this upgrade brings the new Compze.Internals.SystemCE. Nothing else changed.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.11.8-alpha (was 0.11.7-alpha), Compze.Sql.Sqlite 0.11.10-alpha (was 0.11.9-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.7.11-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Sqlite 0.11.9-alpha (was 0.11.8-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.7.10-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.TeventStore.Abstractions 0.11.0-alpha (was 0.10.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.7.9-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Sqlite 0.11.8-alpha (was 0.11.7-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.7.8-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.11.7-alpha (was 0.11.6-alpha), Compze.Sql.Sqlite 0.11.7-alpha (was 0.11.6-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.7.7-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.11.6-alpha (was 0.11.5-alpha), Compze.Sql.Sqlite 0.11.6-alpha (was 0.11.5-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.7.6-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.11.5-alpha (was 0.11.4-alpha), Compze.Sql.Sqlite 0.11.5-alpha (was 0.11.4-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.7.5-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.11.4-alpha (was 0.11.3-alpha), Compze.Sql.Sqlite 0.11.4-alpha (was 0.11.3-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.7.4-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.11.3-alpha (was 0.11.2-alpha), Compze.Sql.Sqlite 0.11.3-alpha (was 0.11.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.7.3-alpha

- **Requires newer minor versions of other Compze packages:** Compze.TypeIdentifiers.Interning 0.5.0-alpha (was 0.3.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.11.2-alpha (was 0.11.1-alpha), Compze.Sql.Sqlite 0.11.2-alpha (was 0.11.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.7.2-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.11.1-alpha (was 0.11.0-alpha), Compze.Sql.Sqlite 0.11.1-alpha (was 0.11.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.7.1-alpha

- **Requires newer minor versions of other Compze packages:** Compze.TypeIdentifiers.Interning 0.3.0-alpha (was 0.2.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.11.0-alpha (was 0.10.0-alpha), Compze.Sql.Sqlite 0.11.0-alpha (was 0.10.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.7.0-alpha

- **`SqliteTeventStoreSqlLayer()` registers the type-id interner it uses,** in an auxiliary database of the SQLite domain database the container declares: a composition no longer registers it.
- **Internal: built against Compze.Abstractions without `TentityId` and `TaggregateId`,** which this version requires: the previous version fails at runtime beside it, with a `TypeLoadException`. Nothing else changed.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Sqlite 0.10.0-alpha (was 0.9.0-alpha), Compze.Teventive.TeventStore.Abstractions 0.10.0-alpha (was 0.9.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.6.0-alpha

- **Brings SQLitePCLRaw 2.1.13, which has no known vulnerabilities, instead of 2.1.10:** depends on Microsoft.Data.Sqlite 9.0.23 (was 9.0.1), which brings it. SQLitePCLRaw 2.1.10 has a high-severity vulnerability (GHSA-2m69-gcr7-jv3q).
- **Internal: the SQL layer no longer deletes a taggregate's tevents,** which only the removed `ITeventStore.DeleteTaggregate` asked of it.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.10.0-alpha (was 0.9.3-alpha), Compze.Sql.Sqlite 0.9.0-alpha (was 0.8.3-alpha), Compze.Teventive.TeventStore.Abstractions 0.9.0-alpha (was 0.8.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.5.3-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.9.3-alpha (was 0.9.2-alpha), Compze.Sql.Sqlite 0.8.3-alpha (was 0.8.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.5.2-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.9.2-alpha (was 0.9.1-alpha), Compze.Sql.Sqlite 0.8.2-alpha (was 0.8.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.5.1-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.9.1-alpha (not required directly before), Compze.Sql.Sqlite 0.8.1-alpha (was 0.8.0-alpha or newer), Compze.Teventive.TeventStore.Abstractions 0.8.0-alpha (was 0.8.0-alpha or newer). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.5.0-alpha

- **Reads a taggregate's history for update asynchronously,** for Compze.Teventive.TeventStore's part of `ITaggregateStoreUpdater.GetForUpdateAsync`: the database's write gate is waited for holding no thread. Requires the Compze.Teventive.TeventStore.Abstractions released with it, and the Compze.Sql.Sqlite.
- **Requires newer minor versions of other Compze packages:** Compze.Sql.Sqlite 0.8.0-alpha (was 0.5.0-alpha), Compze.Teventive.TeventStore.Abstractions 0.8.0-alpha (was 0.7.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.4.0-alpha

- **Internal support for Compze.Teventive.TeventStore's deleted taggregates; nothing public changes:** the store reads the type of each taggregate's last tevent, to tell the histories that end with an `ITaggregateDeletedTevent`. An application that upgrades Compze.Teventive.TeventStore to 0.7.0-alpha must upgrade this package too: the earlier version fails against it at runtime.
- **Requires newer minor versions of other Compze packages:** Compze.Teventive.TeventStore.Abstractions 0.7.0-alpha (was 0.6.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.3.0-alpha

- **Targets .NET 11 (`net11.0`) instead of .NET 10, and is compiled with runtime async:** the runtime, instead of state machines the compiler generates, suspends and resumes its async methods, so live stack traces show the real call chain. An application that uses this version must target .NET 11.
- **Requires newer minor versions of other Compze packages:** Compze.Sql.Sqlite 0.5.0-alpha (was 0.4.0-alpha), Compze.Teventive.TeventStore.Abstractions 0.6.0-alpha (was 0.5.0-alpha), Compze.TypeIdentifiers.Interning 0.2.0-alpha (was 0.1.1-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.2.1-alpha

- The package shows only its registrar: every plumbing type is internal, reachable by the Compze packages granted `InternalsVisibleTo` and by nothing else.
- The visibility sweep reaches this package: non-public machinery moves below `_internal`/`_private` namespace sections — the markers that replaced the old `Internal`/`Private` spelling — and types and members are narrowed to the least visibility that compiles.

## 0.2.0-alpha

- The namespaces caught up with the package rename: `Compze.Tessaging.Teventive.TeventStore.Sqlite` is now `Compze.Teventive.TeventStore.Sqlite` — the namespaces this package's name has promised all along.
- `SqliteTeventStoreSqlLayer()` contributes its schema-creation SQL through the engine's schema-contribution seam (`SqliteSchemaContribution`) — schema wiring vanishes from composing layers, and the public `SchemaCreationSql` property is removed.

## 0.1.0-alpha

- Initial pre-release
