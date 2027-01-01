# Changelog

All notable changes to Compze.Teventive.MemoryImageStateStore.MemoryPack will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/).

## 0.128.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.127.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.126.0-alpha

- **The cache holds each taggregate's version,** which Compze.Teventive.MemoryImageStateStore now persists. The first start
  after the upgrade reads every file or row once, and writes the cache anew.

## 0.125.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.124.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.123.0-alpha

- **`UseMemoryPackCache` is called where the classes are declared,** since Compze.Teventive.MemoryImageStateStore's
  `StoreInDomainDatabase` and `StoreInJsonFiles` now declare them:
  `store.StoreInDomainDatabase(database => database.UseMemoryPackCache(cacheFolder).Taggregate(dependencies => new Vocab(dependencies)))`.
  This package's own API and the caches it has written are unchanged. A store that uses both storages can have a cache for each.

## 0.122.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.121.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.120.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.119.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.118.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.117.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.116.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.115.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.114.0-alpha

- **Requires Compze.Internals.Contracts 0.9.0 instead of Compze.Contracts, which it replaces.** It is for Compze's internal use. If
  your code uses Compze.Contracts and got it only through this package, reference Compze.Contracts 0.8.0 yourself. The two work
  side by side.
- **A failed assertion throws an exception of another type, with the same .NET base type:** the `StateAssertionFailedException` or
  `ArgumentAssertionFailedException` of `Compze.Internals.Contracts.Exceptions`, where it threw the one of
  `Compze.Contracts.Exceptions`. A specification that names the first should name `InvalidOperationException`, and one that names
  the second `ArgumentException`, which works before and after the upgrade. Unchanged, it compiles while another package still
  brings in Compze.Contracts, and fails. A `catch` that names one of them catches nothing.

## 0.113.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.112.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.111.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.110.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.109.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.108.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.107.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.106.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.105.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.104.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.103.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.102.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.101.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.100.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.99.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.98.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.97.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.96.0-alpha

- **Breaking change for compiled consumers: `TaggregateFilesBuilderMemoryPackCE` is
  `TaggregateFilesBuilderMemoryPackExtensions`, and `TaggregateRowsBuilderMemoryPackCE` is
  `TaggregateRowsBuilderMemoryPackExtensions`.** Rebuild against this version. Code that calls `UseMemoryPackCache()` as a
  member needs no change.

## 0.95.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.94.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.93.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.92.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.91.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.90.0-alpha

- **Renamed for standard terms, with no change in behavior.** Replace each sname on the left with the one on the right:
  - `StartingFromAMemoryPackCache`, on `TaggregateFilesBuilder` and on `TaggregateRowsBuilder` → `UseMemoryPackCache`

## 0.89.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.88.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.87.1-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.87.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.86.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.85.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.84.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.83.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.82.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.81.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.80.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.79.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.78.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.77.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.76.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.75.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.74.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.73.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.72.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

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

## 0.7.1-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.MemoryImageStateStore 0.28.0-alpha (was 0.27.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.7.0-alpha

- **Snapshots can hold `ImmutableValueEqualityList<T>`** for any item type MemoryPack can write. The cache preserves
  order, duplicates and the distinction between null and empty lists. The list member needs no attribute, even for
  `ImmutableValueEqualityList<EntityId>`.

## 0.6.1-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.MemoryImageStateStore 0.27.1-alpha (was 0.27.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.6.0-alpha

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
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.MemoryImageStateStore 0.27.0-alpha (was 0.26.4-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.5.5-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.MemoryImageStateStore 0.26.4-alpha (was 0.26.3-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.5.4-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.MemoryImageStateStore 0.26.3-alpha (was 0.26.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.5.3-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.MemoryImageStateStore 0.26.2-alpha (was 0.26.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.5.2-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.MemoryImageStateStore 0.26.1-alpha (was 0.26.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.5.1-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.MemoryImageStateStore 0.26.0-alpha (was 0.25.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.5.0-alpha

- **An assertion that passes no longer builds anything of its failure message.** Those whose messages hold values built the
  message's closure on every call, also when the assertion passed; they now take Compze.Contracts 0.8.0's interpolated message,
  which is formatted only when the assertion fails. The exceptions and their messages are as before.
- **Requires newer minor versions of other Compze packages:** Compze.Contracts 0.8.0 (was 0.7.3). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.MemoryImageStateStore 0.25.0-alpha (was 0.24.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.4.29-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.MemoryImageStateStore 0.24.2-alpha (was 0.24.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.4.28-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.MemoryImageStateStore 0.24.1-alpha (was 0.24.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.4.27-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.MemoryImageStateStore 0.24.0-alpha (was 0.23.4-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.4.26-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.MemoryImageStateStore 0.23.4-alpha (was 0.23.3-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.4.25-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.MemoryImageStateStore 0.23.3-alpha (was 0.23.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.4.24-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.MemoryImageStateStore 0.23.2-alpha (was 0.23.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.4.23-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.MemoryImageStateStore 0.23.1-alpha (was 0.23.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.4.22-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.MemoryImageStateStore 0.23.0-alpha (was 0.22.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.4.21-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.MemoryImageStateStore 0.22.0-alpha (was 0.21.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.4.20-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.MemoryImageStateStore 0.21.1-alpha (was 0.21.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.4.19-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.MemoryImageStateStore 0.21.0-alpha (was 0.20.8-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.4.18-alpha

- **Built against Compze.SystemCE 0.1.0-beta,** released from [mlidbom/Compze.Utilities](https://github.com/mlidbom/Compze.Utilities), where the conveniences of Compze.Internals.SystemCE that it uses moved. Nothing a consumer of this package sees changed.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.MemoryImageStateStore 0.20.8-alpha (was 0.20.7-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.4.17-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.MemoryImageStateStore 0.20.7-alpha (was 0.20.6-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.4.16-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.MemoryImageStateStore 0.20.6-alpha (was 0.20.5-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.4.15-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.MemoryImageStateStore 0.20.5-alpha (was 0.20.4-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.4.14-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.MemoryImageStateStore 0.20.4-alpha (was 0.20.3-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.4.13-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.MemoryImageStateStore 0.20.3-alpha (was 0.20.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.4.12-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.MemoryImageStateStore 0.20.2-alpha (was 0.20.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.4.11-alpha

- Internal: compares through Compze.Internals.SystemCE's ordinal helpers. Nothing changes for consumers.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.MemoryImageStateStore 0.20.1-alpha (was 0.20.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.4.10-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.MemoryImageStateStore 0.20.0-alpha (was 0.19.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.4.9-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.MemoryImageStateStore 0.19.0-alpha (was 0.18.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.4.8-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.MemoryImageStateStore 0.18.2-alpha (was 0.18.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.4.7-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.MemoryImageStateStore 0.18.1-alpha (was 0.18.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.4.6-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.MemoryImageStateStore 0.18.0-alpha (was 0.17.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.4.5-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.MemoryImageStateStore 0.17.2-alpha (was 0.17.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.4.4-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.MemoryImageStateStore 0.17.1-alpha (was 0.17.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.4.3-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.MemoryImageStateStore 0.17.0-alpha (was 0.16.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.4.2-alpha

- **A snapshot the cache holds may hold Compze's `EntityId`,** which the cache writes as its GUID. Mark each `EntityId` member, nullable or not, with MemoryPack's `[MemoryPackAllowSerialize]`: MemoryPack's source generator refuses the member without it. The package registers the formatter itself, before any cache is read or written. It writes an `EntityId` as MemoryPack writes a `[MemoryPackable]` class whose one member is the GUID, so a cache written by a formatter of the consumer's own that did the same stays readable.

## 0.4.1-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.MemoryImageStateStore 0.16.0-alpha (was 0.15.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.4.0-alpha

- **`TaggregateRowsBuilder.StartingFromAMemoryPackCache(DirectoryInfo folder)`** has a store kept in a database's tables start from a MemoryPack cache in `folder`, a folder of the store's own: `rows.StartingFromAMemoryPackCache(new DirectoryInfo(cacheFolder)).ClassNamed<VocabNote>("vocab")`. A start reads each row's id and the hash of its snapshot, and the snapshots of only the rows that are new, or whose hash changed since. The cache keeps a file for each class, named by its name in the rows, and writes it whole, flushed to the disk, after a start that read anything it didn't hold or found something gone. Each class's snapshot type must be one MemoryPack serializes, as for the files' cache.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.MemoryImageStateStore 0.15.0-alpha (was 0.14.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.3.0-alpha

- **Each class's cache is in parts of at most 1,000 snapshots, which a start reads, and writes, on the store's loading threads,** so a large cache loads in parallel on any machine. The cache's format changed: the first start of this version reads every file once, rather than the cache an earlier version wrote, and writes the cache anew. An earlier version that finds a cache this version wrote fails its start, saying to delete the cache.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.MemoryImageStateStore 0.14.0-alpha (was 0.13.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.2.4-alpha

- **The documentation says that a start after a power loss or a system crash while a store was open on the files, or within a minute of its writing a file, reads every file once,** rather than trust the cache: such a loss can tear a file and keep its length and last write time.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.MemoryImageStateStore 0.13.0-alpha (was 0.12.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.2.3-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.MemoryImageStateStore 0.12.0-alpha (was 0.11.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.2.2-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.MemoryImageStateStore 0.11.0-alpha (was 0.10.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.2.1-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.MemoryImageStateStore 0.10.1-alpha (was 0.10.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.2.0-alpha

- **Built against the Threading family 0.20.0-alpha,** now released from [mlidbom/Compze.Utilities](https://github.com/mlidbom/Compze.Utilities), and with it Compze.Contracts 0.7.3, Compze.Unit 0.6.1-beta and Compze.Underscore 0.6.1-beta. Nothing a consumer of this package sees changed.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.MemoryImageStateStore 0.10.0-alpha (was 0.9.9-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.1.19-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.MemoryImageStateStore 0.9.9-alpha (was 0.9.8-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.1.18-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.MemoryImageStateStore 0.9.8-alpha (was 0.9.7-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.1.17-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.MemoryImageStateStore 0.9.7-alpha (was 0.9.6-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.1.16-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.MemoryImageStateStore 0.9.6-alpha (was 0.9.5-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.1.15-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.MemoryImageStateStore 0.9.5-alpha (was 0.9.4-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.1.14-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.MemoryImageStateStore 0.9.4-alpha (was 0.9.3-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.1.13-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.MemoryImageStateStore 0.9.3-alpha (was 0.9.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.1.12-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.MemoryImageStateStore 0.9.2-alpha (was 0.9.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.1.11-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.MemoryImageStateStore 0.9.1-alpha (was 0.9.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.1.10-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.MemoryImageStateStore 0.9.0-alpha (was 0.8.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.1.9-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.MemoryImageStateStore 0.8.0-alpha (was 0.7.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.1.8-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.MemoryImageStateStore 0.7.1-alpha (was 0.7.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.1.7-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.MemoryImageStateStore 0.7.0-alpha (was 0.6.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.1.6-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.MemoryImageStateStore 0.6.0-alpha (was 0.5.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.1.5-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.MemoryImageStateStore 0.5.0-alpha (was 0.4.5-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.1.4-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.MemoryImageStateStore 0.4.5-alpha (was 0.4.4-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.1.3-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.MemoryImageStateStore 0.4.4-alpha (was 0.4.3-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.1.2-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.MemoryImageStateStore 0.4.3-alpha (was 0.4.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.1.1-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive.MemoryImageStateStore 0.4.2-alpha (was 0.1.0-alpha or newer). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.1.0-alpha

- **A MemoryPack cache for a memory image state store kept in JSON files,** declared with `files.StartingFromAMemoryPackCache().FolderOf<TTaggregate>(folder)`, so the store starts without reading every file.
  - A cache file for each class, in the store's own folder, holds each file's path, length and last write time with the snapshot it held. At the next start, a file whose length and last write time are unchanged takes its snapshot from the cache. A new or changed file is read, and a gone one is dropped.
  - The cache is written after a start that read any file or found one gone, whole, under a temporary name and renamed. Commits don't write it: the files a commit wrote are read at the next start.
  - A cache written for another shape of a class's snapshot type isn't used: it records a fingerprint of the type's instance fields, and of the types reachable through them, and the start reads every file of the class and writes the cache anew. MemoryPack reads by position, so such a cache could otherwise read back wrong values without failing.
  - A cache that can't be read fails the start, naming it. Deleting it gives a start that reads every file.
  - Each class's snapshot type must be one MemoryPack serializes, such as a `[MemoryPackable]` class: asserted where the store is composed.
