# Changelog

All notable changes to Compze.Teventive.MemoryImageStateStore.MicrosoftSql will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/).

## 0.2.4-0.migration.1

- **The migration build, never released to nuget.org:** this checkout's pending-release feed only, for the tooling and JAStudio to move their memory image state stores once, from what System.Text.Json wrote to what Compze's serializer writes, with `ReadingOnceWhatAnEarlierSerializerWrote(...)`. Move on to the public release that follows once the store has moved.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.10.0-alpha (was 0.9.3-alpha), Compze.Sql.MicrosoftSql 0.9.0-alpha (was 0.8.3-alpha), Compze.Teventive.MemoryImageStateStore 0.4.5-0.migration.1 (was 0.4.4-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.2.4-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.10.0-alpha (was 0.9.3-alpha), Compze.Sql.MicrosoftSql 0.9.0-alpha (was 0.8.3-alpha), Compze.Teventive.MemoryImageStateStore 0.4.5-alpha (was 0.4.4-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.2.3-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.9.3-alpha (was 0.9.2-alpha), Compze.Sql.MicrosoftSql 0.8.3-alpha (was 0.8.2-alpha), Compze.Teventive.MemoryImageStateStore 0.4.4-alpha (was 0.4.3-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.2.2-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.9.2-alpha (was 0.9.1-alpha), Compze.Sql.MicrosoftSql 0.8.2-alpha (was 0.8.1-alpha), Compze.Teventive.MemoryImageStateStore 0.4.3-alpha (was 0.4.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.2.1-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Sql.Common 0.9.1-alpha (not required directly before), Compze.Sql.MicrosoftSql 0.8.1-alpha (was 0.6.1-alpha or newer), Compze.Teventive.MemoryImageStateStore 0.4.2-alpha (was 0.3.0-alpha or newer). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.2.0-alpha

- **Registers the domain database's process locks,** which the store takes for its tables, and contributes their `DatabaseProcessLockHolder` table to the database's schema: see Compze.Teventive.MemoryImageStateStore's changelog.
- **The tables of one memory image:** `MemoryImageStateStoreTaggregate` has no `CommitNumber` column and its `Snapshot` is never null, and `MemoryImageStateStoreCommitCounter` is gone, now that one memory image at a time uses them: see Compze.Teventive.MemoryImageStateStore's changelog. A database whose tables an earlier version created needs them dropped before this version first uses it.
- **Requires newer minor versions of other Compze packages:** Compze.Teventive.MemoryImageStateStore 0.3.0-alpha (was 0.2.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.1.0-alpha

- **The SQL Server tables of the memory image state store:** `MsSqlMemoryImageStateStoreSqlLayer()`, declared beside the domain database, contributes the store's tables to its schema and registers their SQL, for a store composed with `StoredInTheDomainDatabase(...)`.
