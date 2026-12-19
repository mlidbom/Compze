# Changelog

All notable changes to Compze.Internals.Serialization, named Compze.Serialization.SystemTextJson until 0.75.0-alpha, will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/).

## 0.77.0-alpha

- Requires Compze.TypeIdentifiers 0.70.2-alpha (previously 0.70.1-alpha), which grants internal access to
  Compze.Internals.TypeIdentifiers.Interning. If you also reference Compze.TypeIdentifiers.Interning directly,
  switch to Compze.Internals.TypeIdentifiers.Interning 0.71.0-alpha in the same upgrade.

## 0.76.0-alpha

- **Breaking: renamed to Compze.Internals.Serialization, from Compze.Serialization.SystemTextJson,** whose last release is
  0.75.0-alpha. Internals marks a package for building Compze components: Compze's endpoints, the tevent store, the
  document db and the memory image state store each build their serializer on it. Its registrars are gone,
  `SystemTextJsonSerializer()` and the five that registered a component's serializer: each component now serializes with
  nothing declared, so an application needs no reference to this package, unless it names removed members.
- **`RemovedMembersAttribute` is here,** in the namespace `Compze.Internals.Serialization`, moved from Compze.Abstractions.
- **`ICompzeSerializer` is its API,** for the components built on it: `ICompzeSerializer.For(typeMap)` writes and reads a type
  map's types under Compze's rules, with rules of the component's own if it gives any, and
  `ICompzeSerializer.SkippingUnknownMembers(typeMap)` reads what a newer version of another process may have written.
- **`IStoredJson` reads stored JSON for what it holds:** what writing it again lost, and which members it holds a value in,
  for Compze.Serialization.Testing's samples. Compze.Abstractions is no longer a dependency.

## 0.75.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.74.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.73.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.72.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.71.0-alpha

- **Requires newer patch versions of other Compze packages:** Compze.TypeIdentifiers 0.70.1-alpha (was 0.70.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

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

## 0.11.6-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.63.2-alpha (was 0.63.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.11.5-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.63.1-alpha (was 0.63.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.11.4-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.63.0-alpha (was 0.62.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.11.3-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.62.0-alpha (was 0.61.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.11.2-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Abstractions 0.18.1-alpha (was 0.18.0-alpha), Compze.Tessaging 0.61.0-alpha (was 0.60.1-alpha), Compze.Teventive 0.32.2-alpha (was 0.32.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.11.1-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.60.1-alpha (was 0.60.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.11.0-alpha

- **Skips unknown members in typermedia results and tevents received from another endpoint**, including in
  nested values. A type that declares `[JsonExtensionData]` still collects them. Tommands, tueries, stored
  tevents, scheduled publications, snapshots and documents keep their strict reads. The JSON written is unchanged.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.60.0-alpha (was 0.59.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.10.7-alpha

- **Reads back `Array.Empty<byte>()` behind a sequence interface as an empty `List<byte>`.** This includes an empty collection expression such as `IReadOnlyList<byte> bytes = []`. The stored value remains `""`. Other byte arrays still require a member declared as `byte[]` to preserve their type.
- **Reads back collections of bytes stored as arrays of numbers.** This fixes `ImmutableValueEqualityList<byte>`, `ReadOnlyCollection<byte>`, `ReadOnlyObservableCollection<byte>`, `ReadOnlySet<byte>`, `ConcurrentBag<byte>`, `Stack<byte>`, `ImmutableStack<byte>` and `ConcurrentStack<byte>`. The stored format is unchanged. Existing data needs no migration.

## 0.10.6-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.59.1-alpha (was 0.59.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.10.5-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.59.0-alpha (was 0.58.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.10.4-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.58.0-alpha (was 0.57.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.10.3-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive 0.32.1-alpha (was 0.32.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.10.2-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.57.2-alpha (was 0.57.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.10.1-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.57.1-alpha (was 0.57.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.10.0-alpha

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
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Abstractions 0.18.0-alpha (was 0.17.0-alpha), Compze.Tessaging 0.57.0-alpha (was 0.56.2-alpha), Compze.Teventive 0.32.0-alpha (was 0.31.2-alpha), Compze.Teventive.TeventStore.Abstractions 0.16.0-alpha (was 0.15.0-alpha), Compze.TypeIdentifiers 0.14.0-alpha (was 0.13.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.9.16-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.56.2-alpha (was 0.56.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.9.15-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.56.1-alpha (was 0.56.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.9.14-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.56.0-alpha (was 0.55.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.9.13-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.55.1-alpha (was 0.55.0-alpha), Compze.Teventive 0.31.2-alpha (was 0.31.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.9.12-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.55.0-alpha (was 0.54.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.9.11-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.54.1-alpha (was 0.54.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.9.10-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.54.0-alpha (was 0.53.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.9.9-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.53.0-alpha (was 0.52.4-alpha), Compze.Teventive 0.31.1-alpha (was 0.31.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.9.8-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.52.4-alpha (was 0.52.3-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.9.7-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.52.3-alpha (was 0.52.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.9.6-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.52.2-alpha (was 0.52.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.9.5-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.52.1-alpha (was 0.52.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.9.4-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive 0.31.0-alpha (was 0.30.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.9.3-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive 0.30.1-alpha (was 0.30.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.9.2-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Abstractions 0.17.0-alpha (was 0.16.0-alpha), Compze.Tessaging 0.52.0-alpha (was 0.51.1-alpha), Compze.Teventive 0.30.0-alpha (was 0.29.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.9.1-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.51.1-alpha (was 0.51.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.9.0-alpha

- **An assertion that passes no longer builds anything of its failure message.** Those whose messages hold values built the
  message's closure on every call, also when the assertion passed; they now take Compze.Contracts 0.8.0's interpolated message,
  which is formatted only when the assertion fails. The exceptions and their messages are as before.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Abstractions 0.16.0-alpha (was 0.15.0-alpha), Compze.Tessaging 0.51.0-alpha (was 0.50.0-alpha), Compze.Teventive 0.29.0-alpha (was 0.28.1-alpha), Compze.Teventive.TeventStore.Abstractions 0.15.0-alpha (was 0.14.1-alpha), Compze.TypeIdentifiers 0.13.0-alpha (was 0.12.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.24-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive 0.28.1-alpha (was 0.28.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.23-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Abstractions 0.15.0-alpha (was 0.14.0-alpha), Compze.Tessaging 0.50.0-alpha (was 0.49.0-alpha), Compze.Teventive 0.28.0-alpha (was 0.27.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.22-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.TypeIdentifiers 0.12.2-alpha (was 0.12.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.21-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.49.0-alpha (was 0.48.5-alpha), Compze.Teventive 0.27.1-alpha (was 0.27.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.20-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive 0.27.0-alpha (was 0.26.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.19-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.48.5-alpha (was 0.48.4-alpha), Compze.Teventive 0.26.2-alpha (was 0.26.1-alpha), Compze.TypeIdentifiers 0.12.1-alpha (was 0.12.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.18-alpha

- **Reads back the read-only collections it writes: `ReadOnlyCollection<T>`, which `List<T>.AsReadOnly()` returns, `ReadOnlyObservableCollection<T>`, `ReadOnlySet<T>`, `ReadOnlyDictionary<TKey, TValue>` and `ConcurrentBag<T>`.** Until now it wrote each, declared as itself or behind an interface, and failed to read it back: a memory image state store holding one couldn't load it, and a tevent or tessage holding one couldn't be read. What it writes is unchanged, so what was stored reads back now.
- **Reads `Stack<T>`, `ImmutableStack<T>` and `ConcurrentStack<T>` back the right way up.** Until now it read each back upside down, with no error: what was on top came back at the bottom. What it writes is unchanged, top first, so what was stored reads back as it was when written.
- **A value refused at write for its type, such as one of .NET's non-public types, which `FrozenSet<T>` and `FrozenDictionary<TKey, TValue>` are, or a type no type mapper maps, fails with a message that names the path of the member that holds it,** such as `Path '$.Favourites'`. Until now the message named the type alone.

## 0.8.17-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.48.4-alpha (was 0.48.3-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.16-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.48.3-alpha (was 0.48.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.15-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.TypeIdentifiers 0.12.0-alpha (was 0.11.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.14-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.48.2-alpha (was 0.48.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.13-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.48.1-alpha (was 0.48.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.12-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.48.0-alpha (was 0.47.0-alpha), Compze.Teventive 0.26.1-alpha (was 0.26.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.11-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive 0.26.0-alpha (was 0.25.0-alpha), Compze.Teventive.TeventStore.Abstractions 0.14.1-alpha (was 0.14.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.10-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive 0.25.0-alpha (was 0.24.0-alpha), Compze.Teventive.TeventStore.Abstractions 0.14.0-alpha (was 0.13.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.9-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.47.0-alpha (was 0.46.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.8-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Abstractions 0.14.0-alpha (was 0.13.0-alpha), Compze.Tessaging 0.46.0-alpha (was 0.45.0-alpha), Compze.Teventive 0.24.0-alpha (was 0.23.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.7-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.45.0-alpha (was 0.44.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.6-alpha

- **Writes and reads Compze.SystemCE's `ImmutableValueEqualityList<T>`,** where Compze.Internals.SystemCE's moved, as the JSON array of its items, as before. What was stored with its `$type` reads back as the moved type: its type identity is the GUID it had.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.44.1-alpha (was 0.44.0-alpha), Compze.Teventive 0.23.2-alpha (was 0.23.1-alpha), Compze.Teventive.TeventStore.Abstractions 0.13.2-alpha (was 0.13.1-alpha), Compze.TypeIdentifiers 0.11.0-alpha (was 0.10.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.5-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.44.0-alpha (was 0.43.1-alpha), Compze.Teventive 0.23.1-alpha (was 0.23.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.4-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.43.1-alpha (was 0.43.0-alpha), Compze.Teventive 0.23.0-alpha (was 0.22.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.3-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.43.0-alpha (was 0.42.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.2-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.42.0-alpha (was 0.41.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.1-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.41.0-alpha (was 0.40.3-alpha), Compze.Teventive 0.22.2-alpha (was 0.22.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.8.0-alpha

- **Compze.Internals.SystemCE's `ImmutableValueEqualityList<T>`, as `ListWithValueEquality<T>` is now named, is written and read as before,** as the JSON array of its items, and what was stored of it reads back as the renamed type. Declare a member as `ImmutableValueEqualityList<T>` itself, never as an `IReadOnlyList<T>`, which says nothing of the equality the member relies on. One stored behind an interface anyway is written with its `$type` and read back as itself, so that the serializer loses nothing.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.TypeIdentifiers 0.10.0-alpha (was 0.9.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.7.3-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.40.3-alpha (was 0.40.2-alpha), Compze.Teventive 0.22.1-alpha (was 0.22.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.7.2-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.40.2-alpha (was 0.40.1-alpha), Compze.Teventive 0.22.0-alpha (was 0.21.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.7.1-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive 0.21.0-alpha (was 0.20.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.7.0-alpha

- **Compze.Internals.SystemCE's new `ListWithValueEquality<T>` is written as the JSON array of its items, and read back as itself,** which System.Text.Json can't do of an immutable collection it doesn't know. Declared as the type itself, it is written with no `$type`, so its item type needs no mapping. Behind an interface, such as `IReadOnlyList<T>`, it is written with its `$type`, which every type map knows, its items beside it, and read back as a `ListWithValueEquality<T>`: its item type must then be mapped, or be one of the framework's, as for any collection behind an interface but a `List<T>`, `HashSet<T>` or `Dictionary<TKey, TValue>`.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.TypeIdentifiers 0.9.0-alpha (was 0.8.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.6.1-alpha

- Internal: compares through Compze.Internals.SystemCE's ordinal helpers. Nothing changes for consumers.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.40.1-alpha (was 0.40.0-alpha), Compze.Teventive 0.20.1-alpha (was 0.20.0-alpha), Compze.TypeIdentifiers 0.8.1-alpha (was 0.8.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.6.0-alpha

- **What it writes ends its lines in LF on every system,** not in the running system's `Environment.NewLine`: a document, snapshot or tevent stored on Windows now has the same bytes as one stored on Linux. Until now, on Windows, the lines of its indented JSON ended in CRLF. What was stored with CRLF reads as before: JSON takes either between its tokens.

## 0.5.0-alpha

- **A `List<T>`, `HashSet<T>` or `Dictionary<TKey, TValue>` behind the BCL's collection interface it is read back as, such as `IReadOnlyList<T>`, and the list a collection expression makes for the list interface it is declared as, `[]` included, are written as System.Text.Json writes them, with no `$type`, so their item types need no mapping.** Until now each was written with its `$type`, which needed its item types mapped: a memory image row holding an `IReadOnlyList` of an enum that no type mapper maps failed its unit of work. Each reads back as a value of the type written, and a collection expression's list as the `List<T>` of the same items, as before. Any other collection behind an interface keeps its `$type` and reads back as its own type: an array, an immutable collection, a collection of the consumer's own, and a collection expression whose items are of a type derived from the declared item type. What was stored with a `$type` reads as before, and earlier versions read what this one writes. An `Array.Empty<T>()` behind a list interface is taken for the empty collection expression the compiler makes it for, and reads back as an empty `List<T>`, not an array.

## 0.4.33-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Abstractions 0.13.0-alpha (was 0.12.0-alpha), Compze.Tessaging 0.40.0-alpha (was 0.39.0-alpha), Compze.Teventive 0.20.0-alpha (was 0.19.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.4.32-alpha

- **Containers that declare the same type mappings share their serializers' System.Text.Json options:** they are built once for each type map and each serializer's own rules, and kept for as long as the type map is used, rather than built anew in every container, with each type's contract in them. In a benchmark, a container's start and first serializations took 124 µs of processor time and allocated 179 KB, down from 1,794 µs and 595 KB. Specifications that start a container for each test gain the most.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.TypeIdentifiers 0.8.0-alpha (was 0.7.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.4.31-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.39.0-alpha (was 0.38.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.4.30-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.38.0-alpha (was 0.37.1-alpha), Compze.Teventive 0.19.0-alpha (was 0.18.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.4.29-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.37.1-alpha (was 0.37.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.4.28-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.37.0-alpha (was 0.36.0-alpha), Compze.Teventive.TeventStore.Abstractions 0.13.1-alpha (was 0.13.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.4.27-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.36.0-alpha (was 0.35.0-alpha), Compze.Teventive 0.18.1-alpha (was 0.18.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.4.26-alpha

- **A container's serializers share their System.Text.Json options:** the Tessaging, Typermedia, document db and taggregate snapshot serializers of a container use one options instance, so System.Text.Json builds each type's contract once in the container rather than once in each serializer. The tevent store's serializer keeps its own. In a benchmark of a container that writes and reads a note through three of them, its first serializations took half the processor time and 40% less memory.

## 0.4.25-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.35.0-alpha (was 0.34.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.4.24-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.34.1-alpha (was 0.34.0-alpha), Compze.Teventive 0.18.0-alpha (was 0.17.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.4.23-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Abstractions 0.12.0-alpha (was 0.11.0-alpha), Compze.Tessaging 0.34.0-alpha (was 0.33.5-alpha), Compze.Teventive 0.17.0-alpha (was 0.16.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.4.22-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.33.5-alpha (was 0.33.4-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.4.21-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.33.4-alpha (was 0.33.3-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.4.20-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.33.3-alpha (was 0.33.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.4.19-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.33.2-alpha (was 0.33.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.4.18-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.33.1-alpha (was 0.33.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.4.17-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive 0.16.2-alpha (was 0.16.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.4.16-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.33.0-alpha (was 0.32.4-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.4.15-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.32.4-alpha (was 0.32.3-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.4.14-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.32.3-alpha (was 0.32.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.4.13-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Abstractions 0.11.0-alpha (was 0.10.0-alpha), Compze.Tessaging 0.32.2-alpha (was 0.32.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.4.12-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.32.1-alpha (was 0.32.0-alpha), Compze.Teventive 0.16.1-alpha (was 0.16.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.4.11-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Abstractions 0.10.0-alpha (was 0.9.1-alpha), Compze.Tessaging 0.32.0-alpha (was 0.31.0-alpha), Compze.Teventive 0.16.0-alpha (was 0.15.1-alpha), Compze.Teventive.TeventStore.Abstractions 0.13.0-alpha (was 0.12.0-alpha), Compze.TypeIdentifiers 0.7.0-alpha (was 0.6.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.4.10-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.31.0-alpha (was 0.30.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.4.9-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.30.0-alpha (was 0.29.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.4.8-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.29.0-alpha (was 0.28.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.4.7-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.28.0-alpha (was 0.27.5-alpha), Compze.Teventive.TeventStore.Abstractions 0.12.0-alpha (was 0.11.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.4.6-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.27.5-alpha (was 0.27.4-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.4.5-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.27.4-alpha (was 0.27.3-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.4.4-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Abstractions 0.9.1-alpha (was 0.9.0-alpha), Compze.Tessaging 0.27.3-alpha (was 0.27.2-alpha), Compze.Teventive 0.15.1-alpha (was 0.15.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.4.3-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.27.2-alpha (was 0.27.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.4.2-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.27.1-alpha (was 0.27.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.4.1-alpha

- **Compze's only serializer: Compze no longer supports Compze.Serialization.Newtonsoft,** which gets no further releases. Its last version stays on nuget.org. What this package writes and reads is unchanged. The two packages wrote the same JSON, and each read what the other wrote, so a consumer moving from Compze.Serialization.Newtonsoft swaps the package and the registrations' names: `NewtonsoftSerializer()` becomes `SystemTextJsonSerializer()`, and so on. Newtonsoft.Json's own attributes on a consumer's types, such as `[JsonConstructor]`, mean nothing to it: System.Text.Json's do.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Abstractions 0.9.0-alpha (was 0.8.1-alpha), Compze.Tessaging 0.27.0-alpha (was 0.26.2-alpha), Compze.Teventive 0.15.0-alpha (was 0.14.1-alpha), Compze.Teventive.TeventStore.Abstractions 0.11.0-alpha (was 0.10.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.4.0-alpha

- When a constructor parameter without a corresponding CLR member has the same spelling as another member's JSON property, ignoring case, the exception identifies the type, parameter and CLR member. Rename the parameter to keep receiving its default.
- **Breaking change.** If two live JSON properties differ only by case and only one supplies a constructor argument, both Compze serializers refuse the type and identify the two members. Give either property a distinct stored spelling to preserve both values.

## 0.3.19-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.26.2-alpha (was 0.26.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.3.18-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.26.1-alpha (was 0.26.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.3.17-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Abstractions 0.8.1-alpha (was 0.8.0-alpha), Compze.Tessaging 0.26.0-alpha (was 0.25.2-alpha), Compze.Teventive 0.14.1-alpha (was 0.14.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.3.16-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.25.2-alpha (was 0.25.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.3.15-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.25.1-alpha (was 0.25.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.3.14-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.25.0-alpha (was 0.24.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.3.13-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.24.0-alpha (was 0.23.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.3.12-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Teventive 0.14.0-alpha (was 0.13.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.3.11-alpha

- Fixed reading and writing records whose constructor-bound members use `[JsonPropertyName]` to select a different JSON property name.
- A removed JSON property can share the CLR spelling of a constructor-bound `JsonElement`. Its old value is skipped and the current JSON property supplies the constructor argument.

## 0.3.10-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.23.0-alpha (was 0.22.0-alpha), Compze.Teventive 0.13.0-alpha (was 0.12.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.3.9-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.22.0-alpha (was 0.21.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.3.8-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.21.2-alpha (was 0.21.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.3.7-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.TypeIdentifiers 0.6.1-alpha (was 0.6.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.3.6-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.21.1-alpha (was 0.21.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.3.5-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.TypeIdentifiers 0.6.0-alpha (was 0.5.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.3.4-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.21.0-alpha (was 0.20.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.3.3-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.20.2-alpha (was 0.20.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.3.2-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.20.1-alpha (was 0.20.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.3.1-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.20.0-alpha (was 0.19.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.3.0-alpha

- A typermedia tuery or tommand that declares a base class as its result writes the concrete case's mapped `$type`, so callers receive that case with its data.
- C# union members now store the concrete case's mapped `$type` and its `$value` in the same envelope as Compze.Serialization.Newtonsoft. Writing an uninitialized, unmapped, ambiguous or boxed union fails at the member.
- Store consumer values whose `TypeConverter` converts to and from strings as their invariant text in members, collections and dictionary keys and values. Writing an object or array where only a `JsonValue` can be restored fails with the member path.
- **String enums and inline JSON are now specified on both Compze serializers.** An enum member marked with `[JsonConverter(typeof(JsonStringEnumConverter<TEnum>))]` reads and writes its name, and a nullable enum can hold JSON null. Mark the enum type itself for list items and dictionary values. A `JsonObject` member reads and writes the JSON it holds inline, or null.
- **A consumer's own System.Text.Json converter chooses the stored format.** Compze.Serialization.Newtonsoft refuses to write a converter it cannot honour. For JSON the converter handles directly, the converter determines how to identify renamed types and whether to reject unknown members. Compze's type map and strict reading apply to nested values delegated to the serializer with the supplied options.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Abstractions 0.8.0-alpha (was 0.7.0-alpha), Compze.Tessaging 0.19.0-alpha (was 0.18.0-alpha), Compze.Teventive 0.12.0-alpha (was 0.11.0-alpha), Compze.TypeIdentifiers 0.5.0-alpha (was 0.4.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.2.0-alpha

- **Breaking: a value behind a member declared as `object` is written with its `$type`, and read back as its own type,** as behind an interface. Until now it was written without one, and read back as a `JsonElement`. A value written as a single value, such as a number, a text or one of Compze's ids, has no room for a `$type`, so it fails when written there, saying why: a `Dictionary<string, object>` holding numbers or texts now fails when written.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Abstractions 0.7.0-alpha (was 0.6.0-alpha), Compze.Tessaging 0.18.0-alpha (was 0.17.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.1.0-alpha

- **Compze's serializer on System.Text.Json,** for each of Compze's components that keeps or sends a consumer's types:
  `SystemTextJsonTessagingSerializer()`, `SystemTextJsonTypermediaSerializer()`, `SystemTextJsonTeventStoreSerializer()`,
  `SystemTextJsonDocumentDbSerializer()` and `SystemTextJsonTaggregateSnapshotSerializer()` on a component registrar.
- **An endpoint's or a pure Typermedia client's serializer:** `SystemTextJsonSerializer()` on its builder.
- **The same JSON as Compze.Serialization.Newtonsoft,** under the same rules: a `$type` from the type map wherever a value's
  type differs from its member's declared type, every collection behind an interface included; ids as their Guid's text;
  a stored member the type no longer has fails the read unless `[RemovedMembers("…")]` names it. What one of the two
  stores, the other reads.
